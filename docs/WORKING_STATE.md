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

Branch `docs/japanese-workspace-parity` (branched from `master` at `2a2a263`):
- Updated the Japanese documentation site (`docs-site/pages/ja/`, `docs-site/zensical.ja.toml`, `docs-site/workspace.ja.toml`, `docs-site/visual-guides.ja.json`, `docs-site/capabilities-ja.json`) to match the English `v0.0.8` structure, integrated workspace reader, visual-first guides, 3-view compositions, component support maps (VRChat SDK, Modular Avatar, VRCFury), and GitHub-connected project-status presentation.
- Extended `docs-site/build.py`, `docs-site/docs_workspace.py`, `docs-site/visual_guides.py`, `docs-site/docs_compositions.py`, `docs-site/support_map.py`, `docs-site/local_support_snapshot.py`, client-side scripts (`docs-site/pages/javascripts/*.js`), and `docs-site/pages/stylesheets/docs-compositions.css` to support localized `"ja"` builds alongside `"en"`.
- Added `docs-site/tests/test_japanese_parity.py` covering Japanese navigation, workspace compilation, visual guides, release baseline alignment, and capability translations.

## Next actionable dependency

- Review the `docs/japanese-workspace-parity` preview/PR and merge into `master` when approved.
- .NET 11 runtime (`2026.11.30`, ResoniteModLoader 5.0.4 + Harmony 3.0.0):
  both non-async `UniversalImporter.Import` overloads are hooked; engine API
  behavior on 2026.11.30 is unverified (`LastVerifiedResoniteVersion` stays
  unchanged in [engine compatibility](ENGINE_COMPATIBILITY.md)).
- Remaining Phase 1–2 and Phase 4–6 roadmap epics (`#135`–`#141`) stay tracked
  on GitHub.

## Latest automated validation (2026-12-03, `docs/japanese-workspace-parity`)

- Docs-site tests (`python -B -m unittest discover -s docs-site/tests`): 102/102 passed (95 existing + 7 new Japanese parity tests).
- Release baseline audit (`python docs-site/release_baseline.py`): passed (`v0.0.8`, 32 evidence files at `700c3efb6729a7a0282961a8ffbc59ecf50a49ba`).
- Docs-site build (`python docs-site/build.py --local` and `python docs-site/build.py`): both exited 0 with no Zensical issues; verified `site/assets/docs-workspace.json` (24 EN topics) and `site/ja/assets/docs-workspace.json` (24 JA topics).
- Python tests (`python -B -m unittest discover -s Tests -p "test_*.py"`): 28/28 passed.
- Not run: C# build/regression tests (`UnityPackageImporter` / `Tests` C# code untouched in this docs-only branch) and engine-bound checks (`Tests/ModelUnits`, `Tests/Textures`, `--serialized-skin`, `--engine-api`/`--dump-type`, `scripts/RunStationDemo.py`, and all in-game checks).

## Installed versus live-verified

- Installed locally from `feat/material-shader-fidelity` (`241ef73` / merged in `#143` `700c3ef`): DLL `7892812A` (superseding prior `8B130B63`, `4BC449D2`, and `EC428335` checkpoints). Earlier `4BC449D2` live test on `2026.11.30.1384` reported 0 mod errors, resolved addon/m_Bones/PhysBone issues; `19_13_39.log` from `2E7BF8A5` recorded 0 mod errors and 0 bake errors; `7892812A` audit hardening and `0.0.8` build have not completed full whole-avatar live acceptance.
- No whole-avatar live acceptance yet. The consolidated acceptance checklist
  lives in [AVATAR_CONVERSION_PROGRESS.md](AVATAR_CONVERSION_PROGRESS.md).
