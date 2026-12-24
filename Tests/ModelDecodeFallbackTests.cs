using UnityPackageImporter.Models;

namespace Assimp
{
    internal sealed class AssimpException : Exception
    {
        public AssimpException(string message) : base(message) { }
    }
}

internal static class ModelDecodeFallbackTests
{
    internal static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("Successful Assimp decode does not invoke the FBX sanitizer", () =>
        {
            int sanitizeCalls = 0;
            var result = ModelDecodeFallback.Decode("model.fbx", path => "scene:" + path,
                trySanitize: (_, _) =>
                {
                    sanitizeCalls++;
                    return new SanitizeAttempt(false, 0);
                });
            check(result.Status == ModelDecodeStatus.Imported && result.Scene == "scene:model.fbx" && sanitizeCalls == 0,
                "A successful first decode must skip sanitizer fallback.");
        });

        test("FbxInvalidIdType Assimp failure sanitizes and retries", () =>
        {
            string source = WriteTemp("source-id.fbx", new byte[] { 1, 2, 3 });
            try
            {
                var result = ModelDecodeFallback.Decode(source, path =>
                {
                    if (path == source)
                        throw new Assimp.AssimpException("Error importing file: FBX-Parser (TOK_DATA, offset 0x20) failed to parse ID, unexpected data type, expected L(ong) (binary)");
                    return "recovered";
                }, trySanitize: (_, destination) =>
                {
                    File.WriteAllBytes(destination, new byte[] { 9 });
                    return new SanitizeAttempt(true, 2);
                });
                check(result.Status == ModelDecodeStatus.Recovered && result.Scene == "recovered" && result.StrippedConnections == 2,
                    "The ID-type Assimp failure must still recover through the sanitizer.");
            }
            finally { File.Delete(source); }
        });

        test("Any other Assimp decode failure also tries the sanitizer fallback", () =>
        {
            string source = WriteTemp("source-parser.fbx", new byte[] { 4, 5, 6 });
            try
            {
                int sanitizeCalls = 0;
                var result = ModelDecodeFallback.Decode(source, path =>
                {
                    if (path == source)
                        throw new Assimp.AssimpException("Error importing file: FBX-DOM (synthetic) invalid data");
                    return "recovered-parser";
                }, trySanitize: (_, destination) =>
                {
                    sanitizeCalls++;
                    File.WriteAllBytes(destination, new byte[] { 8 });
                    return new SanitizeAttempt(true, 1);
                });
                check(sanitizeCalls == 1 && result.Status == ModelDecodeStatus.Recovered && result.Scene == "recovered-parser",
                    "Parser and other Assimp decode failures must use the same sanitizer fallback.");
            }
            finally { File.Delete(source); }
        });

        test("Unreadable model is skipped when sanitizer cannot recover it", () =>
        {
            string source = WriteTemp("source-skip.fbx", new byte[] { 7 });
            try
            {
                var result = ModelDecodeFallback.Decode<string>(source, _ =>
                    throw new Assimp.AssimpException("unrecognized synthetic message"),
                    trySanitize: (_, _) => new SanitizeAttempt(false, 0));
                check(result.Status == ModelDecodeStatus.Skipped && result.Scene == null && result.Error is Assimp.AssimpException,
                    "A model that still fails after fallback must be skipped instead of aborting.");
                check(ModelDecodeFallback.SkipWarning("avatar.fbx").Contains("missing meshes", StringComparison.Ordinal),
                    "Skip warning must tell the caller that dependent renderers become missing meshes.");
            }
            finally { File.Delete(source); }
        });

        test("Sanitizer recovery that still fails Assimp decode skips the model", () =>
        {
            string source = WriteTemp("source-retry.fbx", new byte[] { 1 });
            try
            {
                var result = ModelDecodeFallback.Decode<string>(source, _ =>
                    throw new Assimp.AssimpException("Error importing file: Unexpected end of file in synthetic-data"),
                    trySanitize: (_, destination) =>
                    {
                        File.WriteAllBytes(destination, new byte[] { 2 });
                        return new SanitizeAttempt(true, 1);
                    });
                check(result.Status == ModelDecodeStatus.Skipped && result.StrippedConnections == 1,
                    "A sanitizer retry that still fails must skip the model.");
            }
            finally { File.Delete(source); }
        });

        test("Non-Assimp decode errors still propagate", () =>
        {
            bool threw = false;
            try
            {
                ModelDecodeFallback.Decode<string>("missing.fbx", _ => throw new FileNotFoundException("missing.fbx"));
            }
            catch (FileNotFoundException)
            {
                threw = true;
            }
            check(threw, "File and other non-Assimp failures must not be treated as skippable decode errors.");
        });

        test("Skipped model stays present so renderers resolve as missing meshes", () =>
        {
            check(MeshReferenceLookup.Evaluate(true, 42, Array.Empty<long>()) == MeshReferenceOutcome.MissingReference,
                "A skipped but indexed model must produce a missing mesh reference, not a missing model failure.");
            check(ModelDecodeFallback.MissingMeshWarning(17, "model-guid").Contains("skipped after Assimp decode failure", StringComparison.Ordinal),
                "Renderer warning must identify the skipped Assimp decode.");
        });

