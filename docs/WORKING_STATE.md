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

Branch `fix/live-test-addons-mbones-physbones` (branched from `master` at
`29ddeee`, PR `#134` merged):
- Summarized `8B130B63` live session (Resonite `2026.11.30.1384`, 5 tested
  packages): 0 mod `[ERROR]` lines, 0 crashes, no `MethodAccessException`, no
  `VRCFURY_INITIAL_SOURCE_GRAPH_INCOMPLETE`, no `OwnershipUnresolved`, humanoid
  rigs mapped (49–51 bones + VRIK), FX toggle layers built, missing external FBX
  textures stripped cleanly, and normal avatars no longer popped up false Error
  Report cards. Remaining issues seen in the log and in-world physics checks:
  standalone host-avatar addon prefabs failed with `TARGET_NOT_FOUND` and
  opened the report card, `SkinnedMeshRenderer.m_Bones` overrides failed with
  `No compatible object reference was supplied for Dictionary<string, ulong>`, Unity
  editor-only overrides spammed warnings, and PhysBone-to-DynamicBone fidelity
  varied across avatars.
- Implemented three universal fixes on `fix/live-test-addons-mbones-physbones`:
  - Standalone avatar-attachment addon deferral (`AvatarConversionOperations`,
    `ImportResult`, `UnityPrefabImportTask`): classified hostless
    ModularAvatar/VRCFury attachment prefabs (no descriptor, no `Animator`, no
    humanoid model) with `AvatarOperationExecutionState.RequiresHostAvatar` and
    `REQUIRES_HOST_AVATAR`, keeping keep-in-world `StructureReady` and ending
    false `TARGET_NOT_FOUND` error cards.
  - `SkinnedMeshRenderer.m_Bones` prefab overrides & Unity metadata filtering
    (`UnityPropertyPath`, `MModificationsParser`, `SkinBoneMapping`,
    `SkinnedMeshRenderer`): mapped `SourceObj` references into dictionary
    entries, filtered harmless Unity editor/renderer overrides (such as
    `m_ConstrainProportionsScale`, `m_ProbeAnchor`, `m_ReceiveShadows`,
    `m_CastShadows`, `m_DirtyAABB`), and merged/rebound overridden bones on
    inline prefab renderers.
  - PhysBone fidelity, safety, & driver guards (`AvatarPhysBoneModel`,
    `AvatarPhysBonePlanner`, `PhysBoneTuning`, `AvatarPhysBoneRuntime`,
    `AvatarConstraintRuntime`): skipped `InsideBounds` and plane colliders to
    prevent inverted repulsion, approximated capsules with symmetric sphere
    segments along normalized local collider rotation, synthesized
    `PhysBoneEndpoint` children for terminal bones with non-zero
    `endpointPosition`, applied authored `Stiffness` on `IntegrationType == 1`
    chains, emitted diagnostics for unsupported colliders and dropped
    parameters (`PHYSBONE_PARAMETERS_APPROXIMATED`, etc.), and guarded shared
    bone/constraint transform drives (`IsDriven`/`IsLinked`) and claimed bone
    slots across chains.

## Next actionable dependency

- Ready to build/install (`scripts/Install-Mod.ps1` with Resonite closed) from
  `fix/live-test-addons-mbones-physbones` to supersede `master` checkpoint
  `8B130B63` and live-verify addon deferral, `m_Bones` rebinding, and updated
  PhysBone/collider behavior in Resonite.
- .NET 11 runtime (`2026.11.30`, ResoniteModLoader 5.0.4 + Harmony 3.0.0):
  both non-async `UniversalImporter.Import` overloads are hooked; engine API
  behavior on 2026.11.30 is unverified (`LastVerifiedResoniteVersion` stays
  unchanged in [engine compatibility](ENGINE_COMPATIBILITY.md)).
- Remaining Phase 1–6 conversion roadmap (`#135`–`#140`) and `#63` Step 2
  report severity/wording cleanup stay tracked on GitHub.

## Latest automated validation (2026-12-02, `fix/live-test-addons-mbones-physbones`)

- Build (`--no-incremental`, Release): 0 errors, 79 warnings.
- Test: 1529/1529 passed.
- UI bundle audit: 3/3 PASS (station, pre-import, error-report, version 1.0.10).
- Python tests: 28/28 passed.
- Docs-site tests: 95/95 passed.
- Offline package audit (`--audit-packages` across 21 local extracted cache
  directories, read-only, prior `fix/real-avatar-runtime-bugs` baseline):
  21/21 packages clean on both composition and plans (TOTAL: 154 prefabs,
  17 scenes, 59 avatars, 151/151 serialized meshes, `composeErr=0`, `planErr=0`,
  `physBones` 1694, `colliders` 1064, `constraints` 32, `behaviors` 6,
  `fxLayers` 5).
- Not run (engine-bound): `Tests/ModelUnits`, `Tests/Textures`,
  `--serialized-skin`, `--engine-api`/`--dump-type`, `scripts/RunStationDemo.py`,
  and all in-game checks.

## Installed versus live-verified

- Installed 2026-12-02 (via `scripts/Install-Mod.ps1` on owner request, with
  Resonite closed): `master` (`29ddeee`) DLL `8B130B63` (SHA-256
  `8B130B635DF473A91F40984B655010BB9AE1529F234AE28CEA5387C955EA331E`);
  partial live test observed 0 mod errors, working Create Avatar, FX toggles,
  humanoid rigs, and no false Error Report cards on normal avatars; fixes on
  `fix/live-test-addons-mbones-physbones` are not yet installed or live-tested.
- No whole-avatar live acceptance yet. The consolidated acceptance checklist
  lives in [AVATAR_CONVERSION_PROGRESS.md](AVATAR_CONVERSION_PROGRESS.md).
