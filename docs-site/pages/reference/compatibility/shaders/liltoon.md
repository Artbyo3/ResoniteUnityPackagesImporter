# lilToon

A supported subset of lilToon properties is converted to native Resonite materials (`XiexeToonMaterial`). **This is an approximation, not a complete recreation of the Unity shader.**

## What transfers

- **Base albedo & baked layers:** `_MainTex` + `_Color`, HSVG color adjustment (`_MainTexHSVG`), gradation mapping (`_MainGradationTex`), 2nd and 3rd main texture overlays (`_UseMain2ndTex`, `_UseMain3rdTex` with blend modes, alpha modes, decal bounds, static rotation, and blend masks), and `_AlphaMask` modes are baked into the main RGBA texture.
- **Normals:** Single normal maps and dual normal maps (`_UseBumpMap` + `_UseBump2ndMap`, including `_Bump2ndScaleMask`) are blended via Reoriented Normal Mapping (RNM).
- **Static multi-layer emission:** First and second static emission layers (`_UseEmission` + `_UseEmission2nd`) are composited with RGB+alpha blend masks, main texture transforms, fluorescence scaling, and HDR color normalization.
- **Lighting, reflections & rims:** 3-band shadow ramps (including averaged `_ShadowColorTex` / `_Shadow2ndColorTex` / `_Shadow3rdColorTex` tinting), outlines (including averaged `_OutlineTex` tinting), rim lighting (`_UseRim`) and backlight approximation (`_UseBacklight`), metallic/smoothness/specular reflections (`_UseReflection` with packed `_MetallicGlossMap` or separate `_MetallicMap` / `_SmoothnessTex`), and unmasked Additive/Screen MatCap.

## What is not handled by this path

- Animated scrolling/rotating UVs, blinking, audio-reactive effects (`_UseAudioLink`), glitter, parallax, non-additive emission blending, and emission blended with shaded base color.
- Cross-UV 2nd/3rd layers or 2nd normal maps that rely on a separate UV channel other than UV0.
- Masked MatCap layers and 2nd MatCap layers (skipped with a warning rather than blowing out the whole surface).

Unsupported or approximated features appear on the item's unified import status, on the station tablet, and in its in-world receipt. Visual limitations alone do not block avatar creation; structural readiness is checked separately.
