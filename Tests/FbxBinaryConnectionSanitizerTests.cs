using System.Buffers.Binary;
using System.Text;
using UnityPackageImporter.Models;

internal static class FbxBinaryConnectionSanitizerTests
{
    private static readonly byte[] BinaryMagic = "Kaydara FBX Binary  \0\x1a\0"u8.ToArray();

    internal static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("FBX sanitizer strips PO and PP connections in v7100 and rebases subsequent Takes and footer", () =>
        {
            byte[] footer = new byte[] { 0xFA, 0xBC, 0xDE, 0x01, 0x02, 0x03, 0x04 };
            byte[] original = BuildFbx(7100, new[]
            {
                ConnOO(100, 200),
                ConnPO(300, "Constrained Object", 400),
                ConnOP(500, 600, "Lcl Translation"),
                ConnPP(700, "SrcProp", 800, "DstProp")
            }, includeTakes: true, footer: footer);

            check(FbxBinaryConnectionSanitizer.ValidateBinaryStructure(original), "Synthetic v7100 FBX must be structurally valid.");
            check(FbxBinaryConnectionSanitizer.TryStripPropertyConnections(original, out byte[] sanitized, out int removed),
                "Expected PO/PP connections to be stripped.");
            check(removed == 2, $"Expected 2 stripped connections, got {removed}.");
            check(FbxBinaryConnectionSanitizer.ValidateBinaryStructure(sanitized), "Sanitized v7100 FBX must remain structurally valid.");
            check(!FbxBinaryConnectionSanitizer.TryStripPropertyConnections(sanitized, out _, out int secondRemoved) && secondRemoved == 0,
                "Re-running sanitizer on sanitized FBX must be a no-op.");
            string ascii = Encoding.ASCII.GetString(sanitized);
            check(!ascii.Contains("Constrained Object") && !ascii.Contains("SrcProp"), "PO/PP payloads should be removed.");
            check(ascii.Contains("Lcl Translation") && ascii.Contains("Take 001") && ascii.Contains("Take001.fbx"),
                "Kept OP connection and rebased Takes subtree must remain intact.");
            check(sanitized[^footer.Length..].SequenceEqual(footer), "Trailing FBX footer bytes must be preserved verbatim.");
        });

        test("FBX sanitizer strips PO connections in v7500 64-bit FBX", () =>
        {
            byte[] footer = new byte[] { 0x11, 0x22, 0x33, 0x44 };
            byte[] original = BuildFbx(7500, new[]
            {
                ConnOO(10, 20),
                ConnPO(30, "Constrained Object", 40)
            }, includeTakes: true, footer: footer);

            check(FbxBinaryConnectionSanitizer.ValidateBinaryStructure(original), "Synthetic v7500 FBX must be structurally valid.");
            check(FbxBinaryConnectionSanitizer.TryStripPropertyConnections(original, out byte[] sanitized, out int removed) && removed == 1,
                "Expected 1 PO connection stripped in v7500.");
            check(FbxBinaryConnectionSanitizer.ValidateBinaryStructure(sanitized), "Sanitized v7500 FBX must remain structurally valid.");
            string ascii = Encoding.ASCII.GetString(sanitized);
            check(!ascii.Contains("Constrained Object") && ascii.Contains("Take001.fbx"),
                "v7500 Takes subtree must survive rebasing.");
            check(sanitized[^footer.Length..].SequenceEqual(footer), "v7500 trailing footer must be preserved.");
        });

        test("FBX sanitizer leaves clean OO/OP files untouched and rejects invalid or ASCII inputs", () =>
        {
            byte[] clean = BuildFbx(7100, new[] { ConnOO(1, 2), ConnOP(3, 4, "DiffuseColor") }, includeTakes: false, footer: Array.Empty<byte>());
            check(!FbxBinaryConnectionSanitizer.TryStripPropertyConnections(clean, out _, out int removed) && removed == 0,
                "Clean FBX without PO/PP must return false.");

            byte[] ascii = Encoding.ASCII.GetBytes("; FBX 7.1.0 project file\nConnections: {\n}\n");
            check(!FbxBinaryConnectionSanitizer.TryStripPropertyConnections(ascii, out _, out _), "ASCII FBX must be rejected.");
            check(!FbxBinaryConnectionSanitizer.TryStripPropertyConnections(new byte[10], out _, out _), "Truncated data must be rejected.");

            byte[] corrupt = (byte[])clean.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(corrupt.AsSpan(27, 4), 99999999u);
            check(!FbxBinaryConnectionSanitizer.TryStripPropertyConnections(corrupt, out _, out _), "Corrupt node offset must be rejected.");
        });

