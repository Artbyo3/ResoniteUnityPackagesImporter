# Current working state

Last updated: 2026-12-02. Short entry point; history lives in the
[conversion ledger](AVATAR_CONVERSION_PROGRESS.md). Updated in the same commit as
the work it describes (rules in AGENTS.md).

## Objective

Preserve whole-avatar appearance and usable behavior when importing VRChat SDK,
Modular Avatar, VRCFury, and mixed-source packages into Resonite. Contract:
[avatar conversion scope](AVATAR_CONVERSION_SCOPE.md). Component evidence:
[coverage catalog](AVATAR_COMPONENT_COVERAGE.json).

## Workspace

Branch `fix/real-avatar-runtime-bugs` (branched from `master` at `9190383`):
- Fixed FBX model fileID resolution to parse Unity `internalIDToNameTable`
  (`ModelMetaParser`, `MetaDataFile`), hash nested `SkinnedMeshRenderer` and
  `MeshRenderer` paths (`FileImportTaskScene`), and resolve IDs via shared
  `UnityModelFileIdHelper`.
- Added stripped FBX / nested `PrefabInstance` and `AuthoredAppearanceSnapshot`
  transform resolution to `AvatarPhysBonePlanner`, `AvatarConstraintPlanner`,
  `AvatarPhysBoneRuntime`, `AvatarConstraintRuntime`, and `AvatarBehaviorRuntime`
  via `UnityTransformScope` and `RuntimeSlotResolver`.
- Preserved authored rest position/rotation offsets on `Position`, `Rotation`,
  `Parent`, and `BoneConstraint` constraints with offset proxy slots and
  field-ownership checks.
- Fixed `AvatarBehaviorRuntime`: divided `Breathing` blendshape weights by 100
  for Resonite 0–1 range, fixed `BoneConstraint` and `MoveTo` to map Unity
  `HumanBodyBones` via `ModularAvatarAttachmentInstaller.MapUnityHumanoidBone`
  instead of casting to FrooxEngine `BodyNode`, added cycle/parent checks on
  `MoveTo`, and replaced actively corrupting/unwired runtime stubs (`Talking`,
  `VisemeBindings`, `WorldConstraint`, `WorldFixedObject`, `Blinking`,
  `VisibleInFirstPerson`) with warning diagnostics.
- Fixed top 5 offline package-audit blockers (`--audit-packages` sweep across
  17 local cached extracted directories, read-only):
  - Constraint sequence/3-component Euler offsets (`SourceNumberReader`,
    `AvatarConstraintPlanner`).
  - Stripped FBX transform handling in Modular Avatar initial appearance and
    wardrobe hierarchy (`ModularAvatarInitialAppearance`,
    `ModularAvatarWardrobeCompiler`, `AvatarPackageIndex.RequiresAuthoredSnapshot`).
  - VRChat FX `Bool`-as-`Float` parameters via `Greater`/`Less` transitions
    (`VrcFxLayerCompiler`).
  - Diagnostic-tolerant `ExpressionMenuParser.ParseParameterYamlWithDiagnostics`
    for empty slots, duplicate names, and out-of-range defaults (wired in
    `PreparedImportItem` and `OfflinePackageAuditor`).
  - 1-bone rigid serialized skins (`UnitySerializedMesh`) and unused all-zero
    bind poses (`UnitySerializedSkinData`).
- Fixed 5 live-test blockers identified from the `F7DC5362` session log (validated
  offline, not yet installed):
  - VRCFury `ArmatureLink` `forceOneWorldScale`, `scalingFactorPowersOf10Only`,
    explicit `skinRewriteScalingFactor`, and legacy `Auto` skin-bone resolution
    (`VrcFuryArmatureSemantics`, `AvatarPackageIndex`, `AvatarConversionOperations`,
    `VrcFuryPlanAdapter`, `AvatarBuildPlanExecutor`).
  - Standalone Unity `Avatar` `.asset` / `Animator` humanoid bone mapping and
    `m_TOS` path resolution (`UnityAvatarAssetParser`, `AvatarPackageIndex`,
    `HumanoidRigSetup`, `PreparedImportItem`).
  - Stripped missing external FBX texture references before FrooxEngine material
    mapping (`ModelTexturePathResolver`, `FileImportTaskScene`).
  - Empty-sequence prefab array element growth and diagnostic-gated orphaned
    same-GUID prefab override skipping (`UnityPrefabComposer`,
    `UnityStructureComposition`, `OfflinePackageAuditor`).
  - Multi-avatar scene sibling ownership exclusion for implicit-target operations
    (`ImportResultScope`, `ImportResultAdapter`).
