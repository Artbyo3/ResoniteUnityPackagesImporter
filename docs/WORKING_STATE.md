# Current working state

Last updated: 2026-12-03. Short entry point; history lives in the
[conversion ledger](AVATAR_CONVERSION_PROGRESS.md). Updated in the same commit as
the work it describes (rules in AGENTS.md).

## Objective

Preserve whole-avatar appearance and usable behavior when importing VRChat SDK,
Modular Avatar, VRCFury, and mixed-source packages into Resonite. Contract:
[avatar conversion scope](AVATAR_CONVERSION_SCOPE.md). Component evidence:
[coverage catalog](AVATAR_COMPONENT_COVERAGE.json).

## Workspace

Branch `chore/release-packaging-cleanup` (branched from `master` at `7e2e084`):
- Updated `scripts/Package-Release.ps1`, `scripts/Prepare-ResoluteManifest.py`, and `scripts/Install-Mod.ps1` so distributed license files carry a `.txt` extension (`LICENSE.txt` in release assets, ZIP, and `SHA256SUMS.txt`; `UnityPackageImporter.LICENSE.txt` when installed).
- Removed the duplicate `UnityPackageImporter-testing-build.zip` copy from `scripts/Package-Release.ps1` and `docs/RESOLUTE_DISTRIBUTION.md` so releases produce only the single versioned archive (`UnityPackageImporter-v<version>.zip`) plus individual DLLs and notices.
- Updated `README.md`, `docs-site/pages/index.md`, and `docs-site/pages/ja/index.md` download links to point directly to `UnityPackageImporter-v0.0.8.zip` instead of `UnityPackageImporter-testing-build.zip`.
- Added regression checks in `Tests/test_resolute_distribution.py`, `docs-site/tests/test_release_baseline.py`, and `docs-site/tests/test_japanese_parity.py`.

## Next actionable dependency

- Review `chore/release-packaging-cleanup` and merge/ship on explicit approval; subsequent releases built with `scripts/Package-Release.ps1` will emit `LICENSE.txt` and the single versioned ZIP.
- .NET 11 runtime (`2026.11.30`, ResoniteModLoader 5.0.4 + Harmony 3.0.0):
  both non-async `UniversalImporter.Import` overloads are hooked; engine API
  behavior on 2026.11.30 is unverified (`LastVerifiedResoniteVersion` stays
  unchanged in [engine compatibility](ENGINE_COMPATIBILITY.md)).
- Remaining Phase 1–2 and Phase 4–6 roadmap epics (`#135`–`#141`) stay tracked
  on GitHub.

## Latest automated validation (2026-12-03, `chore/release-packaging-cleanup`)

- Python tests (`python -B -m unittest discover -s Tests -p "test_*.py"`): 29/29 passed.
- Docs-site tests (`python -B -m unittest discover -s docs-site/tests`): 102/102 passed.
- Release packaging (`powershell -NoProfile -File scripts/Package-Release.ps1 -OutDir scratch/release-check`): exited 0 (Release build succeeded, C# regression suite `1541/1541 passed`, UI bundle audit 3/3 passed, `Tests/test_resolute_distribution.py` 9/9 passed, ZIP/SHA256SUMS/Resolute manifest verified and scratch output cleaned).
- Not run (Resonite-bound checks skipped by agent): `Tests/ModelUnits`, `Tests/Textures`, `--serialized-skin`, `--engine-api`/`--dump-type`, `scripts/RunStationDemo.py`, and all in-game checks.

## Installed versus live-verified

- Installed locally from `feat/material-shader-fidelity` (`241ef73` / merged in `#143` `700c3ef`): DLL `7892812A` (superseding prior `8B130B63`, `4BC449D2`, and `EC428335` checkpoints). Earlier `4BC449D2` live test on `2026.11.30.1384` reported 0 mod errors, resolved addon/m_Bones/PhysBone issues; `19_13_39.log` from `2E7BF8A5` recorded 0 mod errors and 0 bake errors; `7892812A` audit hardening and `0.0.8` build have not completed full whole-avatar live acceptance.
- No whole-avatar live acceptance yet. The consolidated acceptance checklist
  lives in [AVATAR_CONVERSION_PROGRESS.md](AVATAR_CONVERSION_PROGRESS.md).
