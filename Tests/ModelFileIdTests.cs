#nullable enable
using System;
using System.Collections.Generic;
using UnityPackageImporter.Models;

internal static class ModelFileIdTests
{
    internal static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("ModelMetaParser parses Unity internalIDToNameTable in normal and fallback YAML modes", () =>
        {
            string normalMeta = @"fileFormatVersion: 2
guid: aabbccddeeff00112233445566778899
ModelImporter:
  internalIDToNameTable:
  - first:
      1: 919132149155446097
    second: //RootNode
  - first:
      137: -52398401234567890
    second: //RootNode/root/Armature/Body
  meshes:
    globalScale: 1
";
            var parsed = ModelMetaParser.Parse(normalMeta);
            check(parsed.InternalIdToNameTable.Count == 2, $"Expected 2 internalIDToNameTable entries, got {parsed.InternalIdToNameTable.Count}.");
            check(parsed.InternalIdToNameTable[0] == (1, 919132149155446097, "//RootNode"), "First entry mismatch.");
            check(parsed.InternalIdToNameTable[1] == (137, -52398401234567890, "//RootNode/root/Armature/Body"), "Second entry mismatch.");

            string malformedYamlWithTab = normalMeta + "  humanDescription:\n\tbad: [unterminated\n";
            var fallback = ModelMetaParser.Parse(malformedYamlWithTab);
            check(fallback.InternalIdToNameTable.Count == 2, $"Fallback expected 2 entries, got {fallback.InternalIdToNameTable.Count}.");
            check(fallback.InternalIdToNameTable[1] == (137, -52398401234567890, "//RootNode/root/Armature/Body"), "Fallback second entry mismatch.");
        });

        test("UnityModelFileIdHelper formats nested renderer paths and resolves internalIDToNameTable before path hash", () =>
        {
            string nestedSkinned = UnityModelFileIdHelper.FormatHashInput(UnityModelClassId.SkinnedMeshRenderer, "//RootNode/root/Armature/Body");
            check(nestedSkinned == "Type:SkinnedMeshRenderer->//RootNode/root/Armature/Body/SkinnedMeshRenderer0",
                "Unexpected nested SkinnedMeshRenderer hash input: " + nestedSkinned);

            string goInput = UnityModelFileIdHelper.FormatHashInput(UnityModelClassId.GameObject, "//RootNode/root/Armature/Body");
            check(goInput == "Type:GameObject->//RootNode/root/Armature/Body0",
                "Unexpected GameObject hash input: " + goInput);

            string meshInput = UnityModelFileIdHelper.FormatHashInput(UnityModelClassId.Mesh, "Body");
            check(meshInput == "Type:Mesh->Body0",
                "Unexpected Mesh hash input: " + meshInput);

            var internalTable = new List<(int ClassId, long FileId, string Name)>
            {
                (137, -777123456789L, "//RootNode/root/Armature/Body"),
                (137, 111L, "Body"),
                (137, 222L, "Body"),
                (1, 333L, "Body")
            };
            var recycle = new Dictionary<long, string>
            {
                [13700002] = "FallbackObj",
                [13700003] = "AmbiguousObj",
                [13700004] = "AmbiguousObj"
            };

            string? hashedInput = null;
            long FakeHash(string input)
            {
                hashedInput = input;
                return -42L;
            }

            long byPath = UnityModelFileIdHelper.ResolveFileId(
                "Body", UnityModelClassId.SkinnedMeshRenderer, "//RootNode/root/Armature/Body",
                internalTable, recycle, FakeHash);
            check(byPath == -777123456789L && hashedInput == null, "Unique path match in internalIDToNameTable should win.");

            long byUniqueName = UnityModelFileIdHelper.ResolveFileId(
                "Body", UnityModelClassId.GameObject, "//RootNode/root/Other/Body",
                internalTable, recycle, FakeHash);
            check(byUniqueName == 333L && hashedInput == null, "Unique name match for classId in internalIDToNameTable should win.");

            long byRecycle = UnityModelFileIdHelper.ResolveFileId(
                "FallbackObj", UnityModelClassId.SkinnedMeshRenderer, "//RootNode/root/FallbackObj",
                internalTable, recycle, FakeHash);
            check(byRecycle == 13700002L && hashedInput == null, "Unique fileIDToRecycleName entry should resolve.");

            long ambiguousFallsBackToHash = UnityModelFileIdHelper.ResolveFileId(
                "AmbiguousObj", UnityModelClassId.SkinnedMeshRenderer, "//RootNode/root/Group/AmbiguousObj",
                internalTable, recycle, FakeHash);
            check(ambiguousFallsBackToHash == -42L &&
                  hashedInput == "Type:SkinnedMeshRenderer->//RootNode/root/Group/AmbiguousObj/SkinnedMeshRenderer0",
                "Ambiguous table entries must fall back to full-path hash.");
        });
    }
}
