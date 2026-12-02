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
- Live sessions on `8B130B63` (`master`) and `4BC449D2` (4 tested packages,
  `2026.11.30.1384`, 0 mod `[ERROR]` lines, 0 crashes): `4BC449D2` eliminated
  false addon `TARGET_NOT_FOUND` Error Report cards, `m_Bones` override
  failures (`930 -> 0`), harmless Unity override noise, and PhysBone zero-length
  gravity skips (`25 -> 0`). Owner feedback and the `4BC449D2` log surfaced two
  remaining runtime issues fixed in this branch: runtime PhysBone colliders
  interfering with chains on Resonite (`CollideWithOwnBody` / unsupported
  capsule, plane, `insideBounds` shapes), and embedded model material GUIDs
  passing binary `.fbx` files to `UnityMaterialData.Parse`.
- Implemented on `fix/live-test-addons-mbones-physbones`:
  - Standalone avatar-attachment addon deferral (`AvatarConversionOperations`,
    `ImportResult`, `UnityPrefabImportTask`): classified hostless
    ModularAvatar/VRCFury attachment prefabs with `RequiresHostAvatar` /
    `REQUIRES_HOST_AVATAR`.
  - `SkinnedMeshRenderer.m_Bones` prefab overrides & Unity metadata filtering
    (`UnityPropertyPath`, `MModificationsParser`, `SkinBoneMapping`,
    `SkinnedMeshRenderer`): converted `SourceObj` references into dictionary
    entries, filtered harmless Unity editor/renderer overrides, and
    merged/rebound overridden bones on inline prefab renderers.
  - Embedded `.fbx` & multi-document `.mat` handling (`UnityMaterialData`,
    `SkinnedMeshRenderer`, `FileImportTaskScene`, `UnityProjectImporter`):
    restricted YAML material parsing via `IsYamlMaterialPath`, preserved
    native model-imported materials for non-`.mat` GUIDs instead of overwriting
    with blank fallbacks, and supported trailing `EditorExtensionImpl`
    documents in `.mat` files.
  - PhysBone physics & paused runtime colliders (`AvatarPhysBoneModel`,
    `AvatarPhysBonePlanner`, `PhysBoneTuning`, `AvatarPhysBoneRuntime`,
    `AvatarConstraintRuntime`, `PreparedImportItem`): preserved `DynamicBoneChain`
    physics with virtual endpoints (`PhysBoneEndpoint`), Advanced stiffness
    mapping, driver/claim guards, and dropped-parameter diagnostics, while
    pausing runtime `DynamicBoneSphereCollider` attachment
    (`PHYSBONE_COLLIDERS_SKIPPED`) and setting `CollideWithOwnBody = false`
    pending reliable collider conversion.

## Next actionable dependency

- Ready to build/install (`scripts/Install-Mod.ps1` with Resonite closed) from
  `fix/live-test-addons-mbones-physbones` to supersede installed `4BC449D2`
  and live-verify embedded `.fbx` materials and collider-free PhysBone behavior
  in Resonite.
- .NET 11 runtime (`2026.11.30`, ResoniteModLoader 5.0.4 + Harmony 3.0.0):
  both non-async `UniversalImporter.Import` overloads are hooked; engine API
  behavior on 2026.11.30 is unverified (`LastVerifiedResoniteVersion` stays
  unchanged in [engine compatibility](ENGINE_COMPATIBILITY.md)).
- Remaining Phase 1–6 conversion roadmap (`#135`–`#140`) and `#63` Step 2
  report severity/wording cleanup stay tracked on GitHub.

## Latest automated validation (2026-12-02, `fix/live-test-addons-mbones-physbones`)

- Build (`--no-incremental`, Release): 0 errors, 79 warnings.
- Test: 1530/1530 passed.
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
