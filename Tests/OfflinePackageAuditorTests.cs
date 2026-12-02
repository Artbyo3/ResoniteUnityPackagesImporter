#nullable enable
using System;
using System.IO;
using UnityPackageImporter.Models;

internal static class OfflinePackageAuditorTests
{
    internal static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("OfflinePackageAuditor audits synthetic extracted package read-only and rejects missing paths", () =>
        {
            check(OfflinePackageAuditor.Run(Path.Combine(Path.GetTempPath(), "missing-" + Guid.NewGuid().ToString("N"))) == 2,
                "Missing directory should return exit code 2.");

            string root = Path.Combine(Path.GetTempPath(), "offline-audit-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                string pkgDir = Path.Combine(root, "PKG00001");
                string assetsDir = Path.Combine(pkgDir, "Assets");
                Directory.CreateDirectory(assetsDir);

                string prefabPath = Path.Combine(assetsDir, "Avatar.prefab");
                File.WriteAllText(prefabPath,
                    "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n" +
                    "--- !u!1 &1\nGameObject:\n  m_Name: Avatar\n  m_IsActive: 1\n  m_Component:\n  - component: {fileID: 2}\n  - component: {fileID: 3}\n" +
                    "--- !u!4 &2\nTransform:\n  m_GameObject: {fileID: 1}\n  m_Father: {fileID: 0}\n  m_Children: []\n" +
                    "--- !u!114 &3\nMonoBehaviour:\n  m_GameObject: {fileID: 1}\n  m_Script: {fileID: -1427037861, guid: 67cc4cb7839cd3741b63733d5adf0442, type: 3}\n");
                File.WriteAllText(prefabPath + ".meta", "fileFormatVersion: 2\nguid: 11111111111111111111111111111111\n");

                int beforeCount = Directory.GetFiles(pkgDir, "*", SearchOption.AllDirectories).Length;
                int exit = OfflinePackageAuditor.Run(root);
                int afterCount = Directory.GetFiles(pkgDir, "*", SearchOption.AllDirectories).Length;

                check(exit == 0, "Expected exit code 0 for valid synthetic package directory.");
                check(beforeCount == afterCount, "Auditor must not create or delete files inside audited packages.");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        });
    }
}
