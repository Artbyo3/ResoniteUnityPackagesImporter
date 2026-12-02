# Poiyomi

Poiyomi materials are translated to native Resonite materials. **The shader itself does not run in Resonite**, and the result is approximate.

## What transfers

- **Both paths:** Base color and texture, normal maps, static multi-layer emission (`_EnableEmission` + `_EnableEmission1`–`3` combined with HDR color normalization), blend modes, metallic texture channel selection and inversion, full color adjustment (`_MainColorAdjustToggle` with hue shift, saturation, brightness, min brightness, and mask), and decals (`_DecalEnabled` / `1`–`3` with position, scale, static rotation, tiling, blend modes, and masks).
- **Toon path:** UV selections, rim lighting, outlines, MatCap, occlusion, subsurface settings, flat/unshaded white ramps, detail albedo & detail normal map baking (`_DetailEnabled` into main albedo and RNM-blended normal map), and texture, multilayer, shade-map, and skin shadow ramps.
- **PBS path:** Detail textures and an approximation of height displacement. Toon-specific effects such as outlines and MatCap are lost on this path.

Automatic conversion selects Xiexe Toon for toon lighting and PBS Metallic for wrapped, realistic, cloth and SDF lighting, following the [official Unity SDK converter rules](https://github.com/Yellow-Dog-Man/Resonite.UnitySDK/tree/809f86046a1d49ed44f30a80c89d67062fee5473/Assets/ResoniteSDK/MaterialConverters/Custom/Poiyomi). Disabling shading selects the toon path. The material editor's explicit toon override keeps Poiyomi property mappings while selecting Xiexe.

## What does not transfer

Animated shader effects (scrolling/panning UVs, hue speed, decal rotation speed, blinking), dissolve, AudioLink, 2nd MatCap layers, masked MatCap restriction on `XiexeToonMaterial`, and arbitrary vertex manipulation are not reproduced. Texture and UV behavior is also limited by the target material's capabilities.

These visual limitations appear on the station tablet and the item's in-world import receipt without, by themselves, blocking avatar creation.

## Static emission and baked layers

Static emission maps and masks use a texture-composition baker. Masks preserve their selected RGBA channel and inversion. Multiple static emission layers on a shared UV channel are summed and normalized against their peak HDR color multiplier so relative colors and glow balance stay intact.

The supported static path requires:

- A shared UV channel (different scale/offset within the same UV can be baked on the toon path and matching-UV0 PBS materials).
- Compatible repeat or clamp wrapping.
- Ordinary LDR textures. Sampling respects source color-space and alpha settings.

Different UV channels, generated or animated mask coordinates, global-mask blending, base-color-dependent emission, and HDR input textures warn and skip the unsupported layer while keeping valid layers and other material features intact. Missing composition inputs recover through companion packages.
