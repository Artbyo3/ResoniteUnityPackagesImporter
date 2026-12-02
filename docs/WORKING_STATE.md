# Current working state

Last updated: 2026-12-01. Short entry point; history lives in the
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

## Next actionable dependency

- Build and install the updated `fix/real-avatar-runtime-bugs` branch via
  `scripts/Install-Mod.ps1` (superseding installed `F7DC5362` once owner
  requests install with Resonite closed), then run a live test in Resonite to
  verify **Create Avatar** enablement, standalone `.asset` humanoid rigs,
  missing-texture FBX material import, Yumeka FX toggles, Costume selector, and
  physbone/constraint behavior.
- Wait: remaining offline package audit items (outside the current 5-fix batch):
  1 remaining structural `planErr` and 4 remaining `composeErr` items (`3x`
  unresolvable `m_RemovedComponents` / `m_RemovedGameObjects`, `1x`
  `m_ConstrainProportionsScale`) in 1 of 17 cached packages.
- .NET 11 runtime (`2026.11.30`, ResoniteModLoader 5.0.4 + Harmony 3.0.0):
  both non-async `UniversalImporter.Import` overloads are hooked; engine API
  behavior on 2026.11.30 is unverified (`LastVerifiedResoniteVersion` stays
  unchanged in [engine compatibility](ENGINE_COMPATIBILITY.md)).
- Prefab overrides of `m_Bones` on model-backed skinned renderers remain
  unrebound; needs engine-side rebinding and a reproducing package.
- Runtime wing/tail playback is unimplemented and stays a visible limitation.

## Latest automated validation (2026-12-01, `fix/real-avatar-runtime-bugs`)

- Build (`--no-incremental`, Release): 0 errors, 79 warnings.
- Test: 1511/1511 passed.
- UI bundle audit: 3/3 PASS (station, pre-import, error-report, version 1.0.10).
- Python tests: 28/28 passed.
- Docs-site tests: 95/95 passed.
- Offline package audit (`--audit-packages` across 17 local extracted cache
  directories, read-only): 16/17 packages clean on both composition and plans
  (TOTAL: 49 avatars, 151/151 serialized meshes, `composeErr` 10 -> 4, `planErr`
  26 -> 1, `VRCFURY_AUTO_REQUIRES_SKIN_ANALYSIS` 18 -> 0,
  `VRCFURY_UNSUPPORTED_SCALE_OPTIONS` error count 0, `physBones` 1475,
  `colliders` 990, `constraints` 16, `behaviors` 6, `fxLayers` 5).
- Not run (engine-bound): `Tests/ModelUnits`, `Tests/Textures`,
  `--serialized-skin`, `--engine-api`/`--dump-type`, `scripts/RunStationDemo.py`,
  `scripts/Install-Mod.ps1`, and all in-game checks.

## Installed versus live-verified

- Installed 2026-12-01 (via `scripts/Install-Mod.ps1` on owner request, with
  Resonite closed): ResoniteModLoader 5.0.4, Harmony 3.0.0, and
  UnityPackageImporter `F7DC5362` (SHA-256
  `F7DC5362FC4FC1C193049B6D33B02CAE1B5955557293615EA64C938EE89C25F0`, from
  `fix/real-avatar-runtime-bugs`; ready for live test, not yet live-verified).
- No whole-avatar live acceptance yet. The consolidated acceptance checklist
  lives in [AVATAR_CONVERSION_PROGRESS.md](AVATAR_CONVERSION_PROGRESS.md).
