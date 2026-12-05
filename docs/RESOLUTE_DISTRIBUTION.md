# Resolute Distribution

## Status and Identity
The release tools prepare files locally without pushing, opening PRs, or publishing to Resolute.
- Maintainer / author folder: `Artbyo3`
- Mod/Harmony ID: `Artbyo3.UnityPackageImporter`
- Target platform: Windows (until other platforms are tested)
- Conflicting legacy ID: `net.dfgHiatus.UnityPackageImporter` (replace old DLLs and remove renamed duplicates before launching)

## Prepare Locally
Run from the repository root with Python 3.11+ and build prerequisites:
```powershell
powershell -NoProfile -File scripts/Package-Release.ps1
```
This runs the Release build, standalone regression tests, UI bundle audit, and distribution tests, outputting `dist/release-assets/<version>/` (both DLLs, `LICENSE.txt`, `THIRD_PARTY_NOTICES.md`, `README.md`, `SHA256SUMS.txt`, and `UnityPackageImporter-v<version>.zip`) plus `dist/resolute/<version>/manifest/Artbyo3/`.

To regenerate manifest metadata without rebuilding:
```powershell
python scripts/Prepare-ResoluteManifest.py --artifacts dist/release-assets/<version> --output dist/resolute/<version> --version <version>
```
Never rebuild or replace release assets after submitting their hashes; publish a new version for binary changes.

## Live Validation & Submission
1. With Resonite closed, back up existing mod/config and run `scripts/Install-Mod.ps1`.
2. Restart Resonite and verify startup logs, settings, package imports, station UI, and local error reporting.
3. On explicit maintainer `"ship it"`, publish the GitHub release from `dist/release-assets/<version>/`, verify downloaded hashes, and submit one PR adding/merging the new version in `resonite-mod-manifest`.
4. After merge, verify clean installation, upgrades, and removal through Resolute before claiming Resolute support.
