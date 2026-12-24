using UnityPackageImporter.Models;

internal static class MeshReferenceLookupTests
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
        test("Present model with absent signed mesh ID produces a missing reference", () =>
        {
            check(MeshReferenceLookup.Evaluate(true, -7001, new long[] { 12, -17 }) == MeshReferenceOutcome.MissingReference,
                "An absent subasset in an imported model should be a warning.");
            check(MeshReferenceLookup.Evaluate(true, -7001, Array.Empty<long>()) == MeshReferenceOutcome.MissingReference,
                "An imported model with no candidate meshes should retain the missing-reference outcome.");
        });
        test("Present mesh resolves only by exact signed file ID", () =>
        {
            check(MeshReferenceLookup.Evaluate(true, -17, new long[] { 17, -17, 12 }) == MeshReferenceOutcome.Resolved,
                "An exact signed ID should resolve as before.");
            check(MeshReferenceLookup.Evaluate(true, -17, new long[] { 17 }) == MeshReferenceOutcome.MissingReference,
                "The opposite sign must not select a different mesh.");
        });
        test("Absent model remains a failure even with a matching candidate ID", () =>
        {
            check(MeshReferenceLookup.Evaluate(false, -17, new long[] { -17 }) == MeshReferenceOutcome.MissingModel,
                "A missing model must never be classified as an optional missing subasset.");
        });
        test("Only missing mesh references retain structure and output actions", () =>
        {
            var result = ImportResult.Evaluate(true, false, NativeAvatarReadiness.Ready, 0, 0, 0,
                missingMeshReferences: 2);
            check(result.StructureReady && result.CanPerform(ImportOutputAction.CreateAvatar) &&
                result.CanPerform(ImportOutputAction.KeepObject), "Missing meshes must not block valid output.");
            check(result.IsPartial && result.MissingMeshReferences == 2 &&
                result.Issues.SequenceEqual(new[] { ImportResultIssue.MissingMeshes }),
                "The warning must be counted and surface as its own partial-compatibility issue.");
        });
        test("Missing mesh warnings do not hide real reconstruction failures", () =>
        {
            var result = ImportResult.Evaluate(true, false, NativeAvatarReadiness.Ready, 0, 0, 1,
                missingMeshReferences: 1);
            check(!result.StructureReady && !result.CanPerform(ImportOutputAction.CreateAvatar) &&
                !result.CanPerform(ImportOutputAction.KeepObject), "A real failure must still block both actions.");
            check(result.Issues.Contains(ImportResultIssue.MissingMeshes) &&
                result.Issues.Contains(ImportResultIssue.ReconstructionFailed), "Both reasons must be retained.");
        });
        test("Installed copies retain missing mesh warning counts", () =>
        {
            var result = ImportResult.Evaluate(true, true, NativeAvatarReadiness.NotApplicable, 0, 0, 0,
                missingMeshReferences: 1).ForInstalledCopy();
            check(result.StructureReady && result.IsPartial && result.MissingMeshReferences == 1 &&
                result.Issues.Contains(ImportResultIssue.MissingMeshes), "Installed receipts must retain the warning.");
        });
        test("Static renderer with a missing mesh is skipped instead of failing reconstruction", () =>
        {
            check(MeshReferenceLookup.ClassifyStaticRenderer(false, true) == StaticRendererResolution.MissingMesh,
                "A resolved owner with a missing static mesh must skip.");
            check(MeshReferenceLookup.ClassifyStaticRenderer(false, false) == StaticRendererResolution.MissingMesh,
                "A missing static mesh template must skip even when the template slot is absent.");
            check(MeshReferenceLookup.ClassifyStaticRenderer(true, false) == StaticRendererResolution.MissingOwner,
                "A resolved static mesh with a missing owner remains a reconstruction failure.");
            check(MeshReferenceLookup.ClassifyStaticRenderer(true, true) == StaticRendererResolution.Ready,
                "A resolved static mesh and owner must continue import.");
            var skipped = ImportResult.Evaluate(true, false, NativeAvatarReadiness.Ready, 0, 0, 0,
                missingMeshReferences: 1);
            check(skipped.StructureReady && skipped.CanPerform(ImportOutputAction.CreateAvatar) &&
                skipped.CanPerform(ImportOutputAction.KeepObject) && skipped.FailedObjectCount == 0,
                "Skipping a static renderer with a missing mesh must keep structure ready.");
        });
        test("Static mesh import warns and returns on a missing mesh instead of throwing", () =>
        {
            string root = FindRepositoryRoot();
            string staticImport = File.ReadAllText(Path.Combine(root, "UnityPackageImporter",
                "FrooxEngineRepresentation", "GameObjectTypes", "StaticMeshRendererImport.cs"));
            string renderer = File.ReadAllText(Path.Combine(root, "UnityPackageImporter",
                "FrooxEngineRepresentation", "GameObjectTypes", "SkinnedMeshRenderer.cs"));
            int missingMesh = staticImport.IndexOf("StaticRendererResolution.MissingMesh", StringComparison.Ordinal);
            check(missingMesh >= 0, "Static import must classify a missing mesh through MeshReferenceLookup.");
            int skipReturn = staticImport.IndexOf("return;", missingMesh, StringComparison.Ordinal);
            int ownerFailure = staticImport.IndexOf("StaticRendererResolution.MissingOwner", missingMesh, StringComparison.Ordinal);
            check(skipReturn >= 0 && ownerFailure > skipReturn,
                "A missing static mesh must warn and return before any owner-identity failure.");
            string skipBlock = staticImport[missingMesh..skipReturn];
            check(skipBlock.Contains("HasMissingMeshReference = true", StringComparison.Ordinal) &&
                skipBlock.Contains("UnityPackageImporter.Warn", StringComparison.Ordinal) &&
                skipBlock.Contains("Renderer skipped; owning object retained.", StringComparison.Ordinal) &&
                !skipBlock.Contains("throw ", StringComparison.Ordinal),
                "A missing static mesh must record the warning and skip without throwing.");
            int staticCall = renderer.IndexOf("await InstantiateStaticAsync(importer);", StringComparison.Ordinal);
            check(staticCall >= 0, "SkinnedMeshRenderer must instantiate static meshes through InstantiateStaticAsync.");
            int staticReturn = renderer.IndexOf("if (HasMissingMeshReference)", staticCall, StringComparison.Ordinal);
            int reconstruct = renderer.IndexOf("could not be reconstructed", staticCall, StringComparison.Ordinal);
            check(staticReturn >= 0 && reconstruct > staticReturn &&
                renderer[staticReturn..reconstruct].Contains("return;", StringComparison.Ordinal),
                "A skipped static renderer must return before the unresolved-mesh reconstruction failure.");
        });
    }
}
