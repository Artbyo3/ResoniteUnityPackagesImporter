# Whole-avatar conversion implementation ledger

Local work on 2026-10-24, based on master a93144b. This ledger is not a release
announcement or a claim of complete avatar compatibility. No changes in this
ledger have been confirmed by a live Resonite import.

## Phase 3 shader and material visual fidelity (`feat/material-shader-fidelity`, 2026-12-02)

Implemented offline on `feat/material-shader-fidelity` off `master` (`68e0b09`) and
verified against 1,541 C# regression tests (not yet installed or live-verified in
Resonite):

- Engine-free baking and UV plans (`LayerUvTransform`, `MainTextureBakePlan`,
  `NormalMapBlendPlan`, `MultiEmissionPlan`, `MetallicGlossPackPlan`,
  `TextureCompositionBaker`, `BakedTextureImporter`):
  - Baked lilToon `_MainTexHSVG`, `_MainGradationTex`, 2nd/3rd main overlays
    (blend/alpha modes, masks, decal clamp, static rotation), and `_AlphaMask`
    modes, plus Poiyomi `_MainColorAdjustToggle` (hue, saturation, brightness,
    min brightness, mask), Toon `_DetailEnabled` albedo, and decals 0–3 (position,
    scale, static rotation, tiling, blend modes, masks) into cached RGBA PNGs with
    companion-package recovery (`MissingTextureAssignments.RegisterMany`).
  - Blended lilToon `_BumpMap` + `_Bump2ndMap` (+ `_Bump2ndScaleMask`) and Poiyomi
    Toon `_BumpMap` + `_DetailNormalMap` via tangent-space Reoriented Normal
    Mapping (RNM).
  - Combined static multi-layer emission for lilToon (`_UseEmission` +
    `_UseEmission2nd`) and Poiyomi (`_EnableEmission` + `_EnableEmission1`–`3`) with
    per-channel HDR multiplier normalization.
- Native material property mappings (`LilToonSettings`, `LilToonRamp`,
  `LilToonMaterialConverter`, `PoiyomiSettings`, `PoiyomiMaterialConverter`):
  - Added lilToon `_UseRim` / `_UseBacklight`, `_UseReflection` (+
    `_MetallicMap` / `_SmoothnessTex` packing), unmasked Additive/Screen MatCap
    approximation, and averaged `_ShadowColorTex` / `_Shadow2ndColorTex` /
    `_Shadow3rdColorTex` / `_OutlineTex` tinting.
  - Mapped `PoiyomiLighting.Flat` / disabled shading to a flat white ramp and
    updated Poiyomi warnings to stop flagging now-baked color adjust, toon detail,
    and emission layers while retaining honest warnings for Tier 3 engine limits.
- Audit hardening against real serialized Unity materials (`StandardMaterialSettings`,
  `FileImportHelperTaskMaterial`, `MainTextureBakePlan`,
  `LilToonMaterialConverter`, `PoiyomiSettings`, `PoiyomiMaterialConverter`):
  - Fixed lilToon real property names (`_Color2nd` / `_Color3rd`, `_Main2ndTexAngle` / `_Main3rdTexAngle`, and multi-frame `_Main2ndTexDecalAnimation` detection), plus assigned flat white shadow ramps when `_UseShadow == 0` or `_AsUnlit == 1`.
  - Fixed Poiyomi `_MainHueShiftToggle` gating, `_MainColorAdjustTexture` lookup, shared `_DecalMask` + `_Decal{0-3}MaskChannel`, `_AlphaMask` / `_AlphaMod` baking, and skipped masked or non-additive (`_MatcapAdd == 0`) MatCap on `XiexeToonMaterial` instead of tinting the whole surface.
  - Upgraded the fallback Standard/URP `PBS_Metallic` converter with `_Mode` / `_Surface` / `_AlphaClip` blend mapping, `_BaseColor`, `_Cutoff`, `_Glossiness` / `_GlossMapScale`, `_EMISSION` keyword gating, and detail albedo/normal textures.

## `4BC449D2` live verification, paused runtime colliders, and embedded FBX materials (`fix/live-test-addons-mbones-physbones`, 2026-12-02)

Live test of `4BC449D2` across 4 packages (`2026.11.30.1384`, 0 mod `[ERROR]`
lines) confirmed that standalone addon deferral, `m_Bones` override mapping,
harmless override filtering, and PhysBone virtual endpoints eliminated all
corresponding warnings and false Error Report popups. Follow-up fixes added on
the branch (verified against 1,530 C# regression tests; not yet installed):

- Paused runtime PhysBone colliders and self-collision
  (`AvatarPhysBoneRuntime`, `PreparedImportItem`): added optional
  `attachColliders = false` parameter on `BuildAsync`, set
  `CollideWithOwnBody = false`, and logged `PHYSBONE_COLLIDERS_SKIPPED` when
  colliders are present so `DynamicBoneChain` physics keep clean armatures
  without converted colliders shoving bones out of place (planner parsing and
  diagnostics stay active for future fidelity improvements).
- Preserved native materials for embedded `.fbx` material GUIDs and supported
  trailing `.mat` YAML documents (`UnityMaterialData`, `SkinnedMeshRenderer`,
  `FileImportTaskScene`, `UnityProjectImporter`): added
  `UnityMaterialData.IsYamlMaterialPath` so non-`.mat` references (such as
  embedded model materials pointing to `.fbx` GUIDs) retain the model's
  already-imported native material instead of failing YAML parsing with
  `Did not find expected <document end>.`, and updated `UnityMaterialData.Parse`
  to locate the single `Material:` document when trailing editor extension
  documents are present.

## Standalone addon deferral, `m_Bones` overrides, and PhysBone fidelity (`fix/real-avatar-runtime-bugs` / `fix/live-test-addons-mbones-physbones`, 2026-12-02)

Based on the `8B130B63` live test log (Resonite `2026.11.30.1384`, 5 imported
packages, 0 mod `[ERROR]` lines) and owner feedback on inconsistent PhysBone
conversions, implemented offline and verified against 1,529 C# regression
tests (not yet installed or live-verified in Resonite):

- Standalone host-avatar addon deferral (`AvatarConversionOperations`,
  `ImportResult`, `UnityPrefabImportTask`): helper/locomotion addon prefabs
  bundled alongside avatars (no descriptor, no `Animator`, no humanoid model,
  and all operations targeting external humanoid/unmapped bones) are now
  classified with `AvatarOperationExecutionState.RequiresHostAvatar` (`Info`
  diagnostic `REQUIRES_HOST_AVATAR`) instead of executing standalone and
  failing `TARGET_NOT_FOUND`, keeping keep-in-world `StructureReady` and ending
  false Error Report popups.
- `SkinnedMeshRenderer.m_Bones` overrides and Unity editor metadata filtering
  (`UnityPropertyPath`, `MModificationsParser`, `SkinBoneMapping`,
  `SkinnedMeshRenderer`): filtered harmless Unity editor/renderer overrides
  (`m_ConstrainProportionsScale`, `m_ProbeAnchor`, `m_ReceiveShadows`,
  `m_CastShadows`, `m_DirtyAABB`, etc.) before `TrySet`, added `SourceObj` ->
  `Dictionary<string, ulong>` reference conversion for `m_Bones.Array.data[N]`,
  and merged/rebound overridden bones on inline prefab renderers via
  `SkinBoneMapping.MergeOverrideCandidates`.
- PhysBone fidelity, safety, and driver conflict guards (`AvatarPhysBoneModel`,
  `AvatarPhysBonePlanner`, `PhysBoneTuning`, `AvatarPhysBoneRuntime`,
  `AvatarConstraintRuntime`): skipped `InsideBounds` and plane colliders to
  prevent inverted repulsion, approximated tall capsules with symmetric Y-axis
  `DynamicBoneSphereCollider` segments under normalized local collider
  rotations, synthesized `PhysBoneEndpoint` children for terminal bones with
  non-zero `endpointPosition` (fixing single-bone zero-length gravity skips),
  applied authored `Stiffness` on `IntegrationType == 1` (Advanced) chains while
  preserving `IntegrationType == 0` (Simplified) defaults, emitted per-import
  `Info` diagnostics for skipped colliders and dropped parameters
  (`PHYSBONE_PARAMETERS_APPROXIMATED`, `PHYSBONE_COLLIDER_*`), rejected unknown
  integration/shape types, and prevented overlapping chains and
  `LookAt`/`Aim`/`Scale` constraints from overwriting driven or claimed fields.

## Deferred missing-prefab alias handoff for initial appearance (`fix/real-avatar-runtime-bugs`, 2026-12-02)

Implemented offline and verified against 1,523 C# regression tests (not yet
installed or live-verified in Resonite):

