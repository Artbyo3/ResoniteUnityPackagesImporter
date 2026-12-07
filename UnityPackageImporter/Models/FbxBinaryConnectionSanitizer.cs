#nullable enable
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace UnityPackageImporter.Models;

internal static class FbxBinaryConnectionSanitizer
{
    private static ReadOnlySpan<byte> BinaryMagic => "Kaydara FBX Binary  \0\x1a\0"u8;

    private readonly record struct TopLevelNode(int Start, int End, int PropsEnd, byte NameLen, bool IsConnections);

    internal static bool TrySanitizeFile(string sourcePath, string destinationPath, out int removedCount)
    {
        removedCount = 0;
        if (string.IsNullOrEmpty(sourcePath) || string.IsNullOrEmpty(destinationPath) || !File.Exists(sourcePath))
            return false;
        byte[] input = File.ReadAllBytes(sourcePath);
        if (!TryStripPropertyConnections(input, out byte[] sanitized, out removedCount) || removedCount <= 0)
            return false;
        File.WriteAllBytes(destinationPath, sanitized);
        return true;
    }

    internal static bool ValidateBinaryStructure(byte[] data)
    {
        if (data == null || data.Length < 27 || !data.AsSpan(0, 23).SequenceEqual(BinaryMagic))
            return false;
        uint version = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(23, 4));
        bool use64 = version >= 7500;
        int headerSize = use64 ? 25 : 13;
        return TryScanTopLevel(data, use64, headerSize, out _, out _);
    }

    internal static bool TryStripPropertyConnections(byte[] input, out byte[] output, out int removedCount)
    {
        output = Array.Empty<byte>();
        removedCount = 0;
        if (input == null || input.Length < 27 || !input.AsSpan(0, 23).SequenceEqual(BinaryMagic))
            return false;

        uint version = BinaryPrimitives.ReadUInt32LittleEndian(input.AsSpan(23, 4));
        bool use64 = version >= 7500;
        int headerSize = use64 ? 25 : 13;

        if (!TryScanTopLevel(input, use64, headerSize, out var nodes, out int rootNullPos))
            return false;

        var keptByNodeIndex = new Dictionary<int, List<(int Start, int End)>>();
        bool sawConnections = false;
        for (int i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];
            if (node.IsConnections)
            {
                sawConnections = true;
                if (node.PropsEnd != node.Start + headerSize + node.NameLen)
                    return false;
                if (node.PropsEnd == node.End)
                {
                    keptByNodeIndex[i] = new List<(int Start, int End)>();
                    continue;
                }
                if (!TryPartitionConnections(input, node.PropsEnd, node.End, use64, headerSize, out var kept, out int stripped))
                    return false;
                keptByNodeIndex[i] = kept;
                removedCount += stripped;
            }
            else if (sawConnections)
            {
                if (!ValidateSubtree(input, node.Start, node.End, use64, headerSize))
                    return false;
            }
        }

        if (removedCount == 0)
            return false;

        using var stream = new MemoryStream(input.Length);
        stream.Write(input, 0, 27);
        long totalRemoved = 0;

        for (int i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];
            if (!node.IsConnections)
            {
                if (totalRemoved == 0)
                    stream.Write(input, node.Start, node.End - node.Start);
                else
                    WriteRebasedSubtree(input, node.Start, node.End, totalRemoved, use64, headerSize, stream);
                continue;
            }

            var kept = keptByNodeIndex[i];
            long newNodeStart = stream.Position;
            long bodyBytes = 0;
            foreach (var child in kept)
                bodyBytes += child.End - child.Start;
            bool hadChildrenBlock = node.PropsEnd < node.End;
            if (hadChildrenBlock)
                bodyBytes += headerSize;

            long newNodeEnd = newNodeStart + headerSize + node.NameLen + bodyBytes;
            if (!use64 && newNodeEnd > uint.MaxValue)
                return false;

            WriteNodeHeader(stream, (ulong)newNodeEnd, 0, 0, node.NameLen, use64);
            stream.Write(input, node.Start + headerSize, node.NameLen);

            foreach (var child in kept)
            {
                long childShift = child.Start - stream.Position;
                WriteRebasedSubtree(input, child.Start, child.End, childShift, use64, headerSize, stream);
            }

            if (hadChildrenBlock)
                WriteZeroBytes(stream, headerSize);

            if (stream.Position != newNodeEnd)
                return false;

            totalRemoved = node.End - stream.Position;
        }

        WriteZeroBytes(stream, headerSize);
        int footerStart = rootNullPos + headerSize;
        if (footerStart < input.Length)
            stream.Write(input, footerStart, input.Length - footerStart);

        byte[] candidate = stream.ToArray();
        if (!ValidateBinaryStructure(candidate))
            return false;

        output = candidate;
        return true;
    }

    private static bool TryScanTopLevel(byte[] data, bool use64, int headerSize,
        out List<TopLevelNode> nodes, out int rootNullPos)
    {
        nodes = new List<TopLevelNode>();
        rootNullPos = -1;
        int pos = 27;
        while (pos + headerSize <= data.Length)
        {
            if (IsNullRecord(data, pos, headerSize))
            {
                rootNullPos = pos;
                return true;
            }
            if (!TryReadHeader(data, pos, use64, headerSize, out ulong endOff, out _, out ulong propListLen, out byte nameLen))
                return false;
            if (endOff > (ulong)data.Length)
                return false;
            int end = (int)endOff;
            int nameStart = pos + headerSize;
            int propsStart = nameStart + nameLen;
            if (propsStart > end || propListLen > (ulong)(end - propsStart))
                return false;
            int propsEnd = propsStart + (int)propListLen;
            bool isConnections = nameLen == 11 && data.AsSpan(nameStart, 11).SequenceEqual("Connections"u8);
            nodes.Add(new TopLevelNode(pos, end, propsEnd, nameLen, isConnections));
            pos = end;
        }
        return false;
    }

    private static bool TryPartitionConnections(byte[] data, int childrenStart, int nodeEnd, bool use64, int headerSize,
        out List<(int Start, int End)> kept, out int removedCount)
    {
        kept = new List<(int Start, int End)>();
        removedCount = 0;
        int pos = childrenStart;
        while (pos + headerSize <= nodeEnd)
        {
            if (IsNullRecord(data, pos, headerSize))
                return pos + headerSize == nodeEnd;
            if (!TryReadHeader(data, pos, use64, headerSize, out ulong endOff, out ulong numProps, out ulong propListLen, out byte nameLen))
                return false;
            if (endOff > (ulong)nodeEnd)
                return false;
            int end = (int)endOff;
            int nameStart = pos + headerSize;
            int propsStart = nameStart + nameLen;
            if (propsStart > end || propListLen > (ulong)(end - propsStart))
                return false;
            int propsEnd = propsStart + (int)propListLen;
            if (propsEnd < end && !ValidateChildrenBlock(data, propsEnd, end, use64, headerSize))
                return false;

            if (IsPropertyConnectionNode(data, nameStart, nameLen, propsStart, propsEnd, end, numProps))
                removedCount++;
            else
                kept.Add((pos, end));

            pos = end;
        }
        return false;
    }

    private static bool IsPropertyConnectionNode(byte[] data, int nameStart, byte nameLen,
        int propsStart, int propsEnd, int nodeEnd, ulong numProps)
    {
        if (nameLen != 1 || data[nameStart] != (byte)'C')
            return false;
        if (propsEnd != nodeEnd || numProps < 4)
            return false;

        int p = propsStart;
        if (!TryReadStringProperty(data, ref p, propsEnd, out int typeOffset, out int typeLen) || typeLen != 2)
            return false;
        byte c0 = data[typeOffset];
        byte c1 = data[typeOffset + 1];
        if (c0 != (byte)'P' || (c1 != (byte)'O' && c1 != (byte)'P'))
            return false;

        if (p + 9 > propsEnd || data[p] != (byte)'L')
            return false;
        p += 9;

        return TryReadStringProperty(data, ref p, propsEnd, out _, out _);
    }

    private static bool TryReadStringProperty(byte[] data, ref int offset, int limit, out int valueOffset, out int length)
    {
        valueOffset = 0;
        length = 0;
        if (offset + 5 > limit || data[offset] != (byte)'S')
            return false;
        uint len = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset + 1, 4));
        if (len > (uint)(limit - (offset + 5)))
            return false;
        valueOffset = offset + 5;
        length = (int)len;
        offset = valueOffset + length;
        return true;
    }

    private static bool ValidateSubtree(byte[] data, int start, int end, bool use64, int headerSize)
    {
        if (start + headerSize > end)
            return false;
        if (!TryReadHeader(data, start, use64, headerSize, out ulong endOff, out _, out ulong propListLen, out byte nameLen))
            return false;
        if (endOff != (ulong)end)
            return false;
        int propsStart = start + headerSize + nameLen;
        if (propsStart > end || propListLen > (ulong)(end - propsStart))
            return false;
        int propsEnd = propsStart + (int)propListLen;
        return propsEnd == end || ValidateChildrenBlock(data, propsEnd, end, use64, headerSize);
    }

    private static bool ValidateChildrenBlock(byte[] data, int pos, int nodeEnd, bool use64, int headerSize)
    {
        while (pos + headerSize <= nodeEnd)
        {
            if (IsNullRecord(data, pos, headerSize))
                return pos + headerSize == nodeEnd;
            if (!TryReadHeader(data, pos, use64, headerSize, out ulong endOff, out _, out ulong propListLen, out byte nameLen))
                return false;
            if (endOff > (ulong)nodeEnd)
                return false;
            int childEnd = (int)endOff;
            int propsStart = pos + headerSize + nameLen;
            if (propsStart > childEnd || propListLen > (ulong)(childEnd - propsStart))
                return false;
            int propsEnd = propsStart + (int)propListLen;
            if (propsEnd < childEnd && !ValidateChildrenBlock(data, propsEnd, childEnd, use64, headerSize))
                return false;
            pos = childEnd;
        }
        return false;
    }

    private static void WriteRebasedSubtree(byte[] input, int start, int end, long shift,
        bool use64, int headerSize, MemoryStream output)
    {
        TryReadHeader(input, start, use64, headerSize, out ulong endOff, out ulong numProps, out ulong propListLen, out byte nameLen);
        int propsStart = start + headerSize + nameLen;
        int propsEnd = propsStart + (int)propListLen;
        ulong rebasedEnd = (ulong)((long)endOff - shift);

        WriteNodeHeader(output, rebasedEnd, numProps, propListLen, nameLen, use64);
        output.Write(input, start + headerSize, propsEnd - (start + headerSize));

        if (propsEnd == end)
            return;

        int pos = propsEnd;
        while (pos + headerSize <= end)
        {
            if (IsNullRecord(input, pos, headerSize))
            {
                WriteZeroBytes(output, headerSize);
                return;
            }
            TryReadHeader(input, pos, use64, headerSize, out ulong childEnd, out _, out _, out _);
            WriteRebasedSubtree(input, pos, (int)childEnd, shift, use64, headerSize, output);
            pos = (int)childEnd;
        }
    }

    private static bool TryReadHeader(byte[] data, int offset, bool use64, int headerSize,
        out ulong endOffset, out ulong numProps, out ulong propListLen, out byte nameLen)
    {
        if (use64)
        {
            endOffset = BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(offset, 8));
            numProps = BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(offset + 8, 8));
            propListLen = BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(offset + 16, 8));
            nameLen = data[offset + 24];
        }
        else
        {
            endOffset = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset, 4));
            numProps = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset + 4, 4));
            propListLen = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset + 8, 4));
            nameLen = data[offset + 12];
        }
        return endOffset >= (ulong)(offset + headerSize + nameLen);
    }

    private static bool IsNullRecord(byte[] data, int offset, int headerSize)
    {
        for (int i = 0; i < headerSize; i++)
            if (data[offset + i] != 0)
                return false;
        return true;
    }

    private static void WriteNodeHeader(Stream stream, ulong endOffset, ulong numProps, ulong propListLen,
        byte nameLen, bool use64)
    {
        Span<byte> buf = stackalloc byte[25];
        if (use64)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(buf[..8], endOffset);
            BinaryPrimitives.WriteUInt64LittleEndian(buf[8..16], numProps);
            BinaryPrimitives.WriteUInt64LittleEndian(buf[16..24], propListLen);
            buf[24] = nameLen;
            stream.Write(buf);
        }
        else
        {
            BinaryPrimitives.WriteUInt32LittleEndian(buf[..4], checked((uint)endOffset));
            BinaryPrimitives.WriteUInt32LittleEndian(buf[4..8], checked((uint)numProps));
            BinaryPrimitives.WriteUInt32LittleEndian(buf[8..12], checked((uint)propListLen));
            buf[12] = nameLen;
            stream.Write(buf[..13]);
        }
    }

    private static void WriteZeroBytes(Stream stream, int count)
    {
        Span<byte> zeros = stackalloc byte[25];
        zeros[..count].Clear();
        stream.Write(zeros[..count]);
    }
}
