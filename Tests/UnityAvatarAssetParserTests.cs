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
    }
}
