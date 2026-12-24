using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using UnityPackageImporter.Extractor;
using UnityPackageImporter.Models;

internal static class BlockedSceneAutoCommitTests
{
    private const string SceneGuid = "16016016016016016016016016016016";
    private const string MissingPrefabGuid = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string ScriptGuid = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    internal static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("Auto-commit keeps reconstruction-blocked scenes staged instead of throwing", () =>
        {
            string source = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "UnityPackageImporter", "Models", "UnityProjectImporter.cs"));
            int start = source.IndexOf("AvatarImportSelection.AutoCommitScenes", StringComparison.Ordinal);
            int end = source.IndexOf("stationHandle.CompleteSuccessAsync", start, StringComparison.Ordinal);
            check(start >= 0 && end > start, "Could not locate the scene auto-commit block.");
            string block = source[start..end];
            check(!block.Contains("Require(ImportOutputAction.KeepObject)", StringComparison.Ordinal),
                "Auto-commit must not throw Require when a reconstructed scene is blocked.");
            check(block.Contains("preparedItems.Add", StringComparison.Ordinal),
                "A scene that cannot be kept must stay staged so the station can show its blocked status.");
            check(block.Contains("Commit(", StringComparison.Ordinal),
                "Ready ordinary scenes must still auto-commit.");
        });

        test("Issue 160 fixture extracts as a scene-only package with nine reconstruction failures", () =>
        {
            string root = Path.Combine(Path.GetTempPath(), "blocked-scene-160-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string package = Path.Combine(root, "blocked-scene-160.unitypackage");
                WriteFixturePackage(package);
                string cache = Path.Combine(root, "cache");
                var extracted = UnityPackageExtractor.Unpack(package, cache);
                var index = UnityPackageAssetIndex.Build(extracted);
                check(index.Prefabs.Count == 0 && index.Scenes.Count == 1,
                    "Issue 160 is a scene-only package with no prefabs.");
                string scenePath = index.Scenes.Values.Single();
                string yaml = File.ReadAllText(scenePath);
                var manifest = AvatarPackageIndex.ParseText(yaml, scenePath);
                check(!manifest.IsAvatarPrefab && !manifest.IsModularAvatarAttachment,
                    "The fixture must remain an ordinary environment scene.");
                check(AvatarImportSelection.AutoCommitScenes(manifest.IsAvatarPrefab, false),
                    "A scene-only package still takes the auto-commit path.");
                int failedGameObjects = CountFailedPrefabGameObjects(yaml);
                int failedMonoBehaviours = CountMonoBehavioursOnFailedGameObjects(yaml);
                check(failedGameObjects == 3 && failedMonoBehaviours == 6,
                    "The fixture must reproduce the reported 3 GameObject and 6 MonoBehaviour reconstruction failures.");
                var blocked = ImportResult.Evaluate(true, false, NativeAvatarReadiness.NotApplicable, 0, 0,
                    failedGameObjects + failedMonoBehaviours);
                check(!blocked.StructureReady && blocked.FailedObjectCount == 9 &&
                    blocked.Issues.Contains(ImportResultIssue.ReconstructionFailed) &&
                    !blocked.CanPerform(ImportOutputAction.KeepObject) &&
                    !AvatarImportSelection.CanAutoCommitScene(blocked),
                    "Nine failed objects must block Keep in World and skip auto-commit.");
                var gate = ImportActionPolicy.EvaluateMainAction(blocked, false, false, true, true, false, false);
                check(!gate.Enabled && gate.Blockers.Contains(ImportActionBlocker.StructureNotReady) &&
                    ImportActionPolicy.ReportsFailure(gate),
                    "The staged scene must surface a blocked Keep in World action.");
                check(OfflinePackageAuditor.Run(root) == 0, "The extracted fixture must run through the offline auditor.");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        });
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "Tests", "Importer.RegressionTests.csproj")) &&
                Directory.Exists(Path.Combine(directory.FullName, "UnityPackageImporter")))
                return directory.FullName;
        throw new DirectoryNotFoundException("Cannot find repository root above the regression test executable.");
    }

    private static string SceneYaml()
    {
        var yaml = new StringBuilder();
        yaml.Append("%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n");
        yaml.Append("--- !u!1 &1\nGameObject:\n  m_Name: SceneRoot\n  m_IsActive: 1\n  m_Component:\n  - component: {fileID: 2}\n");
        yaml.Append("--- !u!4 &2\nTransform:\n  m_GameObject: {fileID: 1}\n  m_Father: {fileID: 0}\n  m_Children: []\n");
        int monoId = 20;
        foreach (int gameObjectId in new[] { 10, 11, 12 })
        {
            yaml.Append("--- !u!1 &").Append(gameObjectId)
                .Append("\nGameObject:\n  m_CorrespondingSourceObject: {fileID: 100000, guid: ")
                .Append(MissingPrefabGuid)
                .Append(", type: 3}\n  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}\n");
            for (int i = 0; i < 2; i++)
            {
                yaml.Append("--- !u!114 &").Append(monoId)
                    .Append("\nMonoBehaviour:\n  m_GameObject: {fileID: ").Append(gameObjectId)
                    .Append("}\n  m_Enabled: 1\n  m_Script: {fileID: 11500000, guid: ")
                    .Append(ScriptGuid).Append(", type: 3}\n");
                monoId++;
            }
        }
        return yaml.ToString();
    }

    private static void WriteFixturePackage(string path)
    {
        using var output = File.Create(path);
        using var gzip = new GZipStream(output, CompressionMode.Compress);
        using var writer = new TarWriter(gzip, TarEntryFormat.Ustar);
        WriteEntry(writer, SceneGuid + "/asset", SceneYaml());
        WriteEntry(writer, SceneGuid + "/asset.meta", "fileFormatVersion: 2\nguid: " + SceneGuid + "\n");
        WriteEntry(writer, SceneGuid + "/pathname", "Assets/BlockedScene.unity\n\0");
    }

    private static void WriteEntry(TarWriter writer, string name, string content)
    {
        using var data = new MemoryStream(Encoding.UTF8.GetBytes(content));
        writer.WriteEntry(new UstarTarEntry(TarEntryType.RegularFile, name) { DataStream = data });
    }

    private static int CountFailedPrefabGameObjects(string yaml) =>
        yaml.Split("--- !u!1 &", StringSplitOptions.RemoveEmptyEntries)
            .Count(document => document.Contains("m_CorrespondingSourceObject:", StringComparison.Ordinal) &&
                document.Contains(MissingPrefabGuid, StringComparison.Ordinal));

    private static int CountMonoBehavioursOnFailedGameObjects(string yaml)
    {
        var failed = new HashSet<string>(StringComparer.Ordinal) { "10", "11", "12" };
        return yaml.Split("--- !u!114 &", StringSplitOptions.RemoveEmptyEntries)
            .Count(document => failed.Any(id => document.Contains("m_GameObject: {fileID: " + id + "}", StringComparison.Ordinal)));
    }
}
