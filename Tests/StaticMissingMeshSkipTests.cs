using UnityPackageImporter.Extractor;
using UnityPackageImporter.Models;

internal static class StaticMissingMeshSkipTests
{
    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "Tests", "Importer.RegressionTests.csproj")) &&
                Directory.Exists(Path.Combine(directory.FullName, "UnityPackageImporter")))
                return directory.FullName;
        throw new DirectoryNotFoundException("Cannot find repository root above the regression test executable.");
    }

    internal static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("Static MeshRenderer missing mesh is skipped with a warning instead of throwing", () =>
        {
            string root = FindRepositoryRoot();
            string staticImport = File.ReadAllText(Path.Combine(root, "UnityPackageImporter",
                "FrooxEngineRepresentation", "GameObjectTypes", "StaticMeshRendererImport.cs"));
            string renderer = File.ReadAllText(Path.Combine(root, "UnityPackageImporter",
                "FrooxEngineRepresentation", "GameObjectTypes", "SkinnedMeshRenderer.cs"));
            int missingMesh = staticImport.IndexOf("StaticRendererResolution.MissingMesh", StringComparison.Ordinal);
            check(missingMesh >= 0, "Static import must classify a missing mesh through MeshReferenceLookup.");
            int missingFlag = staticImport.IndexOf("HasMissingMeshReference = true", missingMesh, StringComparison.Ordinal);
            check(missingFlag >= 0, "Static import must record a missing mesh reference.");
            string afterFlag = staticImport.Substring(missingFlag, Math.Min(700, staticImport.Length - missingFlag));
            int warnAt = afterFlag.IndexOf("UnityPackageImporter.Warn", StringComparison.Ordinal);
            int skipReturn = afterFlag.IndexOf("return;", StringComparison.Ordinal);
            int throwAt = afterFlag.IndexOf("throw ", StringComparison.Ordinal);
            check(warnAt >= 0 && skipReturn > warnAt && (throwAt < 0 || skipReturn < throwAt),
                "A static renderer with a missing mesh must warn and return instead of throwing.");
            check(afterFlag.Contains("Renderer skipped; owning object retained.", StringComparison.Ordinal),
                "The skip warning must keep the owning object.");
            int staticCall = renderer.IndexOf("await InstantiateStaticAsync(importer);", StringComparison.Ordinal);
            check(staticCall >= 0, "SkinnedMeshRenderer must instantiate static meshes through InstantiateStaticAsync.");
            int reconstruct = renderer.IndexOf("could not be reconstructed", staticCall, StringComparison.Ordinal);
            check(reconstruct > staticCall, "The unresolved renderer failure must remain after static instantiation.");
            string afterStatic = renderer[staticCall..reconstruct];
            check(afterStatic.Contains("HasMissingMeshReference", StringComparison.Ordinal) &&
                afterStatic.Contains("return;", StringComparison.Ordinal),
                "A skipped static renderer must return before the unresolved-mesh reconstruction failure.");
            var skipped = ImportResult.Evaluate(true, false, NativeAvatarReadiness.Ready, 0, 0, 0,
                missingMeshReferences: 1);
            check(skipped.StructureReady && skipped.FailedObjectCount == 0 &&
                skipped.CanPerform(ImportOutputAction.CreateAvatar),
                "A skipped missing mesh must not block structure readiness.");
        });
        test("Missing static mesh fixture extracts a class 23 renderer whose mesh subasset is absent", () =>
        {
            string root = FindRepositoryRoot();
            string fixture = Path.Combine(root, "Tests", "Fixtures", "missing-static-mesh-renderer.unitypackage");
            check(File.Exists(fixture), "The generated missing-static-mesh fixture must be present.");
            string extractRoot = Path.Combine(Path.GetTempPath(), "missing-static-mesh-" + Guid.NewGuid().ToString("N"));
            try
            {
                var files = UnityPackageExtractor.Unpack(fixture, extractRoot);
                string prefab = files.Single(path => path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase));
                string mesh = files.Single(path => path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase));
                string prefabYaml = File.ReadAllText(prefab);
                string meshYaml = File.ReadAllText(mesh);
                check(prefabYaml.Contains("--- !u!23 &23000", StringComparison.Ordinal) &&
                    prefabYaml.Contains("MeshRenderer:", StringComparison.Ordinal),
                    "The fixture must contain a Unity class 23 MeshRenderer.");
                check(prefabYaml.Contains("fileID: 4399999, guid: 22222222222222222222222222222222", StringComparison.Ordinal),
                    "The MeshFilter must reference the absent mesh subasset.");
                check(meshYaml.Contains("--- !u!43 &4300000", StringComparison.Ordinal) &&
                    !meshYaml.Contains("--- !u!43 &4399999", StringComparison.Ordinal),
                    "The packaged mesh asset must omit the referenced subasset.");
                var parsed = UnitySerializedMesh.Parse(meshYaml, 4300000);
                check(parsed.Positions.Length == 3, "The present mesh subasset must still decode.");
                bool missingRejected = false;
                try { UnitySerializedMesh.Parse(meshYaml, 4399999); }
                catch (InvalidDataException) { missingRejected = true; }
                check(missingRejected, "The referenced missing mesh subasset must not decode from the packaged asset.");
                check(OfflinePackageAuditor.Run(extractRoot) == 0, "Offline audit must accept the extracted fixture.");
            }
            finally
            {
                if (Directory.Exists(extractRoot)) Directory.Delete(extractRoot, true);
            }
        });
    }
}
