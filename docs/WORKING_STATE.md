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

Branch `release/v0.0.8` (branched from `master` at `700c3ef`, PR `#143` merged):
- Prepared release **0.0.8**:
  - Bumped mod version (`UnityPackageImporter.csproj`, `ModMetadata.cs`), `README.md`, `CHANGELOG.md`, `docs-site/release-baseline.json` (pinned to `700c3efb6729a7a0282961a8ffbc59ecf50a49ba`), `docs-site/visual-guides.json`, and `docs-site/pages/getting-started/installation.md`.
  - Built and verified release assets via `scripts/Package-Release.ps1` (`dist/release-assets/0.0.8/`).

## Next actionable dependency

- Merge `release/v0.0.8` into `master` (`Artbyo3/ResoniteUnityPackagesImporter`), tag `v0.0.8`, and publish the `VER 0.0.8` GitHub Release with all verified assets from `dist/release-assets/0.0.8/`.
- .NET 11 runtime (`2026.11.30`, ResoniteModLoader 5.0.4 + Harmony 3.0.0):
  both non-async `UniversalImporter.Import` overloads are hooked; engine API
  behavior on 2026.11.30 is unverified (`LastVerifiedResoniteVersion` stays
  unchanged in [engine compatibility](ENGINE_COMPATIBILITY.md)).
- Remaining Phase 1–2 and Phase 4–6 roadmap epics (`#135`–`#141`) stay tracked
  on GitHub.

## Latest automated validation (2026-12-02, `release/v0.0.8`)

- Build (`--no-incremental`, Release): 0 errors, 79 warnings.
- Test: 1541/1541 passed.
- UI bundle audit: 3/3 PASS (station, pre-import, error-report, version 1.0.10).
- Package release script (`scripts/Package-Release.ps1`): passed (`UnityPackageImporter-v0.0.8.zip` + Resolute distribution checks).
- Component coverage: `--component-coverage docs/AVATAR_COMPONENT_COVERAGE.json` passed.
- Python tests: 28/28 passed.
- Docs-site tests: 95/95 passed (`docs-site/release_baseline.py` passed).
- Not run (engine-bound): `Tests/ModelUnits`, `Tests/Textures`,
  `--serialized-skin`, `--engine-api`/`--dump-type`, `scripts/RunStationDemo.py`,
  and all in-game checks.

## Installed versus live-verified

- Installed locally from `feat/material-shader-fidelity` (`241ef73` / merged in `#143` `700c3ef`): DLL `7892812A` (superseding prior `8B130B63`, `4BC449D2`, and `EC428335` checkpoints). Earlier `4BC449D2` live test on `2026.11.30.1384` reported 0 mod errors, resolved addon/m_Bones/PhysBone issues; `19_13_39.log` from `2E7BF8A5` recorded 0 mod errors and 0 bake errors; `7892812A` audit hardening and `0.0.8` build have not completed full whole-avatar live acceptance.
- No whole-avatar live acceptance yet. The consolidated acceptance checklist
  lives in [AVATAR_CONVERSION_PROGRESS.md](AVATAR_CONVERSION_PROGRESS.md).
