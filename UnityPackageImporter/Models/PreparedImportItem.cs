using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Elements.Core;
using FrooxEngine;
using FrooxEngine.CommonAvatar;
using UnityPackageImporter.FrooxEngineRepresentation;
using UnityGameObject = UnityPackageImporter.FrooxEngineRepresentation.GameObjectTypes.GameObject;
using UnityPrefabInstance = UnityPackageImporter.FrooxEngineRepresentation.GameObjectTypes.PrefabInstance;
using UnitySkin = UnityPackageImporter.FrooxEngineRepresentation.GameObjectTypes.SkinnedMeshRenderer;

namespace UnityPackageImporter.Models;



internal sealed class PreparedImportItem
{
    private readonly IUnityStructureImporter source;
    private readonly List<ImportedHumanoidRig> preparedHumanoids = new();
    private bool expressionsBuilt;
    internal Slot CurrentStructureRootSlot { get; }
    internal AvatarPackageManifest Manifest { get; }
    internal AvatarPackageManifest UnscopedManifest => UnityStructureComposition.ManifestFor(source) ?? Manifest;
    internal AvatarBuildPlan ConversionPlan { get; }
    internal IReadOnlyList<string> IncompleteComponents { get; }
    internal string DisplayName { get; }
    internal IReadOnlyList<ulong> FailedObjectIds { get; }
    internal bool IsScopedSceneItem { get; }
    internal bool OptionalControlsFailed { get; private set; }
    internal string SourcePath => source.ID.Value;
    internal NestedPrefabDeferrals NestedPrefabs => (source as UnitySceneImportTask)?.NestedPrefabs;
    internal ImportResult ReadResult() => ImportResultAdapter.Read(this, Project);
    internal IReadOnlyList<string> MaterialWarnings => ReadResult().MaterialWarnings;
    internal KeyValuePair<string, string> ID => source.ID;
    internal Dictionary<ulong, IUnityObject> existingIUnityObjects => source.existingIUnityObjects;
    private UnityProjectImporter Project => source.unityProjectImporter;

    internal PreparedImportItem(IUnityStructureImporter source, Slot root, AvatarPackageManifest manifest,
        AvatarBuildPlan plan, IReadOnlyList<string> incomplete, string displayName,
        IReadOnlyList<ulong> failedObjectIds, bool scopedSceneItem = false)
    {
        this.source = source;
        CurrentStructureRootSlot = root;
        Manifest = manifest;
        ConversionPlan = plan;
        IncompleteComponents = incomplete;
        DisplayName = displayName;
        FailedObjectIds = failedObjectIds;
        IsScopedSceneItem = scopedSceneItem;
    }

    internal static bool Contains(Slot root, Slot child) =>
        child != null && !child.IsDestroyed && (child == root || child.IsChildOf(root));

    internal Slot ResolveGameObject(long id)
    {
        if (existingIUnityObjects.TryGetValue(unchecked((ulong)id), out var obj))
            return obj is UnityGameObject go ? go.frooxEngineSlot : null;
        var snapshot = AuthoredAppearanceSnapshot.For(source);
        return snapshot != null && snapshot.TryGetSlot(id, out var slot) && !slot.IsDestroyed && Contains(CurrentStructureRootSlot, slot)
            ? slot : null;
    }

    internal Slot ResolveSceneGameObject(long id)
    {
        if (existingIUnityObjects.TryGetValue(unchecked((ulong)id), out var obj))
            return obj is UnityGameObject go ? go.frooxEngineSlot : null;
        var snapshot = AuthoredAppearanceSnapshot.For(source);
        return snapshot != null && snapshot.TryGetSlot(id, out var slot) && !slot.IsDestroyed
            ? slot : null;
    }

