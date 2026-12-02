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

## Next actionable dependency

- Owner live test of installed checkpoint `F7DC5362` (from
  `fix/real-avatar-runtime-bugs`, installed 2026-12-01 with Resonite closed;
  ready for live test, not yet live-verified): check Yumeka FX toggles, Costume
  selector, HeartEye/KirakiraEye exclusivity, PhysBones/constraints on stripped
  FBX bones, rigid-skin meshes in Milky Milltina, and whether any `GoBone`/`S1N`
  model-object prefab overrides still miss due to FBX node-hierarchy differences
  beyond nested renderer paths and `internalIDToNameTable`.
- .NET 11 runtime (`2026.11.30`, ResoniteModLoader 5.0.4 + Harmony 3.0.0):
  both non-async `UniversalImporter.Import` overloads are hooked; engine API
  behavior on 2026.11.30 is unverified (`LastVerifiedResoniteVersion` stays
  unchanged in [engine compatibility](ENGINE_COMPATIBILITY.md)).
- Prefab overrides of `m_Bones` on model-backed skinned renderers remain
  unrebound; needs engine-side rebinding and a reproducing package.
- Runtime wing/tail playback is unimplemented and stays a visible limitation.

## Latest automated validation (2026-12-01, `fix/real-avatar-runtime-bugs`)

- Build (`--no-incremental`, Release): 0 errors, 79 warnings.
- Test: 1502/1502 passed.
- UI bundle audit: 3/3 PASS (station, pre-import, error-report, version 1.0.10).
- Python tests: 28/28 passed.
- Docs-site tests: 95/95 passed.
- Offline package audit (`--audit-packages` across local extracted cache,
  read-only): 17 packages, 151/151 serialized meshes parsed, 16 constraints,
  1387 PhysBones, 692 colliders, 5 FX layers; `CONSTRAINT_MALFORMED_NUMBER`,
  `MA_WARDROBE_HIERARCHY` duplicate ownership, `FX_PARAMETER_TYPE`, and
  `MENU_LOAD_FAILED` dropped to 0.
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
