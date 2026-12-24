#nullable enable
using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using UnityPackageImporter.Extractor;
using UnityPackageImporter.Models;
using YamlDotNet.RepresentationModel;

internal static class YamlDotNetUpgradeTests
{
    private const string CyclicYaml = "? &a [*a]\n: value\n";
    private const string PrefabYaml =
        "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n" +
        "--- !u!1 &1\nGameObject:\n  m_Name: FixtureAvatar\n  m_IsActive: 1\n  m_Component:\n  - component: {fileID: 2}\n" +
        "--- !u!4 &2\nTransform:\n  m_GameObject: {fileID: 1}\n  m_Father: {fileID: 0}\n  m_Children: []\n  m_LocalPosition: {x: 0, y: 0, z: 0}\n";
    private const string SceneYaml =
        "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n" +
        "--- !u!1 &10\nGameObject:\n  m_Name: FixtureSceneRoot\n  m_IsActive: 1\n  m_Component:\n  - component: {fileID: 20}\n" +
        "--- !u!4 &20\nTransform:\n  m_GameObject: {fileID: 10}\n  m_Father: {fileID: 0}\n  m_Children: []\n  m_LocalPosition: {x: 1, y: 2, z: 3}\n";

    internal static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("YamlStream loads, hashes, and compares a self-aliasing mapping key", () =>
        {
            var first = Load(CyclicYaml);
            var second = Load(CyclicYaml);
            var differing = Load("? &a [*a]\n: other\n");
            check(first.Documents.Count == 1 && first.Documents[0].RootNode is YamlMappingNode, "Cyclic YAML must load as one mapping document.");
            _ = first.Documents[0].RootNode.GetHashCode();
            check(first.Documents[0].RootNode.Equals(first.Documents[0].RootNode), "A cyclic document must equal itself.");
            check(first.Documents[0].RootNode.Equals(second.Documents[0].RootNode), "Independently loaded cyclic documents must compare equal.");
            check(!first.Documents[0].RootNode.Equals(differing.Documents[0].RootNode), "Cyclic documents that differ outside the cycle must not compare equal.");
        });

        test("Generated unitypackage fixture unpacks Unity-tagged prefab and scene YAML", () =>
        {
            string root = Path.Combine(Path.GetTempPath(), "yamldotnet-upgrade-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string package = WriteFixturePackage(root);
                string cache = Path.Combine(root, "extracted");
                var files = UnityPackageExtractor.Unpack(package, cache);
                string prefab = files.Single(path => path.EndsWith("FixtureAvatar.prefab", StringComparison.Ordinal));
                string scene = files.Single(path => path.EndsWith("FixtureScene.unity", StringComparison.Ordinal));
                string cyclic = files.Single(path => path.EndsWith("Cyclic.asset", StringComparison.Ordinal));

                var prefabStream = Load(File.ReadAllText(prefab));
                var sceneStream = Load(File.ReadAllText(scene));
                check(prefabStream.Documents.Count == 2, "Fixture prefab must keep both Unity-tagged documents.");
                check(sceneStream.Documents.Count == 2, "Fixture scene must keep both Unity-tagged documents.");
                check(Name(prefabStream, "1") == "FixtureAvatar", "Fixture prefab GameObject name was not preserved.");
                check(Name(sceneStream, "10") == "FixtureSceneRoot", "Fixture scene GameObject name was not preserved.");

                var cyclicStream = Load(File.ReadAllText(cyclic));
                _ = cyclicStream.Documents[0].RootNode.GetHashCode();
                check(cyclicStream.Documents[0].RootNode.Equals(cyclicStream.Documents[0].RootNode), "Cyclic YAML extracted from the package must hash and compare.");

                var index = UnityPackageAssetIndex.Build(Directory.GetFiles(cache, "*", SearchOption.AllDirectories));
                check(index.Prefabs.Count == 1 && index.Scenes.Count == 1, "Asset index must find the fixture prefab and scene.");
                check(OfflinePackageAuditor.Run(cache) == 0, "Offline auditor must accept the generated Unity YAML fixture.");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        });
    }

    private static YamlStream Load(string yaml)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        return stream;
    }

    private static string Name(YamlStream stream, string anchor)
    {
        var document = stream.Documents.Single(item => item.RootNode.Anchor.Value == anchor);
        var mapping = (YamlMappingNode)document.RootNode;
        var body = (YamlMappingNode)mapping.Children.Values.Single();
        return ((YamlScalarNode)body[new YamlScalarNode("m_Name")]).Value ?? "";
    }

    private static string WriteFixturePackage(string root)
    {
        string package = Path.Combine(root, "yamldotnet-upgrade.unitypackage");
        using var output = File.Create(package);
        using var gzip = new GZipStream(output, CompressionMode.Compress);
        using var writer = new TarWriter(gzip, TarEntryFormat.Ustar);
        WriteAsset(writer, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "Assets/FixtureAvatar.prefab", PrefabYaml);
        WriteAsset(writer, "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", "Assets/FixtureScene.unity", SceneYaml);
        WriteAsset(writer, "cccccccccccccccccccccccccccccccc", "Assets/Cyclic.asset", CyclicYaml);
        return package;
    }

    private static void WriteAsset(TarWriter writer, string guid, string pathname, string content)
    {
        WriteEntry(writer, guid + "/pathname", pathname + "\n");
        WriteEntry(writer, guid + "/asset", content);
        WriteEntry(writer, guid + "/asset.meta", "fileFormatVersion: 2\nguid: " + guid + "\n");
    }

    private static void WriteEntry(TarWriter writer, string path, string content)
    {
        using var data = new MemoryStream(Encoding.UTF8.GetBytes(content));
        writer.WriteEntry(new UstarTarEntry(TarEntryType.RegularFile, path) { DataStream = data });
    }
}