    internal async Task PrepareHumanoidsAsync(bool includeAuthoredSkeleton = true)
    {
        if (!Manifest.ShouldSetUpHumanoid) return;
        await default(ToWorld);
        Project.Session?.Check();
        foreach (var prefab in existingIUnityObjects.Values.OfType<UnityPrefabInstance>())
        {
            Slot root = prefab.ImportRoot?.frooxEngineSlot;
            if (prefab.importask != null && Contains(CurrentStructureRootSlot, root))
                await PrepareHumanoidAsync(prefab.importask, root);
            await default(ToWorld);
        }

        if (!includeAuthoredSkeleton || CurrentStructureRootSlot.GetComponentsInChildren<BipedRig>().Any(rig => rig.IsBiped)) return;



        var sources = existingIUnityObjects.Values.OfType<UnitySkin>()
            .Where(skin => skin.createdMeshRenderer != null &&
                Contains(CurrentStructureRootSlot, skin.createdMeshRenderer.Slot))
            .Select(skin => skin.m_Mesh?.guid).Where(guid => !string.IsNullOrEmpty(guid)).Distinct().ToArray();
        foreach (var guid in sources)
        {
            Project.Session?.Check();
            if (!Project.SharedImportedFBXScenes.TryGetValue(guid, out var model) || model.DecodeSkipped) continue;
            await PrepareHumanoidAsync(model, CurrentStructureRootSlot);
            await default(ToWorld);
            if (CurrentStructureRootSlot.GetComponentsInChildren<BipedRig>().Any(rig => rig.IsBiped)) break;
        }

        if (CurrentStructureRootSlot.GetComponentsInChildren<BipedRig>().Any(rig => rig.IsBiped)) return;
        var avatarRootIds = Manifest.Avatars.Select(a => a.GameObjectFileId).ToHashSet();
        var animators = Manifest.Animators
            .Where(a => a.Avatar != null && (a.Avatar.HasGuid || a.Avatar.FileId != 0))
            .OrderByDescending(a => avatarRootIds.Contains(a.GameObjectFileId))
            .ToArray();
        string composedYaml = source switch
        {
            UnityPrefabImportTask prefab => prefab.ComposedYaml,
            UnitySceneImportTask scene => scene.ComposedYaml,
            _ => null
        };
        foreach (var animator in animators)
        {
            Project.Session?.Check();
            Slot targetRoot = ResolveGameObject(animator.GameObjectFileId);
            if (!Contains(CurrentStructureRootSlot, targetRoot)) continue;
            ImportedHumanoidRig prepared = null;
            if (animator.Avatar.HasGuid)
            {
                if (!Project.AssetIDDict.TryGetValue(animator.Avatar.Guid, out string assetPath)) continue;
                prepared = await HumanoidRigSetup.SetupFromAvatarAssetAsync(assetPath, targetRoot);
            }
            else if (!string.IsNullOrWhiteSpace(composedYaml))
            {
                await default(ToBackground);
                var parsed = UnityAvatarAssetParser.ParseInlineAvatar(composedYaml, animator.Avatar.FileId);
                await default(ToWorld);
                if (parsed.HumanBones.Count > 0)
                    prepared = await HumanoidRigSetup.SetupFromParsedAvatarAsync(parsed, Path.GetFileName(ID.Value), targetRoot);
            }
            await default(ToWorld);
            if (prepared != null) preparedHumanoids.Add(prepared);
            if (CurrentStructureRootSlot.GetComponentsInChildren<BipedRig>().Any(rig => rig.IsBiped)) break;
        }
    }

    private async Task PrepareHumanoidAsync(FileImportTaskScene model, Slot root)
    {
        var prepared = await HumanoidRigSetup.SetupAsync(model, root);
        await default(ToWorld);
        if (prepared != null) preparedHumanoids.Add(prepared);
    }

    internal void CompleteHumanoidHierarchy(Slot avatarRoot)
    {
        foreach (var prepared in preparedHumanoids) prepared.CompleteAvatar(avatarRoot);
    }