        test("Truncated FBX 7400 Assimp parser failure skips the model after sanitizer fallback", () =>
        {
            string source = WriteTemp("truncated-7400.fbx",
                "Kaydara FBX Binary  \0\x1a\0"u8.ToArray().Concat(BitConverter.GetBytes(7400u)).Concat(new byte[16]).ToArray());
            try
            {
                var result = ModelDecodeFallback.Decode<string>(source, _ =>
                    throw new Assimp.AssimpException("Error importing file: FBX-Parser unexpected end of file"));
                check(result.Status == ModelDecodeStatus.Skipped && result.Error is Assimp.AssimpException,
                    "A truncated FBX 7400 Assimp parser failure must skip the model instead of aborting.");
                check(ReportFailureDetails.Assimp(result.Error!.Message) != ReportFailureReason.FbxInvalidIdType,
                    "The truncated fixture error must stay outside the old FbxInvalidIdType-only gate.");
            }
            finally { File.Delete(source); }
        });

        test("Real FBX sanitizer recovers a dirty binary file after a generic Assimp failure", () =>
        {
            string dir = Path.Combine(Path.GetTempPath(), "model-decode-fallback-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string dirty = Path.Combine(dir, "dirty.fbx");
                File.WriteAllBytes(dirty, BuildDirtyFbx());
                var result = ModelDecodeFallback.Decode(dirty, path =>
                {
                    if (string.Equals(path, dirty, StringComparison.Ordinal))
                        throw new Assimp.AssimpException("Error importing file: FBX-Parser (synthetic) rejected data");
                    check(FbxBinaryConnectionSanitizer.ValidateBinaryStructure(File.ReadAllBytes(path)),
                        "Fallback retry must receive a structurally valid sanitized FBX.");
                    return "sanitized-scene";
                });
                check(result.Status == ModelDecodeStatus.Recovered && result.Scene == "sanitized-scene" && result.StrippedConnections == 1,
                    "Generic Assimp failures must recover when the binary sanitizer can strip unsupported connections.");
            }
            finally { Directory.Delete(dir, true); }
        });
    }

    private static string WriteTemp(string name, byte[] bytes)
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + "-" + name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static byte[] BuildDirtyFbx()
    {
        using var stream = new MemoryStream();
        stream.Write("Kaydara FBX Binary  \0\x1a\0"u8);
        stream.Write(BitConverter.GetBytes(7100u));
        WriteLeaf(stream, (int)stream.Position, "Objects", Array.Empty<byte[]>());
        WriteContainer(stream, (int)stream.Position, "Connections", childStart =>
        {
            using var child = new MemoryStream();
            WriteLeaf(child, childStart, "C", new[] { PropString("PO"), PropLong(3), PropString("Constrained Object"), PropLong(4) });
            return new[] { child.ToArray() };
        });
        stream.Write(new byte[13]);
        return stream.ToArray();
    }

    private static void WriteLeaf(Stream stream, int startOffset, string name, byte[][] props)
    {
        byte[] nameBytes = System.Text.Encoding.ASCII.GetBytes(name);
        int propLen = props.Sum(p => p.Length);
        int endOffset = startOffset + 13 + nameBytes.Length + propLen;
        WriteHeader(stream, endOffset, props.Length, propLen, (byte)nameBytes.Length);
        stream.Write(nameBytes);
        foreach (byte[] prop in props) stream.Write(prop);
    }

    private static void WriteContainer(Stream stream, int startOffset, string name, Func<int, byte[][]> buildChildren)
    {
        byte[] nameBytes = System.Text.Encoding.ASCII.GetBytes(name);
        int childrenStart = startOffset + 13 + nameBytes.Length;
        byte[][] children = buildChildren(childrenStart);
        int childrenLen = children.Sum(c => c.Length) + 13;
        int endOffset = childrenStart + childrenLen;
        WriteHeader(stream, endOffset, 0, 0, (byte)nameBytes.Length);
        stream.Write(nameBytes);
        foreach (byte[] child in children) stream.Write(child);
        stream.Write(new byte[13]);
    }

    private static void WriteHeader(Stream stream, int endOffset, int numProps, int propListLen, byte nameLen)
    {
        stream.Write(BitConverter.GetBytes((uint)endOffset));
        stream.Write(BitConverter.GetBytes((uint)numProps));
        stream.Write(BitConverter.GetBytes((uint)propListLen));
        stream.WriteByte(nameLen);
    }

    private static byte[] PropString(string value)
    {
        byte[] text = System.Text.Encoding.ASCII.GetBytes(value);
        byte[] prop = new byte[5 + text.Length];
        prop[0] = (byte)'S';
        BitConverter.GetBytes((uint)text.Length).CopyTo(prop, 1);
        text.CopyTo(prop, 5);
        return prop;
    }

    private static byte[] PropLong(long value)
    {
        byte[] prop = new byte[9];
        prop[0] = (byte)'L';
        BitConverter.GetBytes(value).CopyTo(prop, 1);
        return prop;
    }
}
