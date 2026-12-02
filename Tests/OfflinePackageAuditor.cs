#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityPackageImporter.Importing;
using UnityPackageImporter.Models;
using YamlDotNet.Core;

internal static class OfflinePackageAuditor
{
    private static readonly Regex MeshHeaderRegex = new(@"^--- !u!43 &(?<id>-?\d+)\s*$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);
    private static readonly Regex AnyHeaderRegex = new(@"^--- !u!\d+ &-?\d+",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);
    private static readonly Regex NonEmptySkinFieldRegex = new(@"^\s*(?:m_BindPose|m_BonesAABB|m_Skin):\s*(?:\r?\n\s*-|\[[^\]]+\])",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);

    internal static int Run(string rootDirectory)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory) || !Directory.Exists(rootDirectory))
        {
            Console.Error.WriteLine("Package directory not found.");
            return 2;
        }

        string[] packageDirs = DiscoverPackageDirectories(rootDirectory);
        if (packageDirs.Length == 0)
        {
            Console.WriteLine("No extracted package directories found.");
            return 0;
        }

        var groupedIssues = new Dictionary<(string Stage, string Key), int>();
        int totalPrefabs = 0;
        int totalScenes = 0;
        int totalAvatars = 0;
        int totalMeshesOk = 0;
        int totalMeshesFailed = 0;
        int totalComposeErrors = 0;
        int totalPlanErrors = 0;
        int totalFxCompiledLayers = 0;
        int totalWardrobeControls = 0;
        int totalPhysBones = 0;
        int totalPhysBoneColliders = 0;
        int totalConstraints = 0;
        int totalBehaviors = 0;

        void RecordIssue(string stage, string code, string message)
        {
            string normalized = NormalizeDiagnostic(message);
            string key = string.IsNullOrEmpty(code) ? normalized : code + ": " + normalized;
            var entry = (stage, key);
            groupedIssues[entry] = groupedIssues.GetValueOrDefault(entry) + 1;
        }

        foreach (string packageDir in packageDirs)
        {
            string pkgLabel = ShortPackageLabel(packageDir);
            var files = Directory.EnumerateFiles(packageDir, "*", SearchOption.AllDirectories).ToArray();
            var index = UnityPackageAssetIndex.Build(files);

            int pkgMeshesOk = 0;
            int pkgMeshesFailed = 0;
            int pkgComposeErrors = 0;
            int pkgPlanErrors = 0;
            int pkgAvatars = 0;
            int pkgFxLayers = 0;
            int pkgWardrobe = 0;
            int pkgPhysBones = 0;
            int pkgConstraints = 0;

            foreach (string assetPath in files)
            {
                if (!assetPath.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)) continue;
                var info = new FileInfo(assetPath);
                if (info.Length == 0 || info.Length > 50L * 1024L * 1024L || !StartsWithYamlHeader(assetPath)) continue;

                string text = File.ReadAllText(assetPath);
                var matches = MeshHeaderRegex.Matches(text);
                if (matches.Count == 0) continue;

                for (int i = 0; i < matches.Count; i++)
                {
                    if (!long.TryParse(matches[i].Groups["id"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long fileId))
                        continue;
                    int start = matches[i].Index;
                    var nextHeader = AnyHeaderRegex.Match(text, matches[i].Index + matches[i].Length);
                    int end = nextHeader.Success ? nextHeader.Index : text.Length;
                    string slice = text.Substring(start, end - start);
                    bool hasSkin = NonEmptySkinFieldRegex.IsMatch(slice);
                    try
                    {
                        UnitySerializedMesh.Parse(text, fileId, includeSkin: hasSkin, out _);
                        pkgMeshesOk++;
                    }
                    catch (Exception ex) when (ex is InvalidDataException or YamlException or FormatException or OverflowException)
                    {
                        pkgMeshesFailed++;
                        RecordIssue("SerializedMesh", "MESH_PARSE", ex.Message);
                    }
                }
            }

            var structures = index.Prefabs.Select(kvp => (IsScene: false, Path: kvp.Value))
                .Concat(index.Scenes.Select(kvp => (IsScene: true, Path: kvp.Value)))
                .OrderBy(item => item.Path, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            foreach (var item in structures)
            {
                if (!File.Exists(item.Path) || !StartsWithYamlHeader(item.Path)) continue;
                if (item.IsScene) totalScenes++;
                else totalPrefabs++;

                string rawYaml = File.ReadAllText(item.Path);
                string composedYaml = rawYaml;
                var composeDiagnostics = new PrefabCompositionDiagnostics();
                try
                {
                    composedYaml = UnityPrefabComposer.Compose(rawYaml, index.Prefabs, diagnostics: composeDiagnostics);
                    if (composeDiagnostics.SkippedOrphanedOverrides.Count > 0)
                        RecordIssue("Compose", "COMPOSE_ORPHANED_OVERRIDE", "Skipped orphaned same-GUID prefab override target.");
                    if (composeDiagnostics.SkippedOrphanedRemovals.Count > 0)
                        RecordIssue("Compose", "COMPOSE_ORPHANED_REMOVAL", "Skipped orphaned same-GUID prefab removal target.");
                }
                catch (Exception ex) when (ex is InvalidDataException or YamlException or FormatException or OverflowException or IOException or ArgumentException)
                {
                    pkgComposeErrors++;
                    RecordIssue("Compose", "COMPOSE_FAILED", ex.Message);
                }

                string relativePath = Path.GetRelativePath(packageDir, item.Path).Replace('\\', '/');
                AvatarPackageManifest manifest;
                try
                {
                    manifest = AvatarPackageIndex.ParseText(composedYaml, relativePath);
                }
                catch (Exception ex) when (ex is InvalidDataException or YamlException or FormatException or OverflowException)
                {
                    pkgComposeErrors++;
                    RecordIssue("Index", "INDEX_FAILED", ex.Message);
                    continue;
                }

                var plan = AvatarPlanComposer.Create(manifest, Path.GetFileNameWithoutExtension(item.Path));
                foreach (var diag in plan.Diagnostics.Concat(plan.Operations.SelectMany(op => op.Diagnostics)))
                {
                    if (diag.Severity == AvatarOperationSeverity.Error)
                    {
                        pkgPlanErrors++;
                        RecordIssue("Plan", diag.Code, diag.Message);
                    }
                    else if (diag.Severity == AvatarOperationSeverity.Warning)
                    {
                        RecordIssue("Plan", diag.Code, diag.Message);
                    }
                }

                foreach (var avatar in manifest.Avatars)
                {
                    pkgAvatars++;
                    var context = new InitialAppearanceContext
                    {
                        AvatarRootId = avatar.GameObjectFileId,
                        DeferredMissingAliases = composeDiagnostics.DeferredMissingAliases,
                        AllowMixedFrameworks = true
                    };

                    VrcMenu? menu = null;
                    Dictionary<string, VrcParameter>? parameters = null;
                    try
                    {
                        (menu, parameters) = ExpressionMenuParser.LoadMenuHierarchy(
                            avatar.ExpressionsMenu?.Guid ?? "", avatar.ExpressionParameters?.Guid ?? "", index.Assets,
                            (code, message) => RecordIssue("Menu", code, message));
                    }
                    catch (Exception ex) when (ex is InvalidDataException or YamlException or FormatException or OverflowException or IOException)
                    {
                        RecordIssue("Menu", "MENU_LOAD_FAILED", ex.Message);
                    }

                    if (parameters != null &&
                        avatar.CustomFxController?.HasGuid == true &&
                        index.Assets.TryGetValue(avatar.CustomFxController.Guid, out string? ctrlPath) &&
                        File.Exists(ctrlPath) &&
                        StartsWithYamlHeader(ctrlPath))
                    {
                        try
                        {
                            string controllerYaml = File.ReadAllText(ctrlPath);
                            var scope = VrcFuryInitialAppearance.ReadAnimationScope(composedYaml, context,
                                (code, message, _, severity) =>
                                {
                                    if (severity != InitialAppearanceSeverity.Info)
                                        RecordIssue("FXScope", code, message);
                                },
                                System.Threading.CancellationToken.None);
                            if (scope != null)
                            {
                                var fxPlan = VrcFxLayerCompiler.Compile(controllerYaml, scope, parameters,
                                    (guid, fid) => UnityStaticAnimationClip.Resolve(index.Assets, guid, fid));
                                pkgFxLayers += fxPlan.CompiledLayers.Count;
                                foreach (var diag in fxPlan.Diagnostics)
                                {
                                    if (diag.Severity != InitialAppearanceSeverity.Info)
                                        RecordIssue("FX", diag.Code, diag.Message);
                                }
                            }
                        }
                        catch (Exception ex) when (ex is InvalidDataException or YamlException or FormatException or OverflowException or ArgumentException or IOException)
                        {
                            RecordIssue("FX", "FX_FAILED", ex.Message);
                        }
                    }

                    try
                    {
                        var wardrobePlan = AvatarWardrobeComposer.Compose(composedYaml, context,
                            (guid, fid) => UnityStaticAnimationClip.Resolve(index.Assets, guid, fid), menu, parameters);
                        pkgWardrobe += wardrobePlan.Controls.Count;
                        foreach (var diag in wardrobePlan.Diagnostics)
                        {
                            if (diag.Severity != InitialAppearanceSeverity.Info)
                                RecordIssue("Wardrobe", diag.Code, diag.Message);
                        }
                    }
                    catch (Exception ex) when (ex is InvalidDataException or YamlException or FormatException or OverflowException or ArgumentException or IOException)
                    {
                        RecordIssue("Wardrobe", "WARDROBE_FAILED", ex.Message);
                    }

                    try
                    {
                        var physBonePlan = AvatarPhysBonePlanner.Compile(composedYaml, avatar.GameObjectFileId);
                        pkgPhysBones += physBonePlan.Bones.Count;
                        totalPhysBoneColliders += physBonePlan.Colliders.Count;
                        foreach (var diag in physBonePlan.Diagnostics)
                        {
                            if (diag.Severity != InitialAppearanceSeverity.Info)
                                RecordIssue("PhysBone", diag.Code, diag.Message);
                        }
                    }
                    catch (Exception ex) when (ex is InvalidDataException or YamlException or FormatException or OverflowException or ArgumentException)
                    {
                        RecordIssue("PhysBone", "PHYSBONE_FAILED", ex.Message);
                    }

                    try
                    {
                        var constraintPlan = AvatarConstraintPlanner.Compile(composedYaml, avatar.GameObjectFileId);
                        pkgConstraints += constraintPlan.Constraints.Count;
                        foreach (var diag in constraintPlan.Diagnostics)
                        {
                            if (diag.Severity != InitialAppearanceSeverity.Info)
                                RecordIssue("Constraint", diag.Code, diag.Message);
                        }
                    }
                    catch (Exception ex) when (ex is InvalidDataException or YamlException or FormatException or OverflowException or ArgumentException)
                    {
                        RecordIssue("Constraint", "CONSTRAINT_FAILED", ex.Message);
                    }

                    try
                    {
                        var behaviorPlan = AvatarBehaviorPlanner.Compile(composedYaml, avatar.GameObjectFileId,
                            (guid, fid) => UnityStaticAnimationClip.Resolve(index.Assets, guid, fid));
                        totalBehaviors += behaviorPlan.BreathingBindings.Count + behaviorPlan.BlinkingBindings.Count +
                                          behaviorPlan.TalkingBindings.Count + behaviorPlan.VisemeBindings.Count +
                                          behaviorPlan.MeshSettingsBindings.Count + behaviorPlan.VisibleInFirstPersonObjectIds.Count +
                                          behaviorPlan.BoneConstraintBindings.Count + behaviorPlan.WorldConstraintBindings.Count +
                                          behaviorPlan.MoveToBindings.Count + behaviorPlan.WorldFixedBindings.Count +
                                          behaviorPlan.WorldScaleBindings.Count;
                        foreach (var diag in behaviorPlan.Diagnostics)
                        {
                            if (diag.Severity != InitialAppearanceSeverity.Info)
                                RecordIssue("Behavior", diag.Code, diag.Message);
                        }
                    }
                    catch (Exception ex) when (ex is InvalidDataException or YamlException or FormatException or OverflowException or ArgumentException or IOException)
                    {
                        RecordIssue("Behavior", "BEHAVIOR_FAILED", ex.Message);
                    }
                }
            }

            totalAvatars += pkgAvatars;
            totalMeshesOk += pkgMeshesOk;
            totalMeshesFailed += pkgMeshesFailed;
            totalComposeErrors += pkgComposeErrors;
            totalPlanErrors += pkgPlanErrors;
            totalFxCompiledLayers += pkgFxLayers;
            totalWardrobeControls += pkgWardrobe;
            totalPhysBones += pkgPhysBones;
            totalConstraints += pkgConstraints;

            Console.WriteLine(
                $"pkg={pkgLabel} prefabs={index.Prefabs.Count} scenes={index.Scenes.Count} avatars={pkgAvatars} " +
                $"meshes={pkgMeshesOk}/{pkgMeshesOk + pkgMeshesFailed} composeErr={pkgComposeErrors} planErr={pkgPlanErrors} " +
                $"fxLayers={pkgFxLayers} wardrobe={pkgWardrobe} physBones={pkgPhysBones} constraints={pkgConstraints}");
        }

        Console.WriteLine(
            $"TOTAL packages={packageDirs.Length} prefabs={totalPrefabs} scenes={totalScenes} avatars={totalAvatars} " +
            $"meshes={totalMeshesOk}/{totalMeshesOk + totalMeshesFailed} composeErr={totalComposeErrors} planErr={totalPlanErrors} " +
            $"fxLayers={totalFxCompiledLayers} wardrobe={totalWardrobeControls} physBones={totalPhysBones} colliders={totalPhysBoneColliders} " +
            $"constraints={totalConstraints} behaviors={totalBehaviors}");

        if (groupedIssues.Count > 0)
        {
            Console.WriteLine("TOP_DIAGNOSTICS:");
            foreach (var item in groupedIssues.OrderByDescending(kvp => kvp.Value).ThenBy(kvp => kvp.Key.Stage, StringComparer.Ordinal).Take(30))
                Console.WriteLine($"  {item.Value,4}x [{item.Key.Stage}] {item.Key.Key}");
        }

        return 0;
    }

    private static string[] DiscoverPackageDirectories(string rootDirectory)
    {
        if (Directory.Exists(Path.Combine(rootDirectory, "Assets")) ||
            Directory.EnumerateFiles(rootDirectory, "*.meta", SearchOption.TopDirectoryOnly).Any())
            return new[] { rootDirectory };

        return Directory.GetDirectories(rootDirectory)
            .OrderBy(dir => dir, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string ShortPackageLabel(string packageDir)
    {
        string name = Path.GetFileName(packageDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return name.Length <= 8 ? name : name[..8];
    }

    private static bool StartsWithYamlHeader(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        Span<byte> buffer = stackalloc byte[16];
        int read = stream.Read(buffer);
        if (read < 5) return false;
        string prefix = Encoding.UTF8.GetString(buffer[..read]).TrimStart('\uFEFF');
        return prefix.StartsWith("%YAML", StringComparison.Ordinal) || prefix.StartsWith("--- !u!", StringComparison.Ordinal);
    }

    private static string NormalizeDiagnostic(string message)
    {
        string text = Regex.Replace(message ?? "", @"[A-Za-z]:\\[^\s;']+", "<path>");
        text = Regex.Replace(text, @"'[^']+'", "'<item>'");
        text = Regex.Replace(text, @"-?\b\d{5,}\b", "<id>");
        return text.Length <= 160 ? text : text[..160];
    }
}