        test("FBX file sanitizer writes only when PO/PP connections are present", () =>
        {
            string dir = Path.Combine(Path.GetTempPath(), "fbx-sanitizer-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string dirtyPath = Path.Combine(dir, "dirty.fbx");
                string cleanPath = Path.Combine(dir, "clean.fbx");
                string outDirty = Path.Combine(dir, "dirty.sanitized.fbx");
                string outClean = Path.Combine(dir, "clean.sanitized.fbx");

                File.WriteAllBytes(dirtyPath, BuildFbx(7100, new[] { ConnOO(1, 2), ConnPO(3, "Constrained Object", 4) }, true, new byte[] { 1, 2 }));
                File.WriteAllBytes(cleanPath, BuildFbx(7100, new[] { ConnOO(1, 2) }, false, Array.Empty<byte>()));

                check(FbxBinaryConnectionSanitizer.TrySanitizeFile(dirtyPath, outDirty, out int removed) && removed == 1 && File.Exists(outDirty),
                    "Expected sanitized output file for dirty FBX.");
                check(FbxBinaryConnectionSanitizer.ValidateBinaryStructure(File.ReadAllBytes(outDirty)),
                    "Written sanitized FBX file must be structurally valid.");
                check(!FbxBinaryConnectionSanitizer.TrySanitizeFile(cleanPath, outClean, out _) && !File.Exists(outClean),
                    "Clean FBX must not produce a temporary sanitized file.");
            }
            finally
            {
                Directory.Delete(dir, recursive: true);
            }
        });
    }

    private static byte[] BuildFbx(uint version, IEnumerable<Func<bool, int, byte[]>> connections, bool includeTakes, byte[] footer)
    {
        bool use64 = version >= 7500;
        int headerSize = use64 ? 25 : 13;
        using var stream = new MemoryStream();
        stream.Write(BinaryMagic);
        Span<byte> verBuf = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(verBuf, version);
        stream.Write(verBuf);

        WriteLeafNode(stream, (int)stream.Position, "Objects", Array.Empty<byte[]>(), use64, headerSize);

        var connChildren = connections.ToArray();
        WriteContainerNode(stream, (int)stream.Position, "Connections", use64, headerSize, childStart =>
        {
            var list = new List<byte[]>();
            int cursor = childStart;
            foreach (var factory in connChildren)
            {
                byte[] child = factory(use64, cursor);
                list.Add(child);
                cursor += child.Length;
            }
            return list;
        });

        if (includeTakes)
        {
            WriteContainerNode(stream, (int)stream.Position, "Takes", use64, headerSize, takesChildStart =>
            {
                using var takeStream = new MemoryStream();
                WriteContainerNode(takeStream, takesChildStart, "Take", use64, headerSize, innerStart =>
                {
                    using var fileStream = new MemoryStream();
                    WriteLeafNode(fileStream, innerStart, "FileName", new[] { PropString("Take001.fbx") }, use64, headerSize);
                    return new[] { fileStream.ToArray() };
                }, extraProps: new[] { PropString("Take 001") });
                return new[] { takeStream.ToArray() };
            });
        }

        stream.Write(new byte[headerSize]);
        stream.Write(footer);
        return stream.ToArray();
    }

    private static Func<bool, int, byte[]> ConnOO(long src, long dst) => (use64, start) =>
    {
        using var s = new MemoryStream();
        WriteLeafNode(s, start, "C", new[] { PropString("OO"), PropLong(src), PropLong(dst) }, use64, use64 ? 25 : 13);
        return s.ToArray();
    };

    private static Func<bool, int, byte[]> ConnOP(long src, long dst, string prop) => (use64, start) =>
    {
        using var s = new MemoryStream();
        WriteLeafNode(s, start, "C", new[] { PropString("OP"), PropLong(src), PropLong(dst), PropString(prop) }, use64, use64 ? 25 : 13);
        return s.ToArray();
    };

    private static Func<bool, int, byte[]> ConnPO(long src, string prop, long dst) => (use64, start) =>
    {
        using var s = new MemoryStream();
        WriteLeafNode(s, start, "C", new[] { PropString("PO"), PropLong(src), PropString(prop), PropLong(dst) }, use64, use64 ? 25 : 13);
        return s.ToArray();
    };

    private static Func<bool, int, byte[]> ConnPP(long src, string srcProp, long dst, string dstProp) => (use64, start) =>
    {
        using var s = new MemoryStream();
        WriteLeafNode(s, start, "C", new[] { PropString("PP"), PropLong(src), PropString(srcProp), PropLong(dst), PropString(dstProp) }, use64, use64 ? 25 : 13);
        return s.ToArray();
    };

    private static void WriteLeafNode(Stream stream, int startOffset, string name, byte[][] props, bool use64, int headerSize)
    {
        byte[] nameBytes = Encoding.ASCII.GetBytes(name);
        int propLen = props.Sum(p => p.Length);
        int endOffset = startOffset + headerSize + nameBytes.Length + propLen;
        WriteHeader(stream, endOffset, props.Length, propLen, (byte)nameBytes.Length, use64);
        stream.Write(nameBytes);
        foreach (byte[] prop in props)
            stream.Write(prop);
    }

    private static void WriteContainerNode(Stream stream, int startOffset, string name, bool use64, int headerSize,
        Func<int, IReadOnlyList<byte[]>> buildChildren, byte[][]? extraProps = null)
    {
        byte[] nameBytes = Encoding.ASCII.GetBytes(name);
        int propCount = extraProps?.Length ?? 0;
        int propLen = extraProps?.Sum(p => p.Length) ?? 0;
        int childrenStart = startOffset + headerSize + nameBytes.Length + propLen;
        var children = buildChildren(childrenStart);
        int childrenLen = children.Sum(c => c.Length) + headerSize;
        int endOffset = childrenStart + childrenLen;
        WriteHeader(stream, endOffset, propCount, propLen, (byte)nameBytes.Length, use64);
        stream.Write(nameBytes);
        if (extraProps != null)
            foreach (byte[] prop in extraProps)
                stream.Write(prop);
        foreach (byte[] child in children)
            stream.Write(child);
        stream.Write(new byte[headerSize]);
    }

    private static void WriteHeader(Stream stream, int endOffset, int numProps, int propListLen, byte nameLen, bool use64)
    {
        Span<byte> buf = stackalloc byte[25];
        if (use64)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(buf[..8], (ulong)endOffset);
            BinaryPrimitives.WriteUInt64LittleEndian(buf[8..16], (ulong)numProps);
            BinaryPrimitives.WriteUInt64LittleEndian(buf[16..24], (ulong)propListLen);
            buf[24] = nameLen;
            stream.Write(buf);
        }
        else
        {
            BinaryPrimitives.WriteUInt32LittleEndian(buf[..4], (uint)endOffset);
            BinaryPrimitives.WriteUInt32LittleEndian(buf[4..8], (uint)numProps);
            BinaryPrimitives.WriteUInt32LittleEndian(buf[8..12], (uint)propListLen);
            buf[12] = nameLen;
            stream.Write(buf[..13]);
        }
    }

    private static byte[] PropString(string value)
    {
        byte[] text = Encoding.ASCII.GetBytes(value);
        byte[] prop = new byte[5 + text.Length];
        prop[0] = (byte)'S';
        BinaryPrimitives.WriteUInt32LittleEndian(prop.AsSpan(1, 4), (uint)text.Length);
        text.CopyTo(prop, 5);
        return prop;
    }

    private static byte[] PropLong(long value)
    {
        byte[] prop = new byte[9];
        prop[0] = (byte)'L';
        BinaryPrimitives.WriteInt64LittleEndian(prop.AsSpan(1, 8), value);
        return prop;
    }
}
