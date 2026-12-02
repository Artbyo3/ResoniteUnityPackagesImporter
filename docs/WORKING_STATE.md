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

Branch `feat/material-shader-fidelity` (branched from `master` at `68e0b09`,
PRs `#134` and `#142` merged):
- Implemented Phase 3 shader and material visual fidelity (`#137`):
  - **lilToon (`LilToonSettings`, `LilToonRamp`, `LilToonMaterialConverter`, `MainTextureBakePlan`, `NormalMapBlendPlan`, `MultiEmissionPlan`, `MetallicGlossPackPlan`):**
    - Baked HSVG (`_MainTexHSVG`), gradation (`_MainGradationTex`), 2nd/3rd main overlays (`_UseMain2ndTex`, `_UseMain3rdTex` with `_Color2nd`/`_Color3rd` and `_Main2ndTexAngle`/`_Main3rdTexAngle`, blend/alpha modes, decal clamping, and blend masks), and `_AlphaMask` modes into cached RGBA PNGs (`BakedTextureImporter` + `MissingTextureAssignments.RegisterMany` recovery).
    - Blended `_BumpMap` + `_Bump2ndMap` (+ `_Bump2ndScaleMask`) in tangent space via Reoriented Normal Mapping (RNM).
    - Combined 1st + 2nd static emission layers (`_UseEmission` + `_UseEmission2nd`) with per-channel HDR normalization.
    - Wired rim lighting (`_UseRim`) and backlight approximation (`_UseBacklight`), metallic/smoothness/specular reflections (`_UseReflection` + `_MetallicMap`/`_SmoothnessTex` packing), unmasked Additive/Screen MatCap approximation, unlit/shadowless flat white ramps (`_AsUnlit` / disabled `_UseShadow`), and averaged `_ShadowColorTex` / `_Shadow2ndColorTex` / `_Shadow3rdColorTex` / `_OutlineTex` tinting.
  - **Poiyomi (`PoiyomiSettings`, `PoiyomiMaterialConverter`, `MainTextureBakePlan`, `NormalMapBlendPlan`, `MultiEmissionPlan`):**
    - Baked `_MainColorAdjustToggle` (respecting `_MainHueShiftToggle` and `_MainColorAdjustTexture` / `_MainColorAdjustMask`, hue shift, saturation, brightness, min brightness) on both Toon and PBS paths, Toon detail albedo (`_DetailEnabled`) and RNM detail normal blending (`_DetailNormalMap`), decals (`_DecalEnabled` / `1`–`3` including shared `_DecalMask` + per-decal channel), and Poiyomi `_AlphaMask` / `_AlphaMod`.
    - Combined static emission layers 0–3 (`_EnableEmission` + `_EnableEmission1`–`3`) with per-channel HDR normalization, mapped `PoiyomiLighting.Flat` and disabled shading to a flat white ramp, guarded masked/non-additive MatCap (`_MatcapMask` / `_MatcapAdd`), and updated shader diagnostics.
  - **Unity Standard / URP (`StandardMaterialSettings`, `FileImportHelperTaskMaterial`):**
    - Added blend mode mapping (`_Mode`, URP `_Surface` + `_AlphaClip`, `RenderType`), `_Cutoff`, `_BaseColor`, `_Glossiness` / `_GlossMapScale`, `_EMISSION` keyword gating, and detail albedo/normal slot assignments.

## Next actionable dependency

- Build and install (`scripts/Install-Mod.ps1` with Resonite closed) from
  `feat/material-shader-fidelity` to live-test baked lilToon/Poiyomi textures,
  blended normals, multi-layer emissions, rims, reflections, decals, and flat
  shading in Resonite.
- .NET 11 runtime (`2026.11.30`, ResoniteModLoader 5.0.4 + Harmony 3.0.0):
  both non-async `UniversalImporter.Import` overloads are hooked; engine API
  behavior on 2026.11.30 is unverified (`LastVerifiedResoniteVersion` stays
  unchanged in [engine compatibility](ENGINE_COMPATIBILITY.md)).
- Remaining Phase 1–2 and Phase 4–6 roadmap epics (`#135`–`#141`) stay tracked
  on GitHub.

## Latest automated validation (2026-12-02, `feat/material-shader-fidelity`)

- Build (`--no-incremental`, Release): 0 errors, 79 warnings.
- Test: 1541/1541 passed.
- UI bundle audit: 3/3 PASS (station, pre-import, error-report, version 1.0.10).
- Component coverage: `--component-coverage docs/AVATAR_COMPONENT_COVERAGE.json` passed.
- Python tests: 28/28 passed.
- Docs-site tests: 95/95 passed.
- Not run (engine-bound): `Tests/ModelUnits`, `Tests/Textures`,
  `--serialized-skin`, `--engine-api`/`--dump-type`, `scripts/RunStationDemo.py`,
  and all in-game checks.

## Installed versus live-verified

- Latest installed from `master` (`68e0b09` / PR `#142`): DLL `EC428335` (superseding prior `8B130B63` / `4BC449D2` checkpoints; 0 mod errors and resolved `m_Bones` / `.fbx` material / PhysBone collider issues on `2026.11.30.1384`); `feat/material-shader-fidelity` changes are not yet installed or live-tested.
- No whole-avatar live acceptance yet. The consolidated acceptance checklist
  lives in [AVATAR_CONVERSION_PROGRESS.md](AVATAR_CONVERSION_PROGRESS.md).
