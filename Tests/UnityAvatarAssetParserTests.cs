using System;
using System.IO;
using System.Linq;
using UnityPackageImporter.Models;

internal static class UnityAvatarAssetParserTests
{
    internal static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("UnityAvatarAssetParser extracts human bones and m_TOS paths from Avatar asset", () =>
        {
            string yaml =
                "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!90 &9000000\nAvatar:\n" +
                "  m_Name: TestAvatar\n" +
                "  m_Avatar:\n" +
                "    m_TOS:\n" +
                "      1001: Armature/Hips\n" +
                "      1002: Armature/Hips/Spine\n" +
                "  m_HumanDescription:\n" +
                "    serializedVersion: 3\n" +
                "    m_Human:\n" +
                "    - m_BoneName: Hips\n" +
                "      m_HumanName: Hips\n" +
                "    - m_BoneName: Spine\n" +
                "      m_HumanName: Spine\n";
            var parsed = UnityAvatarAssetParser.Parse(yaml);
            check(parsed.HumanBones.Count == 2, $"Expected 2 human bones, got {parsed.HumanBones.Count}");
            check(parsed.HumanBones[0] == ("Hips", "Hips") && parsed.HumanBones[1] == ("Spine", "Spine"), "Parsed bone mapping mismatch.");
            check(parsed.BonePaths.Contains("Armature/Hips") && parsed.BonePaths.Contains("Armature/Hips/Spine"), "m_TOS paths missing.");
        });

        test("UnityAvatarAssetParser returns empty on missing or non-humanoid Avatar assets", () =>
        {
            var missing = UnityAvatarAssetParser.ParseAssetOrModelMeta(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".asset"));
            check(missing.HumanBones.Count == 0 && missing.BonePaths.Count == 0, "Missing file must return empty result.");
            var empty = UnityAvatarAssetParser.Parse("--- !u!90 &9000000\nAvatar:\n  m_Name: GenericRig\n");
            check(empty.HumanBones.Count == 0, "Generic rig must return empty bones.");
        });

        test("AvatarPackageIndex extracts Animator avatar references and skips zero avatars", () =>
        {
            string yaml =
                "--- !u!1 &10\nGameObject:\n  m_Name: AvatarRoot\n" +
                "--- !u!95 &20\nAnimator:\n  m_GameObject: {fileID: 10}\n  m_Avatar: {fileID: 9000000, guid: aabbccddeeff00112233445566778899, type: 2}\n" +
                "--- !u!95 &21\nAnimator:\n  m_GameObject: {fileID: 10}\n  m_Avatar: {fileID: 0}\n";
            var manifest = AvatarPackageIndex.ParseText(yaml, "avatar.prefab");
            check(manifest.Animators.Count == 1, $"Expected 1 Animator with valid avatar guid, got {manifest.Animators.Count}");
            check(manifest.Animators[0].GameObjectFileId == 10 &&
                manifest.Animators[0].Avatar.Guid == "aabbccddeeff00112233445566778899", "Animator avatar reference mismatch.");
        });

        test("AvatarPackageIndex reads inline Animator avatars, SourcePath, and block-style references", () =>
        {
            string yaml =
                "--- !u!1 &10\nGameObject:\n  m_Name: AvatarRoot\n" +
                "--- !u!95 &20\nAnimator:\n  m_GameObject:\n    fileID: 10\n  m_Avatar:\n    fileID: 9001\n";
            var manifest = AvatarPackageIndex.ParseText(yaml, "inline.prefab");
            check(manifest.Animators.Count == 1, $"Expected 1 inline Animator, got {manifest.Animators.Count}");
            check(manifest.Animators[0].SourcePath == "inline.prefab" &&
                manifest.Animators[0].GameObjectFileId == 10 &&
                manifest.Animators[0].Avatar.FileId == 9001 &&
                !manifest.Animators[0].Avatar.HasGuid, "Inline Animator metadata mismatch.");
        });

        test("UnityAvatarAssetParser parses inline Avatar document and disambiguates m_TOS paths", () =>
        {
            string yaml =
                "--- !u!1 &1\nGameObject:\n  m_Name: Root\n" +
                "--- !u!90 &9001\nAvatar:\n  m_Name: InlineRig\n  m_Avatar:\n    m_TOS:\n      1: Armature/Hips/Spine/Head\n" +
                "  m_HumanDescription:\n    m_Human:\n    - m_BoneName: Head\n      m_HumanName: Head\n" +
                "--- !u!90 &9002\nAvatar:\n  m_Name: OtherRig\n  m_HumanDescription:\n    m_Human:\n    - m_BoneName: Wrong\n      m_HumanName: Head\n";
            var parsed = UnityAvatarAssetParser.ParseInlineAvatar(yaml, 9001);
            check(parsed.HumanBones.Single() == ("Head", "Head"), "Inline Avatar parser failed to select fileID 9001.");

            var root = new TestNode("Root");
            var armature = new TestNode("Armature", root);
            var hips = new TestNode("Hips", armature);
            var spine = new TestNode("Spine", hips);
            var head = new TestNode("Head", spine);
            var extraHead = new TestNode("Head", new TestNode("Extra", root));
            var resolved = UnityAvatarAssetParser.ResolveBones(root, parsed, n => n.Children, n => n.Name,
                new[] { root, armature, hips, spine, head, extraHead });
            check(resolved["Head"] == head && resolved["Head"] != extraHead, "ResolveBones did not prefer exact m_TOS path.");
        });

        test("UnityAvatarAssetParser.FromModelMeta derives skeleton paths despite unrelated duplicate nodes", () =>
        {
            string metaText =
                "fileFormatVersion: 2\nguid: 4966b80a66479bb41b98ec02a92d74a7\nModelImporter:\n" +
                "  animationType: 3\n  avatarSetup: 1\n  humanDescription:\n    human:\n" +
                "    - boneName: Head\n      humanName: Head\n    skeleton:\n" +
                "    - name: ModelRoot(Clone)\n      parentName: ''\n" +
                "    - name: Armature\n      parentName: ModelRoot(Clone)\n" +
                "    - name: Hips\n      parentName: Armature\n" +
                "    - name: Head\n      parentName: Hips\n" +
                "    - name: Ornament\n      parentName: ModelRoot(Clone)\n" +
                "    - name: Ornament\n      parentName: Hips\n";
            var parsed = UnityAvatarAssetParser.FromModelMeta(ModelMetaParser.Parse(metaText));
            check(parsed.BonePaths.Contains("Armature/Hips/Head"), "Expected skeleton path to be derived from ModelMeta.");

            var root = new TestNode("AvatarRoot");
            var head = new TestNode("Head", new TestNode("Hips", new TestNode("Armature", root)));
            var outfitHead = new TestNode("Head", new TestNode("Outfit", root));
            var resolved = UnityAvatarAssetParser.ResolveBones(root, parsed, n => n.Children, n => n.Name,
                new[] { root, head, outfitHead });
            check(resolved["Head"] == head && resolved["Head"] != outfitHead, "FromModelMeta paths did not disambiguate duplicate bone names.");
        });
    }

    private sealed class TestNode
    {
        internal string Name { get; }
        internal System.Collections.Generic.List<TestNode> Children { get; } = new();
        internal TestNode(string name, TestNode? parent = null) { Name = name; parent?.Children.Add(this); }
    }
}