- Initial-appearance alias deferral (`ModularAvatarInitialAppearance`,
  `VrcFuryInitialAppearance`, `AvatarWardrobeComposer`,
  `InitialAppearanceReplay`, `UnityPrefabImportTask`, `UnitySceneImportTask`,
  `UnityStructureComposition`, `VrcFuryInitialAppearanceAdapter`,
  `PreparedImportItem`, `OfflinePackageAuditor`): added `DeferredMissingAliases`
  to `InitialAppearanceContext` (and backward-compatible serialization to
  `InitialAppearanceReplay`), populated it from
  `PrefabCompositionDiagnostics.DeferredMissingAliases`, and skipped proven
  unreferenced stripped Transform aliases without `m_GameObject` in
  `VrcFuryInitialAppearance.ReadHierarchy`, preserving
  `VRCFURY_INITIAL_SOURCE_GRAPH_INCOMPLETE` for every non-deferred unresolved
  alias.

## Universal scene-ownership and FBX skeleton path fixes (`fix/real-avatar-runtime-bugs`, 2026-12-02)

Implemented offline and verified against 1,521 C# regression tests (not yet
installed or live-verified in Resonite):

- Multi-avatar scene sibling ownership (`PreparedImportItem`,
  `ImportResultAdapter`): `IsScopedToOtherAvatar` previously read
  `item.Manifest.Avatars`, which had already been narrowed by
  `AvatarImportSelection.Scope` to the single selected avatar, and
  `ResolveSlot` fell back to `ResolveGameObject` (which rejected slots outside
  `CurrentStructureRootSlot`). Added `UnscopedManifest` and
  `ResolveSceneGameObject` so sibling avatar roots and snapshot-backed sibling
  objects resolve accurately across the whole scene, preventing false
  `OwnershipUnresolved` blockers when an avatar scene contains multiple avatar
  descriptors.
- Model `.meta` skeleton path disambiguation (`AuthoredHumanoidTargets`,
  `UnityAvatarAssetParser`): extracted `BuildHumanoidSkeletonPaths` so
  unrelated duplicate non-humanoid accessory/mesh nodes in a model `.meta`
  skeleton no longer abort humanoid path construction (while keeping strict
  uniqueness checks on every humanoid bone and its ancestor chain), and updated
  `UnityAvatarAssetParser.FromModelMeta` / `ParseAssetOrModelMeta` to retain
  those root-relative skeleton paths for disambiguating duplicate bone names.

## `98DB9CEA` live-session blocker fixes (`fix/real-avatar-runtime-bugs`, 2026-12-02)

Implemented offline and verified against 1,518 C# regression tests and the
offline `--audit-packages` sweep across 21 local extracted package directories
(not yet installed or live-verified in Resonite):

- Viseme link access (`AvatarVisemeRuntime`): replaced non-public
  `FieldDrive<float>.IsLinkGranted` property accesses (blocked under .NET 11
  publicizer runtime rules with `MethodAccessException` during
  **Create Avatar**) with public `ILinkable.ActiveLink` reference checks.
- Prefab composition and index (`UnityPrefabComposer`,
  `UnityStructureComposition`, `OfflinePackageAuditor`, `AvatarPackageIndex`,
  `AvatarImportSelection`): skipped editor-only `m_ConstrainProportionsScale`
  overrides, added diagnostic-gated skipping for orphaned same-GUID
  `m_RemovedComponents`/`m_RemovedGameObjects`, switched composed `Ref(...)`
  output to flow-style `{fileID: ...}` YAML and extended `ReadReferenceAt`
  for block-style references, indexed inline `m_Avatar` references with
  `SourcePath`, and retained scoped `Animators` in `AvatarImportSelection.Scope`.
  Across 21 local extracted cache directories (`154` prefabs, `17` scenes,
  `59` avatars, `151/151` meshes), both `composeErr` and `planErr` reached `0`.
- Deferred missing-source aliases (`AuthoredAppearanceSnapshot`): skipped
  stripped aliases owned by `PrefabInstance` entries already marked
  `HasMissingSource`, preserving strict errors on present prefab instances.
- Authored `Avatar` bone resolution (`UnityAvatarAssetParser`,
  `AuthoredHumanoidTargets`, `AvatarBuildPlanExecutor`, `HumanoidRigSetup`,
  `PreparedImportItem`, `MetaDataFile`): added `ReadAvatarAssetReference` for
  standalone `.asset` (`type: 2`) and inline (`!u!90`) `Avatar` documents,
  wired both into rig setup and build-plan bone resolution, and scoped
  `MetaDataFile.ScanFile` slots strictly to `ModelRootSlot` with skeleton-path
  disambiguation for shared-FBX fallbacks.

## Live-test blocker fixes (`fix/real-avatar-runtime-bugs`, 2026-12-01)

Implemented offline and verified against 1,511 C# regression tests and the
offline `--audit-packages` sweep across 17 local extracted package directories
(not yet installed or live-verified in Resonite):

- VRCFury `ArmatureLink` scaling and legacy `Auto` (`VrcFuryArmatureSemantics`,
  `AvatarPackageIndex`, `AvatarConversionOperations`, `VrcFuryPlanAdapter`,
  `AvatarBuildPlanExecutor`): implemented `scalingFactorPowersOf10Only` (log10
  power-of-10 quantization), `forceOneWorldScale` (forced unit world scale),
  positive explicit `skinRewriteScalingFactor`, and legacy `Auto` (`version < 7,
  linkMode == 4`) descendant `SkinnedMeshRenderer.m_Bones` analysis; plan
  errors dropped from 26 to 1 across all 17 cached packages and
  `VRCFURY_AUTO_REQUIRES_SKIN_ANALYSIS` dropped from 18 to 0.
- Standalone `Avatar` `.asset` humanoid rig setup (`UnityAvatarAssetParser`,
  `AvatarPackageIndex`, `HumanoidRigSetup`, `PreparedImportItem`): extracted
  `Animator` (class 95) `m_Avatar` references and `Avatar` `.asset`
  `m_HumanDescription.m_Human` / `m_TOS` mappings so non-FBX prefab avatars
  build `BipedRig` / `VRIK` rigs without falling back to FBX `.meta` only.
- Missing external FBX texture cleanup (`ModelTexturePathResolver`,
  `FileImportTaskScene`): strips non-existent external FBX texture slots
  before `ModelImportSettings.PBS` material mapping so FrooxEngine does not
  throw `NullReferenceException` when converting unbundled external texture
  paths during model import.
- Prefab composition array growth and orphaned overrides (`UnityPrefabComposer`,
  `UnityStructureComposition`, `OfflinePackageAuditor`): promoted empty-sequence
  growth elements (`YamlScalarNode("0")`) to structured mappings for nested
  curve/array overrides (e.g., `ParticleSystem.startDelay.maxCurve`) and
  allowed unambiguous same-GUID missing override targets to be skipped and
  logged only when a `PrefabCompositionDiagnostics` sink is provided (keeping
  strict no-diagnostics composition unchanged). `composeErr` dropped from 10 to
  4 across the 17 cached packages (16/17 packages at 0 composition errors and
  0 plan errors).
- Multi-avatar scene ownership scope (`ImportResult`, `ImportResultAdapter`):
  added unique sibling-avatar containment checks (`IsScopedToOtherAvatar`) so
  implicit-target operations proven to live inside a sibling avatar root
  resolve to `ImportOwnership.Other` instead of raising `OwnershipUnresolved`
  on unaffected avatars.

## Offline audit top-blocker fixes (`fix/real-avatar-runtime-bugs`, 2026-12-01)