- Fixed 6 live-test blockers identified from the `98DB9CEA` session log
  (validated offline, ready to install for live test):
  - `AvatarVisemeRuntime`: replaced non-public `FieldDrive<float>.IsLinkGranted`
    calls with public `ILinkable.ActiveLink` checks to prevent
    `MethodAccessException` during **Create Avatar**.
  - `UnityPrefabComposer`, `UnityStructureComposition`, `OfflinePackageAuditor`,
    `AvatarPackageIndex`, and `AvatarImportSelection`: skipped editor-only
    `m_ConstrainProportionsScale` overrides, added diagnostic-gated skipping
    for orphaned same-GUID `m_RemovedComponents`/`m_RemovedGameObjects`, emitted
    flow-style `{fileID: ...}` references in composed YAML and parsed
    block-style YAML references in `AvatarPackageIndex`, indexed inline `m_Avatar`
    references (`SourcePath` included), and preserved `Animators` across
    `AvatarImportSelection.Scope`.
  - `AuthoredAppearanceSnapshot`: skipped stripped aliases whose owning
    `PrefabInstance` has `HasMissingSource`.
  - `UnityAvatarAssetParser`, `AuthoredHumanoidTargets`,
    `AvatarBuildPlanExecutor`, `HumanoidRigSetup`, `PreparedImportItem`, and
    `MetaDataFile`: added standalone `.asset` (`type: 2`) and inline `Avatar`
    (`!u!90`) bone resolution for both rig setup and conversion-plan bone
    mapping, and scoped `MetaDataFile.ScanFile` slots strictly under
    `ModelRootSlot` with skeleton-path disambiguation on template fallbacks.
- Fixed two universal runtime/rig blockers identified from the `959BC57C`
  session log (validated offline, ready to install for live test):
  - Multi-avatar scene sibling exclusion (`PreparedImportItem.UnscopedManifest`,
    `ResolveSceneGameObject`, `ImportResultAdapter`): resolved sibling avatar
    roots against the unscoped scene manifest and scene-wide snapshot lookup
    so scoped per-avatar results exclude sibling operations as `Other` instead
    of blocking with `OwnershipUnresolved`.
  - Universal FBX `.meta` skeleton path disambiguation
    (`AuthoredHumanoidTargets.BuildHumanoidSkeletonPaths`,
    `UnityAvatarAssetParser.FromModelMeta`): preserved root-relative skeleton
    paths when loading model `.meta` humanoids into `HumanoidRigSetup` and
    ignored duplicate unrelated non-humanoid accessory nodes while keeping strict
    uniqueness checks on humanoid bones and their ancestor chains.
- Propagated `DeferredMissingAliases` into `InitialAppearanceContext`
  (`ModularAvatarInitialAppearance`, `VrcFuryInitialAppearance`,
  `AvatarWardrobeComposer`, `InitialAppearanceReplay`,
  `UnityPrefabImportTask`, `UnitySceneImportTask`, `UnityStructureComposition`,
  `VrcFuryInitialAppearanceAdapter`, `PreparedImportItem`, and
  `OfflinePackageAuditor`) so already-deferred unreferenced missing-prefab
  Transform aliases do not trigger false
  `VRCFURY_INITIAL_SOURCE_GRAPH_INCOMPLETE` blockers (validated offline, ready
  to install for live test).

## Next actionable dependency

- Ready to install (`scripts/Install-Mod.ps1` with Resonite closed) to
  supersede installed checkpoint `1A33D544` on `fix/real-avatar-runtime-bugs`
  and verify deferred missing-prefab alias handoff in initial appearance and
  **Create Avatar** / runtime behavior in Resonite.
- .NET 11 runtime (`2026.11.30`, ResoniteModLoader 5.0.4 + Harmony 3.0.0):
  both non-async `UniversalImporter.Import` overloads are hooked; engine API
  behavior on 2026.11.30 is unverified (`LastVerifiedResoniteVersion` stays
  unchanged in [engine compatibility](ENGINE_COMPATIBILITY.md)).
- Prefab overrides of `m_Bones` on model-backed skinned renderers remain
  unrebound; needs engine-side rebinding and a reproducing package.
- Runtime wing/tail playback is unimplemented and stays a visible limitation.

## Latest automated validation (2026-12-02, `fix/real-avatar-runtime-bugs`)

- Build (`--no-incremental`, Release): 0 errors, 79 warnings.
- Test: 1523/1523 passed.
- UI bundle audit: 3/3 PASS (station, pre-import, error-report, version 1.0.10).
- Python tests: 28/28 passed.
- Docs-site tests: 95/95 passed.
- Offline package audit (`--audit-packages` across 21 local extracted cache
  directories, read-only): 21/21 packages clean on both composition and plans
  (TOTAL: 154 prefabs, 17 scenes, 59 avatars, 151/151 serialized meshes,
  `composeErr=0`, `planErr=0`, `physBones` 1694, `colliders` 1064,
  `constraints` 32, `behaviors` 6, `fxLayers` 5).
- Not run (engine-bound): `Tests/ModelUnits`, `Tests/Textures`,
  `--serialized-skin`, `--engine-api`/`--dump-type`, `scripts/RunStationDemo.py`,
  and all in-game checks.

## Installed versus live-verified

- Installed 2026-12-02 (via `scripts/Install-Mod.ps1` on owner request, with
  Resonite closed): ResoniteModLoader 5.0.4, Harmony 3.0.0, and
  UnityPackageImporter `1A33D544` (SHA-256
  `1A33D544C6214399A242254CC322D556F627C3C35D4FD57F0DDA52A39F50B086`, from
  `fix/real-avatar-runtime-bugs`; ready for live test, not yet live-verified).
- No whole-avatar live acceptance yet. The consolidated acceptance checklist
  lives in [AVATAR_CONVERSION_PROGRESS.md](AVATAR_CONVERSION_PROGRESS.md).
