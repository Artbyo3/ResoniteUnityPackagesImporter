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

Branch `feature/avatar-conversion-scope`. Code changes after 992c506:
PhysBone and PhysBone collider detection by script GUID + fileID only (#49);
the main-action gate records an import error report only for failure blockers,
not for StationDisabled, OutfitRequiresInstallAction, AlreadyCreated, or
RequiresInstallation (#63 step 1); behavior, constraint and PB Blocker
components chosen by script identity only (#50, #97); malformed PhysBone and
constraint numbers rejected with a diagnostic (#52); MA wardrobe reports
VRCFury reference diagnostics (#53); unknown test-runner arguments exit 2 (#51);
VRChat FX toggle layers compile into native Expressions Menu toggles; stepped
constant clip keys are accepted; PhysBones map to DynamicBoneChain semantics
(see ledger, 2026-12-01).

## Next actionable dependency

- Owner live test of the FX toggle and PhysBone batch, installed 2026-12-01 at
  the owner's earlier install request as `9BF7F9D4` (previous `8D3F4617` kept
  with a `.8D3F4617.bak` suffix); fully restart Resonite first. Live 2026-12-01 on `8D3F4617` (Yumeka 1.0.4):
  the .NET 11 hook imported the package; materials passed a first look; all
  menu toggles were disabled; PhysBone motion was wrong. Check next: each Yumeka
  toggle (Costume int selector, HeartEye/KirakiraEye exclusivity), initial
  outfit from parameter defaults, and chain feel (damping ratio and gravity
  anchors are approximations to tune).
- .NET 11 (`chore/dotnet11`, merged here): all projects target net11.0 (SDK
  11.0.100). `ImportTask` is runtime-async and unpatchable by Harmony 3 rc.8, so
  the hook moved to both non-async `Import` overloads; see
  [engine compatibility](ENGINE_COMPATIBILITY.md). Engine API behavior on
  2026.11.30 is unverified; `LastVerifiedResoniteVersion` stays unchanged.
- Prefab overrides of `m_Bones` on model-backed skinned renderers are rejected
  (4,624 in the 2026-11-21 log) and model renderers never rebind bones from
  overrides. Needs engine-side rebinding and a reproducing package; see ledger.
- Runtime wing/tail playback is unimplemented and stays a visible limitation.

## Latest automated validation (2026-12-01, FX toggles and PhysBone mapping)

- Build: 0 errors, 79 warnings (baseline). Release DLL SHA-256
  `9BF7F9D41B90B9B86D2E54DCD113B0FA2704EA10822F96009A49B4CB9A3CD02F`; installed
  with `scripts/Install-Mod.ps1`, which verified the copied hash.
- Test: 1497/1497. UI bundle audit: 3/3 PASS. Python: 28/28. Component coverage
  audit runs.
- Docs-site: 94/95; the failure is pre-existing since the 89B37964 install record:
  `test_local_stage` requires this file to keep the older install hash that the
  docs-site local snapshot still shows.
- Exploratory (scratch probe, synthetic path resolution): Yumeka FX compiles 21
  layers, binds 22/23 menu controls; Yumeka PhysBones plan 56 chains.
- Not run (engine-bound): ModelUnits, Textures, `--serialized-skin`,
  `--engine-api`/`--dump-type`, RunStationDemo.py, Install-Mod.ps1, in-game checks.

## Installed versus live-verified

- Installed 2026-12-01 at the owner's request, with Resonite closed:
  ResoniteModLoader 5.0.4 (`Libraries/ResoniteModLoader.dll`, SHA-256 prefix
  962090CA) and Harmony 3.0.0 (`rml_libs/0Harmony.dll`, 03014901), replacing
  5.0.3 / Harmony 2.4.3 (kept with a `.5.0.3.bak` suffix). Then
  `scripts/Install-Mod.ps1` installed UnityPackageImporter `8D3F4617` from the
  merged feature branch; the previous `89B37964` is kept with a `.89B37964.bak`
  suffix. Load confirmation comes from the next Resonite log.
- The 2026-12-01 16:48 log (loader 5.0.3) shows Harmony 2.4.3 failing with
  "CoreCLR version 11.0.0 is not supported"; the old `89B37964` never ran on
  .NET 11.
- No live acceptance yet. The consolidated checklist in the ledger is the
  acceptance boundary: appearance/deformation, authored targets, wardrobe,
  breathing timing, nonuniform scale/driver ownership, owner/observer/reset/re-equip.