    private async Task<Func<VrcMenuControl, Slot, bool>> BuildFxTogglesAsync(VrcAvatarDefinition avatar, Slot root,
        string composedYaml, IReadOnlyDictionary<long, InitialAppearanceRenderer> authoredRenderers,
        Dictionary<string, VrcParameter> parameters)
    {
        static bool Unbound(VrcMenuControl control, Slot slot) => false;
        string sourceId = avatar.GameObjectFileId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var controller = avatar.CustomFxController;
        if (controller == null || !controller.HasGuid || string.IsNullOrWhiteSpace(composedYaml) || parameters == null || parameters.Count == 0)
            return Unbound;
        if (!Project.AssetIDDict.TryGetValue(controller.Guid, out string controllerPath) ||
            !string.Equals(Path.GetExtension(controllerPath), ".controller", StringComparison.OrdinalIgnoreCase) || !File.Exists(controllerPath))
        {
            ConversionPlan.AddDiagnostic(AvatarOperationSeverity.Warning, "The descriptor FX controller is not in this package; expression toggles stay disabled.",
                sourceId, "FX_CONTROLLER_MISSING");
            UnityPackageImporter.Warn("FX toggles were not built for '" + root.Name + "': the descriptor FX controller " + controller.Guid + " is not in this package.");
            return Unbound;
        }
        var token = Project.Session?.Token ?? default;
        var context = new InitialAppearanceContext
        {
            AvatarRootId = avatar.GameObjectFileId,
            AuthoredHierarchy = AuthoredAppearanceSnapshot.For(source)?.Hierarchy,
            Renderers = authoredRenderers,
            DeferredMissingAliases = UnityStructureComposition.DeferredMissingAliasesFor(source),
            AllowMixedFrameworks = true
        };
        await default(ToBackground);
        string controllerYaml = await File.ReadAllTextAsync(controllerPath, token);
        var scopeDiagnostics = new List<InitialAppearanceDiagnostic>();
        var scope = VrcFuryInitialAppearance.ReadAnimationScope(composedYaml, context,
            (code, message, id, severity) => scopeDiagnostics.Add(new(severity, "FX_SCOPE_" + code, message, id)), token);
        VrcFxPlan plan = scope == null ? new VrcFxPlan() : VrcFxLayerCompiler.Compile(controllerYaml, scope, parameters,
            (guid, fileId) => UnityStaticAnimationClip.Resolve(Project.AssetIDDict, guid, fileId, token), token);
        await default(ToWorld);
        token.ThrowIfCancellationRequested();
        foreach (var diagnostic in scopeDiagnostics.Concat(plan.Diagnostics))
            ConversionPlan.AddDiagnostic(diagnostic.Severity == InitialAppearanceSeverity.Info ? AvatarOperationSeverity.Info : AvatarOperationSeverity.Warning,
                diagnostic.Message, diagnostic.SourceId.ToString(System.Globalization.CultureInfo.InvariantCulture), diagnostic.Code);
        var blocking = scopeDiagnostics.Concat(plan.Diagnostics).Where(item => item.Severity == InitialAppearanceSeverity.Error).ToArray();
        if (!plan.CanBuild || blocking.Length > 0)
        {
            UnityPackageImporter.Warn("FX toggles were not built for '" + root.Name + "': " + (blocking.Length == 0
                ? "no FX layer compiled."
                : blocking.Length + " blocking diagnostics, first " + blocking[0].Code + ": " + blocking[0].Message));
            return Unbound;
        }
        var bind = await VrcFxRuntime.BuildAsync(plan, root, existingIUnityObjects, token, AuthoredAppearanceSnapshot.For(source));
        ConversionPlan.AddDiagnostic(AvatarOperationSeverity.Info,
            "Built native FX toggles for " + plan.CompiledLayers.Count + " layers: " + string.Join(", ", plan.CompiledLayers) + ".",
            sourceId, "FX_TOGGLES_BUILT");
        UnityPackageImporter.Msg("Built native FX toggles for " + plan.CompiledLayers.Count + " layers on '" + root.Name + "'.");
        return bind;
    }

