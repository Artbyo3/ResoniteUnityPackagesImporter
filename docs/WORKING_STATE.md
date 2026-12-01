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
VRCFury reference diagnostics (#53); unknown test-runner arguments exit 2 (#51).

## Next actionable dependency

- Owner's consolidated live test of installed `89B37964` (after full restart).
  The last native gate on `5DE646C0` showed 24 errors from two transform-only idle
  clips entering the static appearance compiler; see
  [action diagnostics](IMPORT_ACTION_DIAGNOSTICS.md). The next native report must
  carry a replay locator or an explicit capture failure.
- Owner install and live test of the .NET 11 build (`chore/dotnet11`, merged
  here). Resonite 2026.11.30.1384 references System.Runtime 11.0, so all
  projects target net11.0 (SDK 11.0.100). Engine API behavior on 2026.11.30 is
  unverified; `EngineCompatibilityCheck.LastVerifiedResoniteVersion` and
  docs/ENGINE_COMPATIBILITY.md stay unchanged until a live import confirms it.
- Prefab overrides of `m_Bones` on model-backed skinned renderers are rejected
  (4,624 in the 2026-11-21 log) and model renderers never rebind bones from
  overrides. Needs engine-side rebinding and a reproducing package; see ledger.
- Runtime wing/tail playback is unimplemented and stays a visible limitation.

## Latest automated validation (2026-12-01, .NET 11 retarget merged)

- Build: 0 errors, 79 warnings (same count as the net10.0 baseline). Release DLL
  SHA-256 `E22C2467F6CC9150E93770E59AB9511AF866523A29A1116EEECD888B73A8A6F2` (not installed).
- Test: 1485/1485. UI bundle audit: 3/3 PASS. Python: 28/28.
- Docs-site: 94/95; the failure is pre-existing since the 89B37964 install record:
  `test_local_stage` requires this file to keep the older install hash that the
  docs-site local snapshot still shows.
- `chore/dotnet11` alone on master: Build 0 errors, 76 warnings; Test 813/813;
  UI bundle audit 3/3; Python and docs-site OK.
- Wrong runner argument (`--ui-bundel x y`): exit 2 with usage.
- Not run (engine-bound): ModelUnits, Textures, `--serialized-skin`,
  `--engine-api`/`--dump-type`, RunStationDemo.py, Install-Mod.ps1, in-game checks.

## Installed versus live-verified

- Installed 2026-11-21 from 70a4f38 (Release, `--no-incremental`, 0 errors) into
  `rml_mods`; one UnityPackageImporter DLL in the game tree: SHA-256
  `89B379649FF64526DE334E8C883E2720F197CAD9A8BFE842EF900DB656EB86E4`.
  Replaces `93E760CB82DD94B30B8C11847C1E7F3559F5B44F7CD5CD0351E6A792D59263E8`
  (backed up beside it with a `.93E760CB.bak` suffix). Load confirmation comes from
  the next Resonite log.
- No live acceptance yet. The consolidated checklist in the ledger is the
  acceptance boundary: appearance/deformation, authored targets, wardrobe,
  breathing timing, nonuniform scale/driver ownership, owner/observer/reset/re-equip.