Implemented offline and verified against 1,502 C# regression tests and the
offline `--audit-packages` sweep across 17 local extracted package directories
(not yet installed or live-verified in Resonite):

- Constraint offsets (`SourceNumberReader`, `AvatarConstraintPlanner`):
  added `Vector3OrSequence` and `Vector4OrSequence` accepting sequence-encoded
  `m_TranslationOffsets` / `m_RotationOffsets`, singular `m_TranslationOffset` /
  `m_RotationOffset`, and 3-component Euler offsets (`w` defaults to 1);
  `CONSTRAINT_MALFORMED_NUMBER` dropped from 16 to 0 and compiled constraints
  rose from 0 to 16.
- Modular Avatar stripped transforms (`ModularAvatarInitialAppearance`,
  `ModularAvatarWardrobeCompiler`, `AvatarPackageIndex`): shared
  `BuildHierarchy` and `OrderScopedObjects` now skip stripped FBX transforms
  without `m_GameObject` when `AuthoredHierarchy` is absent and resolve
  inherited transforms when present; `RequiresAuthoredSnapshot` now also covers
  avatars with Modular Avatar components. `MA_WARDROBE_HIERARCHY` duplicate
  Transform ownership dropped from 693 to 0.
- VRChat FX `Bool`-as-`Float` parameters (`VrcFxLayerCompiler`): compiled
  `Bool` expression parameters mapped to `Float` controller parameters via
  in-range `Greater`/`Less` transition thresholds; `FX_PARAMETER_TYPE` dropped
  from 129 to 0.
- Diagnostic-tolerant expression parameters (`ExpressionMenuParser`,
  `PreparedImportItem`): added `ParseParameterYamlWithDiagnostics` so blank
  slots, identical duplicates, conflicting duplicates, and out-of-range
  defaults produce per-entry diagnostics without aborting valid sibling
  parameters (`MENU_LOAD_FAILED` dropped to 0).
- Serialized skin decoding (`UnitySerializedMesh`, `UnitySerializedSkinData`):
  added 1-bone rigid skin decoding (`ch12.dim == 0` with `ch13.dim == 1`) and
  identity normalization for unused bones with all-zero `m_BindPose` matrices;
  parsed serialized meshes across the local extracted cache rose from 124/151
  to 151/151.

## Real-avatar runtime bug fixes (`fix/real-avatar-runtime-bugs`, 2026-12-01)

Implemented offline and compiled (not yet installed or live-verified in Resonite):

- Model fileID resolution: `ModelMetaParser` and `MetaDataFile` now parse Unity
  `internalIDToNameTable`; `FileImportTaskScene` now hashes full nested slot
  paths (`//RootNode/root` + `FindSlotPath(...)`) for `SkinnedMeshRenderer` and
  static `MeshRenderer` identities instead of flat `//RootNode/root/<name>`,
  delegating resolution to `UnityModelFileIdHelper`. Remaining FBX node-hierarchy
  differences beyond nested renderer paths and `internalIDToNameTable` remain
  open for live/FBX verification.
- Stripped FBX transform resolution: `UnityTransformScope` resolves stripped
  transforms across `PrefabInstance` (`m_Modification.m_TransformParent`) and
  `AuthoredAppearanceHierarchy`, and `RuntimeSlotResolver` resolves stripped
  transform slots at runtime using `Transform.parentHashedGameObj` and
  `AuthoredAppearanceSnapshot` for `AvatarPhysBonePlanner`,
  `AvatarConstraintPlanner`, `AvatarPhysBoneRuntime`, `AvatarConstraintRuntime`,
  and `AvatarBehaviorRuntime`.
- Constraint rest-offset preservation and `AvatarBehaviorRuntime` safety fixes:
  `Position`/`Rotation`/`Parent` constraints and `BoneConstraint` now preserve
  authored rest offsets via child proxy slots under the source bone and skip
  already-driven fields; `Breathing` blendshape weights now scale from 0–100 to
  0–1; `BoneConstraint` and `MoveTo` now map Unity `HumanBodyBones` through
  `ModularAvatarAttachmentInstaller.MapUnityHumanoidBone` instead of casting to
  `BodyNode`; and unwired runtime stubs (`Talking`, `VisemeBindings`,
  `WorldConstraint`, `WorldFixedObject`, `Blinking`, `VisibleInFirstPerson`) now
  emit warnings instead of attaching null-sourced drivers or reparenting parts
  off the avatar.

## Log review of the `9BF7F9D4` live session (2026-12-01 18:13)

Owner: PhysBone motion is much better (not yet judged final). The session imported
Yumeka, Arcturus, Millial and S1N. S1N now reaches Create Avatar enabled with 23/23
operations and 0 plan errors; the earlier 24 idle-clip errors are gone.

Yumeka toggles were still disabled, with no log line. Root cause: the prefab and
scene import tasks captured `AuthoredAppearanceSnapshot` only for avatars with
VRCFury components. Without it the FX animation scope has no hierarchy for
stripped model objects and reports `SOURCE_GRAPH_INCOMPLETE` errors (reproduced
offline on Yumeka's prefab: 23 stripped Transforms plus the stripped root's
active state), so the FX build returned unbound silently. The capture now also
runs for avatars with a custom FX controller (`RequiresAuthoredSnapshot`), and a
skipped FX build or a missing controller now logs its first blocking diagnostic.
With a snapshot present, initial-appearance writes for these avatars get the same
source-slot cross-check VRCFury avatars already had.

S1N reported `BLENDSHAPE_MANAGED_REFERENCES_INVALID` for a valid VRCFury
FullController (component 9223372036854775611 is a composer-allocated ID for an
expanded nested prefab, not an overflow). `BlendshapeInitialAppearance` kept its
own managed-reference walk that rejected `rid: 0` as null; Unity's null markers
are -1/-2. It now uses the shared `VrcFuryManagedReferenceGraph`, so a
BlendShapeLink stored at `rid: 0` is no longer dropped.

Open, not fixed: 77 prefab overrides targeting model objects did not match any
importer fileID ("does not match any in the list of hashes"): 58 in
`Avatar GoBone.unity` against `GoBone_Coat.fbx` (12 objects with
`m_LocalScale = 0`, the usual way to hide parts) and 17 in `S1N.unity` against
`S1N.fbx` (renderer `m_Materials` swaps and bounds). Both models have an empty
`internalIDToNameTable`, so Unity derived the IDs from object paths. A brute-force
of depth 1-2 node paths from the FBX node names matched none, and some targets
are Transforms, which the importer already hashes by full path, so the importer's
node hierarchy differs from Unity's for these models. Skinned renderers are also
hashed as `//RootNode/root/<name>` regardless of depth
(`FileImportTaskScene.cs:215`, `:269`), unlike GameObjects. Next step: parse the
FBX node hierarchy and compare it with the imported slot paths.



Owner live test of `8D3F4617` with Yumeka 1.0.4: textures and materials pass a
first look; every Expressions Menu toggle was disabled; PhysBone motion felt
wrong. Both had concrete root causes.

