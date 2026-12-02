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

Branch `chore/repo-lean-cleanup` (branched from `master` at `2a022a3`, `v0.0.7`):
removed dead unreachable production files (`AvatarStateReconstructor.cs`,
`InitialToggleBinding.cs`, and their dead-code-only tests), obsolete
`scripts/Install-PreparedMod.ps1`, and superseded Oct 2026 point-in-time docs
(`STABILIZATION.md`, `INITIAL_APPEARANCE_READINESS.md`,
`docs-site/RELEASE_CHECKLIST.md`); trimmed historical scratch-log diaries from
`IMPORT_DIAGNOSTICS.md` and `IMPORT_ACTION_DIAGNOSTICS.md`; refreshed stale
metadata in `AGENTS.md`, `docs-site/README.md`, and this file.

## Next actionable dependency

- Owner live test of installed checkpoint `9E044546` (installed 2026-12-01):
  Yumeka FX toggles now receive the authored snapshot they need, and VRCFury
  `BlendShapeLink` at `rid: 0` is accepted. Check next: Yumeka toggles, Costume
  selector, HeartEye/KirakiraEye exclusivity, and any FX skip log line.
- 77 model-object prefab overrides in S1N/GoBone remain unmatched and dropped
  (scale-0 hides, material swaps) because importer and Unity model node paths
  differ. See ledger 2026-12-01.
- .NET 11 runtime (`2026.11.30`, ResoniteModLoader 5.0.4 + Harmony 3.0.0):
  both non-async `UniversalImporter.Import` overloads are hooked; engine API
  behavior on 2026.11.30 is unverified (`LastVerifiedResoniteVersion` stays
  unchanged in [engine compatibility](ENGINE_COMPATIBILITY.md)).
- Prefab overrides of `m_Bones` on model-backed skinned renderers remain
  unrebound; needs engine-side rebinding and a reproducing package.
- Runtime wing/tail playback is unimplemented and stays a visible limitation.

## Latest automated validation (2026-12-01, `chore/repo-lean-cleanup`)

- Build (`--no-incremental`, Release): 0 errors, 79 warnings.
- Test: 1491/1491 passed.
- UI bundle audit: 3/3 PASS (station, pre-import, error-report, version 1.0.10).
- Python tests: 28/28 passed.
- Docs-site tests: 95/95 passed.
- Not run (engine-bound): `Tests/ModelUnits`, `Tests/Textures`,
  `--serialized-skin`, `--engine-api`/`--dump-type`, `scripts/RunStationDemo.py`,
  `scripts/Install-Mod.ps1`, and all in-game checks.

## Installed versus live-verified

- Installed 2026-12-01 (with Resonite closed): ResoniteModLoader 5.0.4, Harmony
  3.0.0, and UnityPackageImporter `9E044546` (from `v0.0.7` / `master`).
- No whole-avatar live acceptance yet. The consolidated acceptance checklist
  lives in [AVATAR_CONVERSION_PROGRESS.md](AVATAR_CONVERSION_PROGRESS.md).
