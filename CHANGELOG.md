# Changelog

## 0.0.9

Requires Resonite 2026.11.30 or newer (.NET 11) and ResoniteModLoader 5.0.4 or newer (Harmony 3).

- Isolated per-avatar conversion execution and initial-appearance gating in scenes with multiple avatars or stray unowned objects so a failing sibling or unowned operation does not leave healthy avatars' `BoneAttachment` operations stuck in `Pending` (#145, #150).
- Deferred missing-prefab stripped `RectTransform` (`ClassId 224`) aliases and kept skipped optional VRCFury initial-appearance passes as non-blocking warnings so `Create Avatar` is no longer blocked when optional VRCFury initial appearance cannot verify an incomplete scene graph (#148, #150).
- Replaced native `Bitmap2D.Save` in `MaterialTextureProcessor` with pure-managed PNG encoding (`RgbaPng`), added graceful material-warning degradation without redundant retries when optional processed textures fail to decode, tagged decode/encode failure reasons (`TextureDecodeFailed` / `TextureEncodeFailed`), and mapped all Material Customizer stages to `MaterialCustomization` (#149, #150).
- Improved shareable import diagnostic reports with scene-scope summaries, deduplicated non-error plan diagnostics and anonymous warnings (`; count N`), allowlist-filtered unsupported VRCFury feature counts, and primary exception type/reason in compact GitHub issue drafts (#150).
- Cleaned up release archive naming and license file extensions (#147), updated the Japanese documentation site to match the English workspace layout (#146), centralized engine reflection helpers, and added automated repo hygiene lints.

Known issues: runtime PhysBone colliders remain paused (`CollideWithOwnBody` disabled). Animated UV coordinates, animated emission/blinking, dissolve, AudioLink, masked or 2nd MatCap layers, and complex Animator controllers remain partial or unsupported. Avatar conversion is experimental.

## 0.0.8

Requires Resonite 2026.11.30 or newer (.NET 11) and ResoniteModLoader 5.0.4 or newer (Harmony 3).

- Expanded avatar rig, multi-avatar scene ownership, nested prefab composition, and initial-appearance reconstruction fidelity.
- Added standalone hostless avatar-addon deferral (`REQUIRES_HOST_AVATAR`) and `SkinnedMeshRenderer.m_Bones` prefab override rebinding while filtering harmless Unity editor properties.
- Preserved native model materials for embedded `.fbx` material references and added support for trailing editor extension YAML documents in `.mat` files.
- Improved PhysBone physics conversion (virtual endpoints for terminal chains and Advanced `Stiffness` mapping) and paused runtime `DynamicBoneSphereCollider` attachment (`PHYSBONE_COLLIDERS_SKIPPED`) pending reliable collider conversion.
- Added Phase 3 shader and material visual fidelity across lilToon, Poiyomi, and Unity Standard/URP:
  - Baked lilToon HSVG, gradation, 2nd/3rd main overlays (`_Color2nd`/`_Color3rd`, angles, blend/alpha modes, decal bounds, masks), and `_AlphaMask` modes, plus Poiyomi color adjustment (with hue toggle and mask), Toon detail albedo, decals `0`–`3` (with shared/per-layer masks), and `_AlphaMask`/`_AlphaMod`.
  - Blended dual tangent-space normal maps (lilToon `_Bump2ndMap` + mask; Poiyomi Toon `_DetailNormalMap`) via Reoriented Normal Mapping.
  - Combined static multi-layer emission (lilToon 1st + 2nd; Poiyomi `0`–`3`) with per-channel HDR normalization.
  - Mapped lilToon rim/backlight, metallic/smoothness/specular reflections (with separate map packing), flat unlit ramps (`_AsUnlit` / disabled shadow), averaged shadow/outline texture tints, Poiyomi `Flat` white ramps, masked/non-additive MatCap safety guards, and Standard/URP blend modes, `_BaseColor`, `_Cutoff`, `_Glossiness`, `_EMISSION` gating, and detail maps.

Known issues: runtime PhysBone colliders are paused (`CollideWithOwnBody` disabled). Animated UV coordinates, animated emission/blinking, dissolve, AudioLink, masked or 2nd MatCap layers, and complex Animator controllers remain partial or unsupported. Avatar conversion is experimental.

## 0.0.7

Requires Resonite 2026.11.30 or newer (.NET 11) and ResoniteModLoader 5.0.4 or newer (Harmony 3). Older ResoniteModLoader versions cannot load mods on the current Resonite.

- Work on Resonite's .NET 11 update: the import hook now uses methods Harmony 3 can patch.
- VRChat Expressions Menu toggles now work for simple FX layers (on/off toggles and int selectors) and start from the avatar's parameter defaults.
- PhysBones now use Resonite's dynamic bone units: pull, spring, immobile, angle limits and gravity are converted instead of copied.
- Object on/off animation clips are no longer rejected, which also fixes VRCFury object toggles.
- VRChat constraints and VRCHeadChop are detected by their real script IDs; component names no longer turn behaviors on.
- Unreadable PhysBone and constraint numbers are reported instead of silently becoming 0.

Known issues: radial puppets, gesture-driven expressions and Animator layers with other shapes stay disabled. Some prefab overrides on objects inside FBX models are not applied (for example hidden parts and material swaps on some avatars). PhysBone curves and hinge/polar limits are approximated. Avatar conversion is experimental.

## 0.0.6

- Change the mod maintainer and Harmony identity to Artbyo3, keeping all previous contributors in the in-game author field and preserving license notices.
- Prepare Resolute catalog metadata and pinned release artifacts, including YamlDotNet and license notices.
- Generate checksums and a local submission folder from verified release files.
- Keep the existing manual-install ZIP download name available alongside the versioned ZIP.

## 0.0.5

- Check engine compatibility at startup and warn when engine updates may break import hooks.
- Fill in missing translations for import result messages.
- Fix material picker navigation, search, and materials created during an import.
- Refresh material thumbnails when materials or textures change and clean up old cache files.
- Keep accordion groups independent when their names match.
- Resolve nested prefab object IDs that could incorrectly block avatar creation.
- Skip dangling mesh references in an imported model with a warning instead of blocking the whole avatar.
- Defer unsupported nested prefabs without meshes and their operations with a warning.
- Warn about referenced prefabs absent from the package instead of blocking otherwise valid output.
- Improve error reporting and keep the mod loading after an asset-hook registration failure.
- Update the station UI bundle and English and Japanese documentation.
- Check template binding contracts in CI to catch missing or renamed controls.

Real reconstruction failures still block output. Full expansion of unsupported nested prefabs is not included.