Toggles: `PreparedImportItem` built the VRChat menu with an always-empty binding
map, because nothing compiled the descriptor's FX Animator controller. The new
engine-free `VrcFxLayerCompiler` reads the FX controller VRChat actually uses
(`customizeAnimationLayers: 1` and the FX entry with `isDefault: 0`). It compiles
two layer shapes exactly: a two-state toggle whose transitions are complements on
one expression parameter (bool If/IfNot, int Equals/NotEqual), and an Any State
selector with one exact int value per state. States must use Write Defaults on,
no behaviours, no sub-machines and constant clips. Rules use the existing
wardrobe graph: each animated state writes its clip values while its condition
holds, the last active layer wins a shared property, and otherwise the authored
baseline applies. That inactive empty states write nothing is a modeling choice
taken from the source (HeartEye/KirakiraEye and DeadEye/WhiteEye zero each
other's shapes); confirm against VRChat behavior in the live test. Layers driven
by VRChat runtime inputs (gestures, visemes), motion-time sliders (radial
puppets) and other shapes are reported and skipped. `VrcFxRuntime` builds one
`ValueField` per controlled expression parameter at its expression default, a
`ValueEqualityDriver` per rule condition and a `BooleanValueDriver` chain per
property (each later rule drives the earlier rule's output through `FalseValue`).
Bool menu toggles use `ButtonToggle`; int toggles use `ButtonValueCycle<int>`
with values `[v, 0]`, which the decompiled engine code shows behaves like
VRChat's int toggle. Both component contracts were read from the 2026.11.30
FrooxEngine metadata and decompiled source, not run.

A second root cause blocked every object toggle: Unity stores `m_IsActive` keys as
stepped curves (`inSlope/outSlope: Infinity`, tangent mode 103), and the static
clip parser rejected any nonzero or infinite tangent. A single key, or equal keys
with flat or stepped tangents, is constant; finite nonzero tangents between keys
and NaN still reject. This also affects VRCFury toggles that switch objects.

Exploratory replay on the real Yumeka controller, parameters and clips (scratch
probe with synthetic path resolution and baselines, not native renderers): 21 FX
layers compile into 46 rules over 40 properties; 22 of 23 menu controls bind;
Breasts_Size (radial) stays disabled; gesture and lipsync layers are skipped.

PhysBones: `AvatarPhysBoneRuntime` wrote PhysBone 0-1 values directly into
`DynamicBoneChain`, whose decompiled 2026.11.30 simulation uses Elasticity as
spring acceleration (default 100), Damping as velocity damping (default 5),
Inertia as the share of root motion children copy, Stiffness as a maximum
deviation of `2*L*(1-Stiffness)` from rest, and Gravity in m/s^2. The old mapping
gave Elasticity 0.1-0.7, Damping below 1, inverted Immobile (Inertia = 1 -
immobile) and ignored angle limits. `PhysBoneTuning` now maps pull to Elasticity
`500*pull` (pull 0.2 = Resonite default 100), spring to a damping ratio from 0.9
(spring 0) to 0.1 (spring 1), Immobile to Inertia directly, an angle limit to
Stiffness `1 - sin(maxAngle/2)` (exact for a cone), and Gravity to
`gravity*(1-falloff)*Elasticity*averageBoneLength` (about one radian of sag at
gravity 1). The damping-ratio and gravity anchors are calibrated approximations
for live tuning. Hinge/polar limits become cones and per-bone curves are not
applied; both are reported per chain. On Yumeka's 56 chains: 35 have curves, 23
use hinge/polar limits.



Closes the 2026-11-20 audit findings #50, #51, #52, #53 and #97 in the planners.
VRChat constraint types are now chosen from the constraint assembly script
fileID (Unity's MD4 class hash, checked against the three IDs already verified
in code). The old check read the type from `m_EditorClassIdentifier`, which is
empty in real packages, so real VRC constraints never received a type. A package
scan of 105 local packages found VRCHeadChop with script fileID `-1888410255`
and an empty class identifier, so the old name match also never compiled a real
HeadChop. Modular Avatar MoveTo, World Fixed, World Scale and PB Blocker require
GUID plus the MonoScript fileID 11500000; name text no longer enables them.
Unknown constraint script IDs warn and unreadable ones are errors.

PhysBone, PhysBone collider and constraint numeric fields go through one reader:
an absent field keeps its Unity default, a present unreadable or non-finite
value rejects that component with a `MALFORMED_NUMBER` error. The MA wardrobe
reports VRCFury managed-reference diagnostics instead of a catch-all returning
false. Unknown test-runner arguments now print usage and exit 2.

Evidence from the newest loaded-build log (2026-11-21, build `89B37964`): 4,624
prefab overrides of `m_Bones.Array.data[N]` on model-backed skinned renderers
fail with "No compatible object reference", plus `m_RootBone`, `m_ProbeAnchor`
and `m_DirtyAABB` overrides. Model renderers reached through an FBX prefab
instance never rebind bones from overrides, so a scene that retargets a model
mesh to other bones keeps the model's own bones. The fix needs engine-side bone
rebinding and a package that reproduces it; the local scan found only Shinano,
whose 930 bone overrides all set null. Not fixed; recorded as open work.


The newest retained native gate file from installed `5DE646C0` confirms the graph
repair executed for S1N: 729 objects, 140 Transform identities, native Ready and
23/23 successful operations. The former 42 inherited-data errors are gone. The
next blocker is 24 static-clip binding errors from the real wing/tail idle clips.
The earlier exploratory replay omitted the production clip resolver, so it never
exercised those dependencies. Its zero-error result was not representative of the
native compiler boundary.

The next local batch validates transform-only runtime Toggle motion separately
without writing bone poses. Required build/upload poses, mixed bindings and
malformed evidence remain blocking. Exact-input local replay capsules capture the
production resolver dependencies and native-derived context before writes; a
missing dependency cannot silently become a resolver-free warning. Source audits
of both actual idle clips classify runtime playback with zero static curves.
Playback is unimplemented, no coverage is promoted, and native capture/creation
remain unverified. Current automated validation and install status are maintained
in WORKING_STATE.md. This batch was installed at the user's request on 2026-10-26
with Resonite and renderers closed. Test and Build were rerun: 1471/1471 passed,
0 errors and 79 warnings. All four installed hashes verified; DLL SHA-256:
`DF35C43D82136AF79EA0644F990E530700E55837BC9E251B3ED3E13D484A527D`.
Evidence: scratch/clip-replay-install.log and its adjacent test/build logs.
No process was stopped automatically. This supersedes installed 5DE646C0 and is
ready for live test after restart, not evidence of native creation or appearance.

Follow-up local gate evidence confirms the installed `F60EDE91` diagnostic build
recorded the exact user item despite an unflushed engine log: native Ready,
23/23 operations and the same 42 inherited model-graph/state errors. Native
diagnostic file generation is verified; avatar creation remains unsuccessful in
that checkpoint.

The integrated local repair captures immutable, instance-scoped hierarchy and active
state after source reconstruction/overrides and before conversion reparenting.
VRCFury initial appearance and wardrobe now consume that graph, including exact
aliases and private IDs for unaliased ancestors. Model-import scaffolds are
excluded by recorded identity, not names; authored inactive state is retained.
Repeated model Transform aliases can no longer borrow another instance's owner.
Malformed or contradictory source fields and missing evidence still reject;
the Create Avatar gate is unchanged. See IMPORT_ACTION_DIAGNOSTICS.md for the
snapshot boundary, regressions and remaining native acceptance. This repair is
not live-verified and does not promote component coverage. The final local batch
passes 1442/1442 regressions, builds with 0 errors and 77 warnings, and passes
all three embedded UI bundle audits. The Release DLL SHA-256 is
`5DE646C09DBCD26C9689CF6E9FEDE31A4A5A98F314CC06ED62447A6B2CAC3E40`.
The user subsequently requested installation on 2026-10-26. With Resonite and
renderers closed, Test and Build were rerun (1442/1442, 0 errors, 77 warnings),
and scripts/Install-Mod.ps1 verified all four installed file hashes. Evidence is
scratch/model-graph-install.log and the adjacent install test/build logs. No
process was stopped automatically. This supersedes installed F60 and is ready
for live test after a full restart; native capture, creation and appearance are
not yet verified. Explicit stripped parent references now require a Transform or
RectTransform with local ownership, and graph proof survives diagnostic warning
saturation independently of the sampled detail limit.

The later flushed log confirms `C282CA97` and the exact user-named S1N item.
Its rig is Ready, all 23 operations succeeded and no source objects failed, but
42 plan errors arise from stripped model aliases lacking inherited owner/parent
and active-state metadata. The broken root chain also hides most child VRCFury
controls from evaluation. This is not repaired by suppressing errors or merely
enabling Create Avatar. The new source codes distinguish incomplete inherited
evidence from malformed explicit fields, without changing the gate.

The actual main-button predicate now exposes reason codes. Distinct item/gate
observations immediately save separate local-only evidence with loaded DLL hash,
exact source context/messages, severity totals, error-first samples and operation
states. Shareable reports retain validated build identity, anonymous aliases,
severity/code details and actual button blockers without raw local context.
Storage bounds, privacy, native-only blockers, warning saturation and unchanged
policy behavior have reproducing regressions. See
[action-gate evidence and next repair](IMPORT_ACTION_DIAGNOSTICS.md).

The earlier retained composed-source probe without a hierarchy reproduces 41 source-graph errors and
one source-state error, with zero authorized writes. It supplies no native
renderer/material context and is not complete appearance validation. Faithful
instance-scoped model-graph resolution is now implemented as described above;
its native execution and the newly reachable controls remain unverified.
No component coverage is promoted and no live resolution of the grey button is
claimed. Latest automated and installed checkpoint state is in WORKING_STATE.md.

The corrected 2026-10-26 exploratory composed-S1N replay resolves 77 GameObject
and 41 Transform aliases across the two included model GUIDs. With 630 projected
model objects and the explicit active/name overrides, the current pure evaluator
returns 0 errors, 198 warnings and one graph-resolved Info. This is not native
graph capture or acceptance: active defaults and absent external context are
assumptions, renderers and a clip resolver are absent, and no writes execute.
The newly reachable warnings and exact limits are in IMPORT_ACTION_DIAGNOSTICS.md.
The production adapter samples native state and supplies the clip resolver.

The requested diagnostic checkpoint was installed on 2026-10-26 with Resonite
and its renderers closed. `scripts/Install-Mod.ps1` verified all four copied files
against their source/build hashes. Built/installed DLL SHA-256:
`F60EDE91DE95D0A02C6FEBDCBF94228F91F000530557D65D87490BA5146A9813`.
This supersedes `C282CA97`; local evidence is scratch/action-gate-install.log.
Test and Build were rerun: 1410/1410 passed, 0 errors and 77 warnings; the rebuilt
DLL still matched the installed hash at that checkpoint. The later independent
gate file verifies diagnostic execution, but this installation does not repair the inherited
model graph or the grey Create Avatar.

## Serialized skin reconstruction (2026-10-26)

The local batch now reconstructs bounded version-11 inline serialized skins with
explicit one-to-four influences, bind poses and sparse single-frame blend shapes.
Targets use exact ordered renderer bone references, not names or optional hashes.
Native MeshX construction preserves indices/submeshes, normalizes and sorts near-unit
weights without trimming positive influences, and pads indexed material slots.
Multi-frame and non-100-percent shapes reject before native construction instead
of being flattened: installed native evaluation does not faithfully support them.
Missing weighted targets and unsupported layouts still reject;
the static path cannot substitute for deformation. A separate sanitized decoder
rejection reason distinguishes this failure from missing FBX sources.

See [serialized mesh evidence](UNITY_SERIALIZED_MESHES.md) and the new repeatable
native asset audit command in AGENTS.md. Five retained meshes plus the synthetic
single-frame fixture passed native Plain/LZ4 encode/decode checks, including all
geometry channels, bindings and frames. This is offline public API evidence, not
native renderer loading, deformation, appearance or user acceptance. Implicit
rigid weights and populated variable-count storage remain unsupported. The
earlier scene/scale repairs remain integrated; no component coverage is promoted.

Automated checkpoint: 1398/1398 regressions passed; Release build has 0 errors and
77 warnings. The integrated scene/scale/skin checkpoint was installed with Resonite
closed; all four copied files passed hash verification. Built/installed DLL:
`C282CA97959A3940993A956901C43D269A74451FE845B89203268F93ADD3BA70`.
It is ready for live test, not live-verified or approved. Keep the
existing single consolidated checklist rather than requesting per-fix imports.

## Scene composition and bounded scale repair (2026-10-26)

Later retained reports distinguish a ready rig blocked by unresolved hierarchy
from a separate package's missing rig. Scene imports now share the existing
prefab composer, feed composed evidence through conversion and initial appearance,
and preserve missing-source provenance and exact-root ownership safeguards.
The retained S1N source composes into 577 documents with two remaining included
model references; its 23-operation plan has no errors after implementing the
version-7 recursive, automatic, nonquantized root scale ratio. Optional feature
warnings remain. No gate is bypassed and no component coverage is promoted.

See [scene composition and scale evidence](SCENE_PREFAB_COMPOSITION.md) for the
primary upstream implementation, regressions, bounded policy and native gaps.
Local item/report/gate correlation is also added. A later retained report now
captures the original native material mapper exception at the Materials phase;
the underlying failure and other composition failures remain unresolved. The
new bounded serialized skin path is described above, not live-verified. The
subsequently flushed engine log confirms that
the installed `D408B1B6` checkpoint was loaded, not the new composition/scale batch.

Automated checkpoint: 1337/1337 regressions passed; Release build has 0 errors
and 77 warnings. This batch is not installed or live-verified. The installed
checkpoint remains `D408B1B6` below. Retain the single consolidated live checklist.

## Earlier live imports and diagnostics (2026-10-26)

The flushed session confirms the installed `1B19FE57` checkpoint ran; it does
not confirm appearance or usable behavior. The retained evidence contains 20
reports and one engine log, not all historical imports. Of 146 unavailable
skin-template warnings, 145 reference included serialized Mesh assets in the
retained cache. Serialized skin reconstruction is the principal observed gap,
not proof of missing FBX dependencies. Composite-prefab hierarchy failures and
a native material callback exception also remain unresolved.

The local diagnostics batch separates typed hierarchy/source reasons, preserves
failure-group totals beyond sampled details, correlates reports in local logs
without exporting session identity, and captures native mapper faults per model.
See [import diagnostics](IMPORT_DIAGNOSTICS.md) for source/test evidence and
uncertainty. A later interruption cannot be attributed to an earlier callback
exception by timing alone. No fallback material or arbitrary hierarchy target
is introduced. No coverage credit is added.

Automated checkpoint: 1315/1315 regressions passed; Release build has 0 errors
and 77 warnings. At the user's subsequent installation request, the installer
verified all four copied files with Resonite closed. Installed DLL SHA-256:
`D408B1B6189A7C38861821BB80DF6B33527B74E334D57B2640903AFD9B3F4262`.
No process was stopped automatically. Native attribution, appearance and
behavior remain unverified; retain
the existing consolidated live acceptance checklist rather than per-fix probes.

## Coverage validation follow-up (2026-10-25)

The checked-in coverage report comparison is read-only. Previously the test
rewrote the report from the catalog before comparing it, hiding stale reports.
Coverage regeneration is an explicit authoring step, not a test side effect:
run `dotnet run --project Tests/Importer.RegressionTests.csproj -c Release -- --component-coverage docs/AVATAR_COMPONENT_COVERAGE.json`
and save its output to `docs/AVATAR_COMPONENT_COVERAGE.md` when intentionally
updating the catalog. Review both files together before running regressions.

A deliberate report-title mutation fails the comparison (1161/1162 tests pass)
without rewriting the mutated file. The probe is removed afterward. This checks
report freshness only; it does not certify any avatar behavior in Resonite.

The real mod build also exposed an unterminated wardrobe diagnostic string,
an inconsistent behavior-runtime accessibility declaration, and nonexistent
generic `Wiggler` components. The breathing adapter now uses native
`TimeSineDriver` and `Float3Driver` components. Angular speed preserves the
planned period, bone expansion preserves authored nonuniform scale, and
already-driven or linked scale fields are left untouched. Native behavior
still requires a live import after installing and fully restarting Resonite.

Validation for this follow-up: 1163/1163 Release regressions pass; the required
non-incremental mod build reports 0 errors and 77 warnings. All three embedded
UI bundle audits pass. After Resonite was closed, the installer retry succeeded
and verified all copied files. Installed DLL SHA-256:
`E10A34A6A3522FA925D86887339862DE5FB5D5A6F9D727552ACF7B8101FAAC6C`.
This installation is confirmed, but no live import has been verified.

## Action semantic audit (2026-10-25)

The local `ScaleAction` and `WorldDropAction` branches emitted only
`m_IsActive` bindings. They neither scale transforms nor implement world-space
drop/reset. Removed those substitutes: the existing unsupported-action diagnostic
now blocks wardrobe runtime construction instead of silently changing visibility.
This does not implement either action or remove them from the conversion scope.

Regressions cover ordinary, avatar-root and unresolved targets, no emitted
bindings, no shared runtime state, and rejection alongside supported controls.
The old assertions that credited visibility as scale/drop behavior are replaced
with these semantic rejection checks; the separate FxFloatAction assertion stays.
The coverage catalog marks both actions missing with no runtime credit, and a
regression pins that boundary. Action coverage is now 8/19 (42.1%); combined
VRCFury coverage is 29/87 (33.3%). All denominators stay unchanged. Other coverage
counts are not certified by this focused correction.

Remaining audit findings in `VrcFuryWardrobeCompiler.cs` require follow-up before
expanding support: MaterialPropertyAction and FxFloatAction use shape-effect
bindings; Modes emits separate Boolean controls without exclusive selection;
Puppet builds endpoints without authored stop/axis semantics; Toes targets a
synthetic `Toes_Curl` property on an owner/root rather than resolved toe bones.
These are unresolved semantic concerns, not verified native behavior. Their
existing adapters and coverage entries are unchanged in this focused increment.

The installed DLL hash above was rechecked during this audit. Resonite and its
renderer are running, so that earlier installation is preserved. It does not
contain this audit's action-rejection changes. Do not terminate the running
session or replace its DLL; installing the new build requires closing Resonite,
running `scripts/Install-Mod.ps1`, and fully restarting before the user live test.

Validation for this audit: 1171/1171 Release regressions pass; the required
non-incremental mod build reports 0 errors and 77 warnings; station, pre-import
and error-report embedded bundle audits pass; `git diff --check` passes.
Before explicit report regeneration, the stale-report assertion was the only
regression failure (1170/1171), confirming it still detects catalog/report drift.
The installer was attempted and refused because Resonite or its renderer is
running. Newly built DLL SHA-256:
`526CEFCE916F31C264B6B6BDD22E3FF261335524CC42BE299ADB07A89B8731AB`.
The installed DLL remains the earlier `E10A34A6...` build. No native startup,
import, wardrobe, breathing timing/scale, field-driver conflict, or remote-user
behavior has been verified. The build is ready for live test after installation
and a full restart, not a whole-avatar fidelity certification.

## Installation checkpoint after action audit (2026-10-25)

After the user authorized installation and Resonite was closed, the repository
installer succeeded and SHA-256-verified the mod, YAML dependency, license and
notices. The installed DLL now matches the action-audit build:
`526CEFCE916F31C264B6B6BDD22E3FF261335524CC42BE299ADB07A89B8731AB`.
This supersedes the earlier installation-blocked checkpoint, not its historical
validation results. The subsequent live-session findings are recorded below;
successful loading or attempted imports do not establish whole-avatar fidelity.

## Live import triage (2026-10-25)

The user attempted several imports in the fresh 10:53:02 session. Its loader log
confirms the installed `526CEFCE` build above, rather than the earlier breathing
build. Reports and extracted source assets distinguish these failure classes:

- A skinned renderer rejects absent authored bones even though the corresponding
  source FBX clusters have no vertex influences. The local fix reads all four
  native influence slots per vertex through public `MeshX.RawBoneBindings` and
  `BoneBinding.GetBinding`. Only proven zero-influence missing bones retain null
  slots at their original indices; bind poses and mesh indices remain unchanged.
  Weighted, unknown, malformed and ambiguous bindings remain rejected.
- Static renderers reference Unity's built-in resource mesh `10209`, unsupported
  by the previous cube-only implementation. Local plane reconstruction and
  strict identity/classification regressions now pass. This is an
  implementation gap, not a missing external dependency; native appearance and
  texture orientation still require a fresh live comparison.
- An unpacked avatar's bone attachment cannot select its main Head when clothing
  contains another Head. The local fix uses the exact descriptor-root Animator
  avatar reference and model skeleton provenance before structural conversion.
  Exact root-relative paths reject foreign, missing, duplicate, cyclic or
  ambiguous references without borrowing clothing bones or creating a rig early.
- One requested charm submesh is absent from the supplied model's 22 meshes.
  Preserve the owner and report the missing renderer; the matching source model
  revision or a repaired source reference is required, not a substitute mesh.
- Included nested prefab sources remain unsupported expansion, not missing
  dependencies. VRCFury automatic armature linking and unsupported scale options
  remain explicit limitations. Their diagnostics must not be hidden to pass.
- A separate model import was interrupted during native Nodes processing. The
  completion safeguard reports interruption but does not identify its cause;
  this remains unresolved rather than being attributed to a missing dependency.

These logs establish failure reproduction, not successful wardrobe controls,
breathing timing, preservation of nonuniform bone scale, existing-driver
coexistence, owner/observer agreement, or whole-avatar visual fidelity. No world
objects were changed during this offline triage. All changes remain local.

### Follow-up validation and installation gate

- Release regressions: **1234/1234 passed**, including 30 authored-target cases,
  unused-bone strictness/alignment cases and built-in plane geometry/identity cases.
- Non-incremental Release mod build: **0 errors, 77 warnings**.
- Release DLL UI bundle audit: station, pre-import and error-report passed.
- Documentation tests: **88 passed**; `python docs-site/build.py --local` passed.
- `git diff --check` passed (line-ending notices only).
- Validated build SHA-256:
  `C55310B636FEB75AC55C60C171FEB235686CA79F75371D4BE1661936FBC00CBB`.
- The guarded installer was attempted, but refused while Resonite or its renderer
  was running. No files were copied. The installed build remains `526CEFCE`.
  Close Resonite completely, install, then restart for another live test.

The user subsequently confirmed Resonite was closed. The installer retry
succeeded and verified all four copied files against their build/source hashes.
The installed DLL now matches the validated `C55310B6` build above, superseding
the blocked attempt and the previous `526CEFCE` installation. A fresh startup
and repeat imports are still required; this build has no live-test approval.

Implementation evidence: `SkinBoneMapping.cs`, `SkinnedMeshRenderer.cs`,
`AuthoredHumanoidTargets.cs`, `AvatarBuildPlanExecutor.cs`, `ModelMetaParser.cs`,
`UnitySerializedMesh.cs`; regressions in `NativeSkinBindingTests.cs`,
`AuthoredHumanoidTargetsTests.cs` and `UnitySerializedMeshTests.cs`. Native public
API compilation and null-bone handling evidence do not certify deformation.
The new build has not been live-tested or approved; missing source geometry,
nested expansion, armature/scale limitations and interruption cause remain open.

## Second live import batch (2026-10-25)

The fresh 11:26:34 session loader confirms the installed `C55310B6` build above.
Its raw log identifies ten extracted/reused package cache identities: four also
occur in the prior 10:53:02 session and six do not. The twenty retained failure
reports cover only four package inventories; they are not a count of attempted
packages or a success denominator. Their source-failure lists can include other
results in the same import session.

The earlier unused-bone fixture and unpacked authored-Animator target fixture
were not repeated. Absence of their old errors in this different batch does not
validate either fix. The built-in plane reaches activation, but a plane material
reports a duplicate YAML key; neither texture fidelity nor appearance is proved.
Four built-in identity failures now name `10207`, not the implemented `10209`.
This is another unsupported built-in identity, not a missing external asset.

Remaining observed failures include prefab override targets/parent transforms
that cannot resolve, two YAML deserialization failures, unresolved attachment
targets, and the already disclosed VRCFury scale/automatic-link limitations.
The standalone light-helper HeadProxy failures are not sufficient evidence of a
regression in the unpacked whole-avatar target fix. One package import reports
that no prefab or scene could be reconstructed. No new code or live-world changes
were made in this comparison, and no whole-avatar success is claimed.

Keep the two original targeted fixtures in the consolidated live acceptance
checklist before accepting those fixes. Their absence from this batch does not
block further implementation. Preserve the new batch as separate diagnostic
evidence rather than assuming it exercises the same assets or suppressing its
remaining failures.

## Batched development workflow (2026-10-25)

The user explicitly requested fewer manual test/restart cycles. Continue through
the known failure backlog autonomously in coherent batches: diagnose from existing
logs/source fixtures, implement faithful fixes, add regressions, and run Test +
Build plus applicable audits. A small code change is not a mandatory user live-test
gate. Do not repeatedly reinstall or ask the user to retry individual fixtures
while other independently actionable failures remain.

Install a validated integrated build at a meaningful checkpoint, only while
Resonite is closed. Consolidate appearance, rigging, attachment, controls,
breathing, scale/driver-conflict and lifecycle checks into a final live acceptance
pass, followed by a grouped adjustment round if needed. Keep unverified native
semantics explicit; neither automated tests nor absence of an error establishes
whole-avatar fidelity. Request an earlier narrow runtime probe only if unavailable
evidence genuinely prevents safe progress, not as the default development loop.

## Offline reconstruction repair batch (2026-10-25)

The failed delegated attempts produced no usable implementation. Work continued
locally without another manual import gate. This checkpoint addresses source
reconstruction; it does not establish complete avatar compatibility or add
component coverage credit.

### Implemented and reproduced

- Replaced procedural built-in geometry with six exact Unity 2022.3.22f1
  primitive captures: cube, cylinder, sphere, capsule, plane and quad. Full raw
  payload hashes, topology/channel counts, corruption rejection and independent
  import arrays are pinned. The observed sphere identity `10207` now resolves.
  Capturing the actual plane also corrected the previous reversed UV orientation
  and tangent frame. Small editor float deviations are retained; analytic tests
  allow those deviations while full-data fingerprints remain exact. See
  `UNITY_BUILTIN_MESHES.md` for capture provenance and format.
- Typed reference dictionaries previously rejected negative Unity fileIDs even
  though document anchors already retained their unsigned bitwise identities.
  Added a read-only YAML converter restricted to reference dictionaries and
  signed `fileID` values. Other unsigned data retains its previous validation.
  Regressions reproduce the old deserializer failure, preserve cross-object
  identity, exercise signed/unsigned boundaries, and reject overflow, malformed
  values, duplicate keys and nested values. The actual TPS source prefab that
  previously failed now parses into 24 objects in an offline runtime-parser
  replay; no engine object is instantiated by that probe.
- Reproduced the plane material failure in its actual included sensor material,
  rather than the unrelated light-handle material. The source contains Unity's
  sole empty `stringTagMap` entry (`    : `), which YamlDotNet rejects. Normalize
  only that exact, otherwise-empty mapping in memory. The same source now parses;
  LF/CRLF and property-preservation regressions pass. Duplicate tags and ambiguous
  empty mappings remain rejected. This repairs parsing, not the sensor shader's
  executable behavior or native visual equivalence.

### Automated evidence and remaining blockers

- Release regressions: **1263/1263 passed**.
- Non-incremental Release mod build: **0 errors, 77 warnings**.
- Release DLL UI bundle audit: station, pre-import and error-report passed.
- Documentation tests: **88 passed**; local English/Japanese docs build passed.
- Offline parsing with the rebuilt mod's actual YAML wrappers: **541 of 542**
  cached prefab/scene files parsed. The remaining source is a binary Unity scene
  identifying Unity 5.6.3p1, not text YAML. No binary scene decoder is implemented.
  These files span the retained cache, not just the latest ten-package session.
  Parsing is not prefab composition, native reconstruction, or live acceptance.
- The large serialized-skin failure group is **included mesh `.asset` data**, not
  a missing FBX dependency. One examined mesh is serializedVersion 11 with an
  exact renderer mesh reference. The current generated-scene path is static-only;
  faithful bind poses, bone influences, blend shapes and index correspondence
  must be implemented together before these skin assets can render correctly.
- The GoGoLoco variant's failing override points to a component absent from the
  included source prefab; another override points to its current constraint.
  No component is guessed or substituted, and strict rejection is retained.
- The observed scene parent alias refers to a prefab GUID not present in that
  extracted package's metadata. It cannot provide a parent slot. This specific
  missing-source case is separate from included nested-source expansion gaps.
- Previously recorded controller/composition, scale-link, attachment, missing
  charm geometry and native lifecycle/appearance gaps remain open. No new live
  success or user approval is inferred from this offline batch.

The consolidated live checklist remains unchanged: original unused-bone and
authored-target fixtures, whole-avatar appearance/deformation, wardrobe controls,
breathing timing, authored nonuniform scale and existing field drivers, plus
owner/observer, reset and re-equip behavior. Do not request individual restarts
for each fix while the independent backlog is still actionable.

### Integrated installation checkpoint

With Resonite and its renderer closed, `scripts/Install-Mod.ps1` succeeded and
verified all four copied files. Installed Release DLL SHA-256:
`E6F3522DBECD0E555653F43AFFC9321D50043139A00E4F161B57122AACAD0EF5`.
This supersedes `C55310B6` as the installed build. `git diff --check` passed.
The local docs preview was rebuilt without changing the released-source baseline
or assigning new component coverage credit. Changes remain uncommitted on the
existing branch, with prior local edits preserved. No Resonite process was
stopped, world modified, commit created, branch created, push made or PR opened.
Ready for live test as an integrated engineering checkpoint only; no new live
success is claimed, and no per-fix manual test is requested.

## Serialized mesh structural validation (2026-10-26)

The static decoder now distinguishes absent optional metadata from malformed
present YAML, rejects orphan blend-shape weights and overlapping attributes,
bounds stream arithmetic before narrowing, and rejects incomplete index elements.
Seventeen regressions reproduced the preceding silent-acceptance/overflow paths;
three further regressions preserve empty optional metadata and sparse unpadded
streams and check partial 32-bit indices. See
[serialized mesh evidence](UNITY_SERIALIZED_MESHES.md) for exact scope and
reproduction, and [working state](WORKING_STATE.md) for current validation.

This does not implement serialized skinning or certify native appearance. The
included-skinned-asset dependency remains open. No coverage promotion, new
installation, live success, or per-fix manual import gate is implied by that
automated checkpoint alone.

### User-requested installation (2026-10-26)

`scripts/Install-Mod.ps1` succeeded and verified the mod DLL, YamlDotNet, license,
and third-party notices against their build/source hashes. Installed DLL SHA-256:
`1B19FE57F848CFA9EF2A76620C613123425F67A8EB5AA23F26B116E0D9635CF9`.
This supersedes the earlier installed build and includes the structural decoder
repair. No process was stopped automatically. Ready for live test after a full
Resonite restart; no user-confirmed live result or shipping approval is recorded.

## Acceptance contract


Reconstruct the built/avatar-upload outcome of plain VRChat SDK, Modular Avatar,
VRCFury, and their combinations for avatars, clothing, and combined packages.
Wardrobe is one acceptance fixture, not the project boundary. Every component
card remains a target unless its literal platform function has an explicit,
substantiated exclusion. Useful editor/build-time output is still in scope.

The acceptance fixture must compare appearance, skeleton/viewpoint, expressions,
clothing/material/shape controls, face/voice behavior, animations, physics,
constraints, and lifecycle. It must also cover owner/observer behavior, reset,
saved reload, repeated import, cancellation, and missing/ambiguous dependencies.
A synthetic independent 30-toggle test is not this mixed-system fixture.

## Card evidence rules

- Use concrete type names in AVATAR_COMPONENT_COVERAGE.json as stable local keys.
  Preserve the public cards' own IDs and denominators when publishing updates.
- Parsing/indexing, pure semantic evaluation, native implementation, regression
  validation, live validation, and released support are distinct milestones.
- A functional subset remains partial. Uncompiled semantics stay visible.
- Public cards currently describe the released baseline. Do not promote local
  code into released support, or overwrite the maintainer's docs-site edits.
- The generated coverage report includes excluded concrete types in its
  denominator. Partial credit is not full-fidelity credit or avatar-success odds.

## Added or corrected locally

| Card/type key or dependency | Change | Evidence and limits |
| --- | --- | --- |
| VRCAvatarDescriptor | Parse exact lipSync, local renderer reference, and ordered 15 viseme names. After native avatar creation, replace only newly created heuristic viseme links with exact authored mode-3 mappings. Use native voice source assignment. Restore authored weights on abandoned heuristic targets. | AvatarVisemeSettings.cs, AvatarVisemeRuntime.cs, NativeAvatarCreation.cs; AvatarVisemeTests.cs. Partial. Empty channels are retained; duplicate destination shapes require a future multi-source adapter. Non-viseme driver conflicts, ambiguous descriptor/head ownership, missing shapes and foreign renderers reject before adapter mutation. Native fallback is retained with a diagnostic on failed preflight. |
| VRCExpressionParameters | AST parsing retains exact case-sensitive names, typed/default presence and saved/networkSynced flags. Shared catalog supports scoped aliases, atomic typed updates, and pure unsaved reset. | ExpressionMenuParser.cs, AvatarParameterState.cs; AvatarWardrobeStateTests.cs. Indexed/foundation only for SDK/MA. This does not implement persistence, owner/remote policy, MA parameter precedence or arbitrary Animator parameters. |
| VRCExpressionsMenu | Replace indentation guessing with AST control parsing. Preserve control order, exact parameter names, ordered puppet subparameters, label names and external menu/icon references. Ignore nested unrelated names/types. | ExpressionMenuParser.cs; ExpressionMenuStructureTests.cs. Still indexed, not functional Button/Puppet/base-Animator support. Unknown control types remain unknown; unsupported native controls stay disabled. |
| Shared reactive/animation dependency | Immutable property baselines, ordered last-active rules, typed comparisons, ancestor dependencies, cycle rejection and cancellation. Only explicit independent-toggle projections may use the existing native driver adapter. | AvatarWardrobeGraph.cs, AvatarParameterState.cs; AvatarWardrobeStateTests.cs. Not an MA reactive compiler, Animator state machine, blend-tree player or whole-avatar runtime. |
| VRCFury Toggle / BlendShapeAction / AnimationClipAction / MaterialAction | Snapshot renderer baselines after structural preparation but before initial-appearance adapters. Default-on conversion restores original shape and material slot values when turned off, not recapturing the already-applied on value. Added runtime `MaterialAction` compilation (v1 `renderer` and legacy v0 `obj`) and native `BooleanReferenceDriver<IAssetProvider<Material>>` binding on `MeshRenderer.Materials.GetElement(index)`. | UnityPrefabImportTask.cs, PreparedImportItem.cs, VrcFuryWardrobeCompiler.cs, AvatarWardrobeRuntime.cs; VrcFuryWardrobeTests.cs. Bounded independent runtime support only; shared slot arbitration pending. |
| ModularAvatarBlendshapeSync / VRCFury BlendShapeLink | Emit verified runtime blendshape link tuples `(SourceRendererId, SourceBlendshape, TargetRendererId, TargetBlendshape)` alongside initial weight evaluation, rejecting multi-source conflicts on the same destination shape. Wire native `ValueCopy<float>` (`WriteBack = false`) drivers under a dedicated `"Blendshape sync"` slot when `AvatarRoot` is present, with all-or-nothing preflight and transactional rollback if any field is missing, remap-curved, or already driven. | BlendshapeInitialAppearance.cs, BlendshapeInitialAppearanceAdapter.cs, PreparedImportItem.cs; BlendshapeInitialAppearanceTests.cs. Partial. Multi-source blendshape blending remains pending. |
| ModularAvatarParameters / ModularAvatarMenuInstaller / ModularAvatarMenuGroup / ModularAvatarMenuItem / ModularAvatarObjectToggle / ModularAvatarShapeChanger / ModularAvatarMaterialSetter | Compile independent Modular Avatar menu trees (`MenuInstaller`, `MenuItem` SubMenu/Toggle, `MenuGroup` `children`/`otherObjectChildren`), scoped `ModularAvatarParameters` remaps/defaults/internal parameters, and reactive components (`ObjectToggle`, `ShapeChanger` Set mode, `MaterialSetter` with `m_inverted` and baseline restoration) into `AvatarWardrobePlan` and drive via `AvatarWardrobeRuntime`. Fail closed on external menu assets, `MenuInstallTarget`, `ShapeChanger` Delete mode, radial/axis puppets, multi-control shared parameters, and conflicting property writers. | ModularAvatarWardrobeCompiler.cs, ModularAvatarInitialAppearance.cs, PreparedImportItem.cs, AvatarWardrobeRuntime.cs; ModularAvatarWardrobeTests.cs. Promotes 4 MA components (`ModularAvatarMenuGroup`, `ModularAvatarMenuInstaller`, `ModularAvatarMenuItem`, `ModularAvatarParameters`) to partial (MA 10/40 = 25.0%). |
| Native conversion lifecycle | Defer expression creation until the selected avatar has native AvatarRoot setup; an early raw-prefab call no longer consumes the one-time build opportunity. Reject toggle/submenu path collisions. | PreparedImportItem.cs, AvatarWardrobeRuntime.cs. Native lifecycle and re-equip behavior still need live validation. |
| Mixed-source safety | Scope VRCFury and MA wrappers to the actual avatar. Reject unresolved ownership, legacy Animation, unknown interacting MonoBehaviours and wrong script fileIDs instead of treating runtime context as absent. Equal action platform flags are unrestricted; differing flags remain unsupported target restrictions. | VrcFuryWardrobeCompiler.cs, ModularAvatarWardrobeCompiler.cs; VrcFuryWardrobeTests.cs, ModularAvatarWardrobeTests.cs. Rejection is not mixed-system conversion support. |
| MA MeshCutter, RemoveVertexColor, ReplaceObject, five VertexFilter components; VRCFury BlendshapeOptimizer, DeleteDuringUpload | Reclassify destructive build outcomes from excluded to missing. They remain conversion targets with isolated-copy/remapping requirements. | AVATAR_COMPONENT_COVERAGE.json; AvatarComponentCoverageTests.cs prevents treating them as technical exclusions. No new geometry or subtree deletion is executed. |

All implementation/test paths in this table are under UnityPackageImporter/Models
and Tests respectively. The coverage catalog stores the full paths.

## Next dependency order across all cards

1. **Shared authored state and composition:** SDK/MA/VRCF parameter declarations,
   scopes/remaps, menu source/install hierarchy, reactive ordering and provenance.
   Independent VRCFury and Modular Avatar toggle compilers exist; mixed SDK/MA/VRCF
   multi-writer parameter and property arbitration remains next.
2. **Animator semantics:** exact controller/motion references, layers/masks,
   transitions/interruption, blend trees, curve playback, write defaults and state
   behaviors. Compose MA MergeAnimator/MergeBlendTree and VRCF FullController into
   the same semantics instead of three independent conflicting driver systems.
3. **Avatar descriptor and face:** extend authored visemes to duplicate-target
   mixing, jaw modes, eye/blink settings, parameter-only signals, gesture/face
   ownership and tracking handoffs. Current native audio analysis is not promised
   to produce bit-identical VRChat viseme outputs.
4. **Native motion, physics and interaction:** Unity/VRC constraints, PhysBones,
   colliders/contacts, permissions/tags, transforms, scaling and world-lock intent.
   Test authority, reset/removal, remote observation and tracking recovery.
5. **Materials, meshes and build outcomes:** continuous material/shape behavior,
   shader-property mappings, bounds/probes, skin-aware changes, replacement/cuts,
   platform filtering and dependency remapping on isolated output copies.
6. **Remaining feature/action/wrapper cards:** compile against these dependencies;
   distinguish retired no-ops and editor UI from useful built output. Close each
   card with targeted tests, mixed-source fixtures and live evidence, not merely
   parser recognition.

This dependency order does not delete or reduce any card's requested behavior.
Every unimplemented catalog entry remains pending. Earlier waves may unlock
several frameworks, but that is not automatic support credit for those cards.

## Technical limits versus missing work

Literal VRChat services, upload/blueprint identity, social/safety/network protocols,
Unity/VRChat executable code and binary shader execution do not transfer as-is.
Native equivalents or explicit loss diagnostics are required for useful intent.
Editor UI with no built outcome and verified obsolete no-ops need no native UI.
Resonite's exclusive field ownership means duplicate viseme destinations need a
multi-source aggregator; it does not make that authored intent out of scope.

Unimplemented controllers, physics, menus, geometry operations, or parameter
composition are missing work, not proof of a technical impossibility. No arbitrary
editor callbacks, migrations or source-destructive operations are executed.

## Validation boundary

The current follow-up validation and installation checkpoints are recorded above;
AVATAR_CONVERSION_SCOPE.md also retains historical increment results.
Public-API compile checks and pure regression tests
cannot certify native FieldDrive lifecycle, voice source equip/dequip, face
tracking arbitration, remote synchronization or appearance in the real game.
Those require the installed mod, a full restart, and the user's live import.