    internal async Task BuildExpressionsAsync()
    {
        if (expressionsBuilt) return;
        await default(ToWorld);
        Project.Session?.Check();
        if (Manifest.Avatars.Any(avatar =>
            Contains(CurrentStructureRootSlot, ResolveGameObject(avatar.GameObjectFileId)) &&
            ResolveGameObject(avatar.GameObjectFileId).GetComponentInParents<AvatarRoot>() == null))
            return;
        expressionsBuilt = true;
        foreach (var avatar in Manifest.Avatars)
        {
            await default(ToWorld);
            Project.Session?.Check();
            Slot root = ResolveGameObject(avatar.GameObjectFileId);
            if (!Contains(CurrentStructureRootSlot, root))
            {
                UnityPackageImporter.Warn("Skipping an unresolved avatar expression root in " + ID.Value);
                continue;
            }
            string composedYaml = source switch
            {
                UnityPrefabImportTask prefab => prefab.ComposedYaml,
                UnitySceneImportTask scene => scene.ComposedYaml,
                _ => null
            };
            var authoredRenderers = source switch
            {
                UnityPrefabImportTask prefab => prefab.AuthoredAppearanceRenderers,
                UnitySceneImportTask scene => scene.AuthoredAppearanceRenderers,
                _ => new Dictionary<long, InitialAppearanceRenderer>()
            };
            VrcMenu menu = null;
            Dictionary<string, VrcParameter> parsedParameters = null;
            try
            {
                string avatarId = avatar.GameObjectFileId.ToString(System.Globalization.CultureInfo.InvariantCulture);
                (menu, parsedParameters) = ExpressionMenuParser.LoadMenuHierarchy(
                    avatar.ExpressionsMenu?.Guid, avatar.ExpressionParameters?.Guid, Project.AssetIDDict,
                    (code, message) => ConversionPlan.AddDiagnostic(AvatarOperationSeverity.Warning, message, avatarId, code));
                if (menu != null && menu.Controls.Count > 0)
                {
                    var bind = await BuildFxTogglesAsync(avatar, root, composedYaml, authoredRenderers, parsedParameters);
                    bool complete = await ContextMenuBuilder.BuildExpressionsMenuAsync(root, menu, bind, Project);
                    OptionalControlsFailed |= !complete;
                    if (!complete)
                        ConversionPlan.AddDiagnostic(AvatarOperationSeverity.Warning,
                            "Some expression controls have no compiled FX layer and remain disabled. No clothing-name guesses were applied.",
                            avatar.GameObjectFileId.ToString(System.Globalization.CultureInfo.InvariantCulture), "EXPRESSION_RUNTIME_UNSUPPORTED");
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await default(ToWorld);
                OptionalControlsFailed = true;
                ConversionPlan.AddDiagnostic(AvatarOperationSeverity.Warning,
                    "Optional expression menu reconstruction failed; no runtime parity is claimed. " + ex.Message,
                    avatar.GameObjectFileId.ToString(System.Globalization.CultureInfo.InvariantCulture), "EXPRESSION_RUNTIME_FAILED");
                UnityPackageImporter.Warn("Failed to reconstruct expressions menu: " + ex);
            }

            if (string.IsNullOrWhiteSpace(composedYaml)) continue;
            await default(ToWorld);
            var token = Project.Session?.Token ?? default;
            try
            {
                var context = new InitialAppearanceContext
                {
                    AvatarRootId = avatar.GameObjectFileId,
                    AuthoredHierarchy = AuthoredAppearanceSnapshot.For(source)?.Hierarchy,
                    Renderers = authoredRenderers,
                    DeferredMissingAliases = UnityStructureComposition.DeferredMissingAliasesFor(source),
                    AllowMixedFrameworks = true
                };
                await default(ToBackground);
                var composedWardrobe = AvatarWardrobeComposer.Compose(
                    composedYaml,
                    context,
                    (guid, fileId) => UnityStaticAnimationClip.Resolve(Project.AssetIDDict, guid, fileId, token),
                    menu,
                    parsedParameters,
                    token);
                await default(ToWorld);
                token.ThrowIfCancellationRequested();
                foreach (var diagnostic in composedWardrobe.Diagnostics)
                    ConversionPlan.AddDiagnostic(diagnostic.Severity == InitialAppearanceSeverity.Info
                        ? AvatarOperationSeverity.Info : AvatarOperationSeverity.Warning, diagnostic.Message,
                        diagnostic.SourceId.ToString(System.Globalization.CultureInfo.InvariantCulture), diagnostic.Code);
                if (!composedWardrobe.CanBuild)
                {
                    OptionalControlsFailed |= composedWardrobe.HasUnsupportedContext ||
                        composedWardrobe.Diagnostics.Any(diagnostic => diagnostic.Severity == InitialAppearanceSeverity.Error);
                }
                else if (root.GetComponentInParents<AvatarRoot>() == null)
                {
                    OptionalControlsFailed = true;
                    ConversionPlan.AddDiagnostic(AvatarOperationSeverity.Warning,
                        "Wardrobe controls require completed native avatar setup; no drivers were attached to this ordinary prefab.",
                        code: "WARDROBE_NATIVE_SETUP_REQUIRED");
                }
                else
                {
                    await AvatarWardrobeRuntime.BuildAsync(composedWardrobe, root, existingIUnityObjects, Project, token,
                        AuthoredAppearanceSnapshot.For(source));
                    ConversionPlan.AddDiagnostic(AvatarOperationSeverity.Info,
                        "Created " + composedWardrobe.Controls.Count + " exact native wardrobe toggles across unified framework composition. Native per-copy state is not VRChat saved-parameter restoration or re-wear reset parity.",
                        avatar.GameObjectFileId.ToString(System.Globalization.CultureInfo.InvariantCulture), "WARDROBE_COMPOSED_BUILT");
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await default(ToWorld);
                OptionalControlsFailed = true;
                ConversionPlan.AddDiagnostic(AvatarOperationSeverity.Warning,
                    "Optional wardrobe reconstruction failed; no runtime parity is claimed. " + ex.Message,
                    avatar.GameObjectFileId.ToString(System.Globalization.CultureInfo.InvariantCulture), "EXPRESSION_RUNTIME_FAILED");
                UnityPackageImporter.Warn("Failed to reconstruct wardrobe controls: " + ex);
            }

            await default(ToWorld);
            if (root.GetComponentInParents<AvatarRoot>() != null)
            {
                try
                {
                    await BlendshapeInitialAppearanceAdapter.BuildRuntimeLinksAsync(
                        composedYaml, avatar.GameObjectFileId, root, existingIUnityObjects, source, ConversionPlan, token);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    await default(ToWorld);
                    OptionalControlsFailed = true;
                    ConversionPlan.AddDiagnostic(AvatarOperationSeverity.Warning,
                        "Optional blendshape runtime synchronization failed; no runtime parity is claimed. " + ex.Message,
                        avatar.GameObjectFileId.ToString(System.Globalization.CultureInfo.InvariantCulture), "EXPRESSION_RUNTIME_FAILED");
                    UnityPackageImporter.Warn("Failed to build blendshape runtime links: " + ex);
                }

                try
                {
                    var authoredSnapshot = AuthoredAppearanceSnapshot.For(source);
                    await default(ToBackground);
                    var physBonePlan = AvatarPhysBonePlanner.Compile(composedYaml, avatar.GameObjectFileId, token, authoredSnapshot?.Hierarchy);
                    await default(ToWorld);
                    token.ThrowIfCancellationRequested();
                    foreach (var diagnostic in physBonePlan.Diagnostics)
                    {
                        ConversionPlan.AddDiagnostic(diagnostic.Severity == InitialAppearanceSeverity.Info
                            ? AvatarOperationSeverity.Info : AvatarOperationSeverity.Warning, diagnostic.Message,
                            diagnostic.SourceId.ToString(System.Globalization.CultureInfo.InvariantCulture), diagnostic.Code);
                    }
                    if (physBonePlan.CanBuild && physBonePlan.Colliders.Count > 0)
                    {
                        ConversionPlan.AddDiagnostic(AvatarOperationSeverity.Info,
                            $"Skipped {physBonePlan.Colliders.Count} VRCPhysBoneCollider(s): Resonite DynamicBoneSphereColliders lack native capsule/plane/insideBounds and rest-pose exclusion; add colliders manually if needed.",
                            avatar.GameObjectFileId.ToString(System.Globalization.CultureInfo.InvariantCulture), "PHYSBONE_COLLIDERS_SKIPPED");
                    }
                    if (physBonePlan.CanBuild && physBonePlan.Bones.Count > 0)
                    {
                        await AvatarPhysBoneRuntime.BuildAsync(physBonePlan, root, existingIUnityObjects, Project, token, authoredSnapshot);
                        ConversionPlan.AddDiagnostic(AvatarOperationSeverity.Info,
                            $"Created {physBonePlan.Bones.Count} native DynamicBone chains from VRCPhysBones (colliders skipped for manual setup).",
                            avatar.GameObjectFileId.ToString(System.Globalization.CultureInfo.InvariantCulture), "PHYSBONE_BUILT");
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    await default(ToWorld);
                    OptionalControlsFailed = true;
                    ConversionPlan.AddDiagnostic(AvatarOperationSeverity.Warning,
                        "Optional PhysBone simulation failed; no runtime parity is claimed. " + ex.Message,
                        avatar.GameObjectFileId.ToString(System.Globalization.CultureInfo.InvariantCulture), "PHYSBONE_FAILED");
                    UnityPackageImporter.Warn("Failed to build PhysBone simulation: " + ex);
                }

                try
                {
                    var authoredSnapshot = AuthoredAppearanceSnapshot.For(source);
                    await default(ToBackground);
                    var constraintPlan = AvatarConstraintPlanner.Compile(composedYaml, avatar.GameObjectFileId, token, authoredSnapshot?.Hierarchy);
                    await default(ToWorld);
                    token.ThrowIfCancellationRequested();
                    foreach (var diagnostic in constraintPlan.Diagnostics)
                    {
                        ConversionPlan.AddDiagnostic(diagnostic.Severity == InitialAppearanceSeverity.Info
                            ? AvatarOperationSeverity.Info : AvatarOperationSeverity.Warning, diagnostic.Message,
                            diagnostic.SourceId.ToString(System.Globalization.CultureInfo.InvariantCulture), diagnostic.Code);
                    }
                    if (constraintPlan.CanBuild && constraintPlan.Constraints.Count > 0)
                    {
                        await AvatarConstraintRuntime.BuildAsync(constraintPlan, root, existingIUnityObjects, token, authoredSnapshot);
                        ConversionPlan.AddDiagnostic(AvatarOperationSeverity.Info,
                            $"Created {constraintPlan.Constraints.Count} native constraints via CopyGlobalTransform.",
                            avatar.GameObjectFileId.ToString(System.Globalization.CultureInfo.InvariantCulture), "CONSTRAINTS_BUILT");
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    await default(ToWorld);
                    OptionalControlsFailed = true;
                    ConversionPlan.AddDiagnostic(AvatarOperationSeverity.Warning,
                        "Optional constraint setup failed; no runtime parity is claimed. " + ex.Message,
                        avatar.GameObjectFileId.ToString(System.Globalization.CultureInfo.InvariantCulture), "CONSTRAINT_FAILED");
                    UnityPackageImporter.Warn("Failed to build constraints: " + ex);
                }

                try
                {
                    var authoredSnapshot = AuthoredAppearanceSnapshot.For(source);
                    await default(ToBackground);
                    var behaviorPlan = AvatarBehaviorPlanner.Compile(composedYaml, avatar.GameObjectFileId, token: token);
                    await default(ToWorld);
                    token.ThrowIfCancellationRequested();
                    foreach (var diagnostic in behaviorPlan.Diagnostics)
                    {
                        ConversionPlan.AddDiagnostic(diagnostic.Severity == InitialAppearanceSeverity.Info
                            ? AvatarOperationSeverity.Info : AvatarOperationSeverity.Warning, diagnostic.Message,
                            diagnostic.SourceId.ToString(System.Globalization.CultureInfo.InvariantCulture), diagnostic.Code);
                    }
                    if (behaviorPlan.CanBuild && (behaviorPlan.BreathingBindings.Count > 0 || behaviorPlan.BlinkingBindings.Count > 0 ||
                        behaviorPlan.TalkingBindings.Count > 0 || behaviorPlan.VisemeBindings.Count > 0 ||
                        behaviorPlan.MeshSettingsBindings.Count > 0 || behaviorPlan.VisibleInFirstPersonObjectIds.Count > 0 ||
                        behaviorPlan.FloorAdjustmentY.HasValue || behaviorPlan.BoneConstraintBindings.Count > 0 ||
                        behaviorPlan.WorldConstraintBindings.Count > 0 || behaviorPlan.MoveToBindings.Count > 0 ||
                        behaviorPlan.WorldFixedBindings.Count > 0 || behaviorPlan.WorldScaleBindings.Count > 0))
                    {
                        await AvatarBehaviorRuntime.BuildAsync(behaviorPlan, root, existingIUnityObjects, token, authoredSnapshot);
                        ConversionPlan.AddDiagnostic(AvatarOperationSeverity.Info,
                            $"Applied avatar behaviors (breathing: {behaviorPlan.BreathingBindings.Count}, blinking: {behaviorPlan.BlinkingBindings.Count}, talking: {behaviorPlan.TalkingBindings.Count}, visemes: {behaviorPlan.VisemeBindings.Count}, meshSettings: {behaviorPlan.MeshSettingsBindings.Count}, firstPerson: {behaviorPlan.VisibleInFirstPersonObjectIds.Count}).",
                            avatar.GameObjectFileId.ToString(System.Globalization.CultureInfo.InvariantCulture), "BEHAVIOR_BUILT");
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    await default(ToWorld);
                    OptionalControlsFailed = true;
                    ConversionPlan.AddDiagnostic(AvatarOperationSeverity.Warning,
                        "Optional avatar behavior setup failed; no runtime parity is claimed. " + ex.Message,
                        avatar.GameObjectFileId.ToString(System.Globalization.CultureInfo.InvariantCulture), "BEHAVIOR_FAILED");
                    UnityPackageImporter.Warn("Failed to build avatar behaviors: " + ex);
                }
            }
        }
    }

    internal static async Task<IReadOnlyList<PreparedImportItem>> FromSceneAsync(UnitySceneImportTask scene)
    {
        await default(ToWorld);
        var project = scene.unityProjectImporter;
        var manifest = scene.Manifest;
        Slot Resolve(long id) => scene.existingIUnityObjects.TryGetValue(unchecked((ulong)id), out var obj) &&
            obj is UnityGameObject go ? go.frooxEngineSlot : null;

        if (manifest.Avatars.Count == 0)
        {


            scene.ScenePreparation = new PreparedImportItem(scene, scene.CurrentStructureRootSlot,
                manifest, scene.ConversionPlan, scene.IncompleteComponents, Path.GetFileName(scene.ID.Value), scene.FailedObjectIds);
            await scene.ScenePreparation.PrepareHumanoidsAsync(includeAuthoredSkeleton: false);
            return Array.Empty<PreparedImportItem>();
        }

        var candidates = new List<Slot>();
        foreach (var avatar in manifest.Avatars)
        {


            Slot root = string.Equals(avatar.SourcePath, manifest.SourcePath, StringComparison.OrdinalIgnoreCase)
                ? Resolve(avatar.GameObjectFileId) : null;
            if (!Contains(scene.CurrentStructureRootSlot, root))
            {
                scene.IncompleteComponents.Add("Unresolved scene avatar descriptor (" + avatar.ComponentFileId + ")");
                continue;
            }
            candidates.Add(root);
        }

        var roots = AvatarImportSelection.IndependentRoots(candidates, Contains);


        AvatarImportSelection.ValidateSkinOwnership(roots,
            scene.CurrentStructureRootSlot.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Select(skin => (skin.Slot, (IEnumerable<Slot>)skin.Bones.ToArray())), Contains);

        var items = new List<PreparedImportItem>();
        var envelopes = new OwnedAttachmentTransaction<Slot>();
        try
        {
            foreach (var root in roots)
            {
                project.Session?.Check();
                bool Owns(long id) => Contains(root, Resolve(id));
                var scoped = AvatarImportSelection.Scope(manifest, Owns);
                string name = scoped.Avatars.First().GameObjectName;
                if (string.IsNullOrWhiteSpace(name)) name = root.Name;


                Slot wrapper = project.Session?.CreateStructure(name, root.GlobalPosition, root.GlobalRotation)
                    ?? project.world.AddSlot(name);
                envelopes.Track(wrapper);
                root.SetParent(wrapper, true);
                var item = new PreparedImportItem(scene, wrapper, scoped, scene.ConversionPlan,
                    scene.IncompleteComponents, name + " (" + Path.GetFileNameWithoutExtension(scene.ID.Value) + ")",
                    scene.FailedObjectIds, scopedSceneItem: true);
                await item.PrepareHumanoidsAsync();
                await default(ToWorld);
                items.Add(item);
                if (project.Station == null) await item.BuildExpressionsAsync();
                await default(ToWorld);
            }
            envelopes.Commit();
            return items;
        }
        catch
        {

            await default(ToWorld);


            var errors = envelopes.RollBack(slot =>
            {
                if (!slot.IsDestroyed) slot.DestroyPreservingAssets();
            });
            foreach (var error in errors)
                UnityPackageImporter.Warn("Failed to clean up scene preparation: " + error.GetType().Name);
            throw;
        }
    }
}
