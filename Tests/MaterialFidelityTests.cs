using System.Globalization;
using UnityPackageImporter.Materials;
using UnityPackageImporter.Materials.Poiyomi;
using UnityPackageImporter.Models;

internal static class MaterialFidelityTests
{
    internal static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        void Near(float a, float b, float tol = 0.001f) =>
            check(float.IsFinite(a) && MathF.Abs(a - b) <= tol, $"Expected {b}, got {a}.");

        test("lilToon MainTextureBakePlan bakes HSVG hue shift, saturation, value, and gradation", () =>
        {
            var data = new UnityMaterialData();
            data.Textures["_MainTex"] = ("main", 1, 1, 0, 0);
            data.Colors["_MainTexHSVG"] = (0.3333333f, 1f, 0.5f, 1f);
            var plan = MainTextureBakePlan.CreateLilToon(data, "_MainTex");
            check(plan.NeedsBake && !plan.BakeBaseColor && plan.PreserveBaseOutputTransform, "Expected transform-preserving HSVG bake.");
            var shifted = plan.Evaluate(0.5f, 0.5f, (_, _, _) => (1f, 0f, 0f, 1f));
            check(shifted.g > shifted.r && shifted.g > 0.1f, $"Hue shift did not rotate red toward green: {shifted}.");

            var grad = new UnityMaterialData();
            grad.Textures["_MainTex"] = ("main", 1, 1, 0, 0);
            grad.Textures["_MainGradationTex"] = ("grad", 1, 1, 0, 0);
            grad.Numbers["_MainGradationStrength"] = 1f;
            var gradPlan = MainTextureBakePlan.CreateLilToon(grad, "_MainTex");
            check(gradPlan.NeedsBake, "Gradation requires main bake.");
            var mapped = gradPlan.Evaluate(0.5f, 0.5f, (guid, u, v) =>
                guid == "grad" ? (u, 0f, 1f - u, 1f) : (1f, 1f, 1f, 0.5f));
            Near(mapped.r, 1f); Near(mapped.b, 0f); Near(mapped.a, 0.5f);
        });

        test("lilToon MainTextureBakePlan composites 2nd/3rd layers with blend modes, masks, decal clamp, and alpha masks", () =>
        {
            var data = new UnityMaterialData();
            data.Textures["_MainTex"] = ("base", 1, 1, 0, 0);
            data.Colors["_Color"] = (0f, 0f, 1f, 1f);
            data.Numbers["_UseMain2ndTex"] = 1f;
            data.Textures["_Main2ndTex"] = ("ov2", 2f, 2f, -0.5f, -0.5f);
            data.Textures["_Main2ndBlendMask"] = ("mask2", 1, 1, 0, 0);
            data.Numbers["_Main2ndTexIsDecal"] = 1f;
            data.Numbers["_Main2ndTexBlendMode"] = 1f;
            data.Numbers["_UseMain3rdTex"] = 1f;
            data.Textures["_Main3rdTex"] = ("ov3", 1, 1, 0, 0);
            data.Numbers["_Main3rdTexBlendMode"] = 3f;
            data.Colors["_Main3rdTexColor"] = (0.5f, 0.5f, 0.5f, 1f);
            data.Numbers["_AlphaMaskMode"] = 2f;
            data.Textures["_AlphaMask"] = ("amask", 1, 1, 0, 0);
            data.Numbers["_AlphaMaskScale"] = 0.5f;
            data.Numbers["_AlphaMaskValue"] = 0.25f;

            var plan = MainTextureBakePlan.CreateLilToon(data, "_MainTex");
            check(plan.NeedsBake && plan.BakeBaseColor, "Overlay layers require baking base color before blending overlays.");
            check(plan.RequiredGuids.SequenceEqual(new[] { "base", "ov2", "mask2", "ov3", "amask" }), "Missing required bake dependencies.");

            var center = plan.Evaluate(0.5f, 0.5f, (guid, _, _) => guid switch
            {
                "base" => (1f, 1f, 1f, 1f),
                "ov2" => (0.5f, 0f, 0f, 1f),
                "mask2" => (1f, 1f, 1f, 1f),
                "ov3" => (1f, 1f, 1f, 1f),
                _ => (1f, 1f, 1f, 1f)
            });
            float halfSrgbAsLinear = ColorSpaceMath.SrgbToLinear(0.5f);
            Near(center.r, 0.5f * halfSrgbAsLinear);
            Near(center.b, 1f * halfSrgbAsLinear);
            Near(center.a, 0.75f);

            var corner = plan.Evaluate(0.1f, 0.1f, (guid, _, _) => guid switch
            {
                "base" => (1f, 1f, 1f, 1f),
                "ov2" => (1f, 0f, 0f, 1f),
                "mask2" => (1f, 1f, 1f, 1f),
                "ov3" => (1f, 1f, 1f, 1f),
                _ => (0f, 0f, 0f, 1f)
            });
            Near(corner.r, 0f);
            Near(corner.b, halfSrgbAsLinear);
            Near(corner.a, 0.25f);
        });

        test("lilToon MainTextureBakePlan covers all alpha mask modes and warns on animated scroll or non-UV0 layers", () =>
        {
            foreach (var (mode, expectedA) in new[] { (1, 0.25f), (2, 0.2f), (3, 1f), (4, 0.55f) })
            {
                var d = new UnityMaterialData();
                d.Textures["_MainTex"] = ("base", 1, 1, 0, 0);
                d.Numbers["_AlphaMaskMode"] = mode;
                d.Textures["_AlphaMask"] = ("am", 1, 1, 0, 0);
                var p = MainTextureBakePlan.CreateLilToon(d, "_MainTex");
                var px = p.Evaluate(0.5f, 0.5f, (g, _, _) => g == "am" ? (0.25f, 0, 0, 1) : (1, 1, 1, 0.8f));
                Near(px.a, expectedA);
            }

            var animated = new UnityMaterialData();
            animated.Numbers["_UseMain2ndTex"] = 1f;
            animated.Textures["_Main2ndTex"] = ("ov2", 1, 1, 0, 0);
            animated.Colors["_Main2ndTex_ScrollRotate"] = (0.1f, 0f, 0f, 0f);
            animated.Numbers["_UseMain3rdTex"] = 1f;
            animated.Textures["_Main3rdTex"] = ("ov3", 1, 1, 0, 0);
            animated.Numbers["_Main3rdTex_UVMode"] = 2f;
            var p2 = MainTextureBakePlan.CreateLilToon(animated, "_MainTex");
            check(p2.Warnings.Count == 2, "Expected animated scroll and cross-UV warnings.");
            check(p2.RequiredGuids.Contains("ov2") && !p2.RequiredGuids.Contains("ov3"), "Static frame kept; non-UV0 layer skipped.");
        });

        test("NormalMapBlendPlan blends lilToon and Poiyomi detail normals via RNM with masks and rejects mismatched UVs", () =>
        {
            var d = new UnityMaterialData();
            d.Numbers["_UseBumpMap"] = 1f; d.Textures["_BumpMap"] = ("n1", 1, 1, 0, 0);
            d.Numbers["_UseBump2ndMap"] = 1f; d.Textures["_Bump2ndMap"] = ("n2", 1, 1, 0, 0);
            d.Textures["_Bump2ndScaleMask"] = ("mask", 1, 1, 0, 0);
            var plan = NormalMapBlendPlan.CreateLilToon(d);
            check(plan.NeedsBake && plan.RequiredGuids.Count == 3, "Both normal maps and mask should trigger blend bake.");

            var flat = plan.Evaluate(0.5f, 0.5f, (_, _, _) => (0.5f, 0.5f, 1f, 1f));
            Near(flat.r, 0.5f); Near(flat.g, 0.5f); Near(flat.b, 1f);

            var maskedZero = plan.Evaluate(0.5f, 0.5f, (g, _, _) => g switch
            {
                "n1" => (0.75f, 0.5f, 0.933f, 1f),
                "n2" => (0.2f, 0.8f, 0.7f, 1f),
                _ => (0f, 0f, 0f, 1f)
            });
            check(maskedZero.r > 0.7f && MathF.Abs(maskedZero.g - 0.5f) < 0.02f, "Zero mask should preserve primary normal.");

            var poi = new UnityMaterialData();
            poi.Numbers["_DetailEnabled"] = 1f;
            poi.Textures["_DetailNormalMap"] = ("dn", 1, 1, 0, 0);
            poi.Numbers["_DetailNormalMapUV"] = 1f;
            var crossUv = NormalMapBlendPlan.CreatePoiyomiToon(poi);
            check(!crossUv.NeedsBake && crossUv.Warnings.Count == 1, "Cross-UV detail normal should warn and skip.");

            poi.Numbers["_DetailNormalMapUV"] = 0f;
            var validPoi = NormalMapBlendPlan.CreatePoiyomiToon(poi);
            check(validPoi.NeedsBake, "Same-UV Poiyomi detail normal should bake even without primary bump map.");
        });

        test("MultiEmissionPlan combines multiple lilToon and Poiyomi layers with accurate HDR normalization", () =>
        {
            var lil = new UnityMaterialData();
            lil.Numbers["_UseEmission"] = 1f;
            lil.Textures["_EmissionMap"] = ("e1", 1, 1, 0, 0);
            lil.Colors["_EmissionColor"] = (2f, 0f, 0f, 1f);
            lil.Numbers["_UseEmission2nd"] = 1f;
            lil.Textures["_Emission2ndMap"] = ("e2", 1, 1, 0, 0);
            lil.Colors["_Emission2ndColor"] = (4f, 2f, 0f, 1f);
            var lilPlan = MultiEmissionPlan.CreateLilToon(lil);
            check(lilPlan.HasEmission && lilPlan.RequiresBake, "Two-layer lilToon emission should bake.");
            Near(lilPlan.OutputHdrScale.r, 6f);
            Near(lilPlan.OutputHdrScale.g, 2f);
            var overlap = lilPlan.EvaluateNormalized(0.5f, 0.5f, (_, _, _) => (1f, 1f, 1f, 1f));
            Near(overlap.r, 1f); Near(overlap.g, 1f); Near(overlap.b, 0f);
            var firstOnly = lilPlan.EvaluateNormalized(0.5f, 0.5f, (g, _, _) => g == "e1" ? (1f, 1f, 1f, 1f) : (0f, 0f, 0f, 1f));
            Near(firstOnly.r * lilPlan.OutputHdrScale.r, 2f);

            var poi = new UnityMaterialData();
            poi.Numbers["_EnableEmission"] = 1f;
            poi.Textures["_EmissionMap"] = ("p0", 1, 1, 0, 0);
            poi.Colors["_EmissionColor"] = (1f, 1f, 1f, 1f);
            poi.Numbers["_EnableEmission1"] = 1f;
            poi.Textures["_EmissionMap1"] = ("p1", 1, 1, 0, 0);
            poi.Colors["_EmissionColor1"] = (0f, 3f, 0f, 1f);
            poi.Numbers["_EnableEmission2"] = 1f;
            poi.Numbers["_ScrollingEmission2"] = 1f;
            poi.Numbers["_EnableEmission3"] = 1f;
            poi.Textures["_EmissionMap3"] = ("p3", 1, 1, 0, 0);
            poi.Textures["_EmissionMask3"] = ("m3", 1, 1, 0, 0);
            poi.Numbers["_EmissionMask3Channel"] = 1f;
            poi.Numbers["_EmissionMask3Invert"] = 1f;
            poi.Colors["_EmissionColor3"] = (0f, 0f, 2f, 1f);

            var poiPlan = MultiEmissionPlan.CreatePoiyomi(poi, requireMainUv0: false);
            check(poiPlan.Layers.Count == 3 && poiPlan.Warnings.Count == 1, "Scrolling layer skipped with warning while static layers stay.");
            var eval = poiPlan.EvaluateNormalized(0.5f, 0.5f, (g, _, _) => g == "m3" ? (0f, 0.25f, 0f, 1f) : (1f, 1f, 1f, 1f));
            Near(eval.r * poiPlan.OutputHdrScale.r, 1f);
            Near(eval.g * poiPlan.OutputHdrScale.g, 4f);
            Near(eval.b * poiPlan.OutputHdrScale.b, 2.5f);
        });

        test("Poiyomi MainTextureBakePlan handles color adjust, toon detail, decals 0-3 rotation/tiling, and PBS parity", () =>
        {
            var satOnly = new UnityMaterialData();
            satOnly.Textures["_MainTex"] = ("base", 1, 1, 0, 0);
            satOnly.Numbers["_MainColorAdjustToggle"] = 1f;
            satOnly.Numbers["_Saturation"] = 0.4f;
            var toonSatOnly = MainTextureBakePlan.CreatePoiyomi(satOnly, pbs: false);
            check(!toonSatOnly.NeedsBake && !toonSatOnly.ColorAdjustBaked, "Saturation-only adjustment on toon keeps fast native XiexeToonMaterial slider.");
            var pbsSatOnly = MainTextureBakePlan.CreatePoiyomi(satOnly, pbs: true);
            check(pbsSatOnly.NeedsBake && pbsSatOnly.ColorAdjustBaked, "PBS path must bake Poiyomi saturation since PBS_Metallic lacks saturation slider.");

            var complex = new UnityMaterialData();
            complex.Textures["_MainTex"] = ("base", 1, 1, 0, 0);
            complex.Colors["_Color"] = (1f, 1f, 1f, 1f);
            complex.Numbers["_DetailEnabled"] = 1f;
            complex.Textures["_DetailTex"] = ("detail", 1, 1, 0, 0);
            complex.Textures["_DetailMask"] = ("dmask", 1, 1, 0, 0);
            complex.Numbers["_DecalEnabled"] = 1f;
            complex.Textures["_DecalTexture"] = ("decal", 1, 1, 0, 0);
            complex.Colors["_DecalPosition"] = (0.75f, 0.75f, 0f, 0f);
            complex.Colors["_DecalScale"] = (0.25f, 0.25f, 0f, 0f);
            complex.Numbers["_DecalRotation"] = 90f;
            complex.Numbers["_DecalBlendType"] = 0f;
            complex.Numbers["_DecalEnabled2"] = 1f;
            complex.Textures["_DecalTexture2"] = ("decal2", 1, 1, 0, 0);
            complex.Numbers["_DecalBlendType2"] = 6f;

            var toonPlan = MainTextureBakePlan.CreatePoiyomi(complex, pbs: false);
            check(toonPlan.NeedsBake && toonPlan.BakeBaseColor, "Detail + decal requires full main bake.");
            check(PoiyomiSettings.Warnings(complex, false).All(w => !w.Contains("not converted") && !w.Contains("not supported by the toon conversion")),
                "Obsolete Poiyomi warnings should be cleared.");

            var hitDecal = toonPlan.Evaluate(0.75f, 0.25f, (g, _, _) => g switch
            {
                "base" => (0.5f, 0.5f, 0.5f, 1f),
                "detail" => (0.5f, 0.5f, 0.5f, 1f),
                "dmask" => (1f, 1f, 1f, 1f),
                "decal" => (0f, 1f, 0f, 1f),
                "decal2" => (0.2f, 0f, 0f, 1f),
                _ => (1f, 1f, 1f, 1f)
            });
            Near(hitDecal.r, 0.2f); Near(hitDecal.g, 1f); Near(hitDecal.b, 0f);
        });

        test("lilToon Rim, Backlight, Reflection, MetallicGlossPack, ShadowTint Ramp, and MatCap helpers match expected rules", () =>
        {
            var data = new UnityMaterialData();
            data.Numbers["_UseRim"] = 1f;
            data.Colors["_RimColor"] = (0.2f, 0.4f, 0.8f, 0.5f);
            data.Numbers["_RimBlend"] = 0.5f;
            data.Numbers["_RimMainStrength"] = 0.6f;
            var rim = LilToonSettings.Rim(data);
            check(rim.Enabled && rim.Warning == null, "Rim mapping failed.");
            Near(rim.Intensity, 0.25f); Near(rim.AlbedoTint, 0.6f);

            var backOnly = new UnityMaterialData();
            backOnly.Numbers["_UseBacklight"] = 1f;
            var backRim = LilToonSettings.Rim(backOnly);
            check(backRim.Enabled && backRim.Warning != null, "Backlight approximation should emit a note.");

            data.Numbers["_UseReflection"] = 1f;
            data.Numbers["_Metallic"] = 0.8f;
            data.Numbers["_Smoothness"] = 0.6f;
            data.Textures["_MetallicMap"] = ("m", 1, 1, 0, 0);
            data.Textures["_SmoothnessTex"] = ("s", 1, 1, 0, 0);
            var refl = LilToonSettings.Reflection(data);
            Near(refl.Metallic, 0.8f); Near(refl.Glossiness, 0.6f); Near(refl.SpecularIntensity, 60f);

            var pack = MetallicGlossPackPlan.CreateLilToon(data);
            check(pack.NeedsPack && pack.RequiredGuids.SequenceEqual(new[] { "m", "s" }), "Metallic + smoothness maps should pack.");
            var packed = pack.Evaluate(0.5f, 0.5f, (g, _, _) => g == "m" ? (0.4f, 0, 0, 1) : (0.9f, 0, 0, 1));
            Near(packed.r, 0.4f); Near(packed.g, 0.9f); Near(packed.b, 1f); Near(packed.a, 1f);

            var rampData = new UnityMaterialData();
            rampData.Colors["_ShadowColor"] = (1f, 1f, 1f, 1f);
            rampData.Colors["_Shadow2ndColor"] = (0f, 0f, 0f, 0f);
            var tintedRamp = LilToonRamp.Sample(rampData, 0f, 1f, (0.5f, 0.25f, 0.75f));
            Near(tintedRamp.r, 0.5f); Near(tintedRamp.g, 0.25f); Near(tintedRamp.b, 0.75f);

            var screenCap = new UnityMaterialData();
            screenCap.Numbers["_UseMatCap"] = 1f;
            screenCap.Numbers["_MatCapBlendMode"] = 2f;
            var mc = LilToonSettings.MatcapApproximation(screenCap);
            check(mc.Support == LilToonMatcapSupport.ScreenApproximate && mc.Warning != null, "Unmasked screen MatCap should approximate.");

            var poiMat = new UnityMaterialData();
            poiMat.Numbers["_LightingMode"] = 0; poiMat.Numbers["_ShadingEnabled"] = 1;
            poiMat.Numbers["_MainColorAdjustToggle"] = 1;
            poiMat.Numbers["_DetailEnabled"] = 1;
            poiMat.Numbers["_EnableEmission1"] = 1;
            check(!PoiyomiSettings.Warnings(poiMat, false).Any(), "Now-supported Poiyomi features should not trigger legacy warnings.");
        });

        test("Material fidelity bake plan cache keys remain invariant under non-English cultures", () =>
        {
            var data = new UnityMaterialData();
            data.Textures["_MainTex"] = ("base", 1.25f, 0.75f, 0.1f, -0.2f);
            data.Colors["_MainTexHSVG"] = (0.15f, 1.2f, 0.95f, 1.1f);
            data.Numbers["_UseMain2ndTex"] = 1f;
            data.Textures["_Main2ndTex"] = ("ov2", 1.5f, 0.5f, 0.25f, -0.75f);
            data.Colors["_Main2ndTexColor"] = (0.4f, 0.6f, 0.8f, 0.9f);
            data.Numbers["_AlphaMaskMode"] = 2f;
            data.Textures["_AlphaMask"] = ("am", 1f, 1f, 0f, 0f);
            data.Numbers["_AlphaMaskScale"] = 0.5f;
            data.Numbers["_UseBumpMap"] = 1f; data.Textures["_BumpMap"] = ("n1", 1.5f, 1.5f, 0f, 0f);
            data.Numbers["_UseBump2ndMap"] = 1f; data.Textures["_Bump2ndMap"] = ("n2", 2.5f, 2.5f, 0f, 0f);
            data.Numbers["_UseEmission"] = 1f; data.Textures["_EmissionMap"] = ("e1", 1.2f, 1.4f, 0.1f, 0.2f);
            data.Colors["_EmissionColor"] = (1.5f, 0.5f, 0.25f, 1f);
            data.Numbers["_UseReflection"] = 1f; data.Textures["_MetallicMap"] = ("m", 1.1f, 1.2f, 0f, 0f);

            string mainInv = MainTextureBakePlan.CreateLilToon(data, "_MainTex").Key;
            string normInv = NormalMapBlendPlan.CreateLilToon(data).Key;
            string emitInv = MultiEmissionPlan.CreateLilToon(data).Key;
            string mgInv = MetallicGlossPackPlan.CreateLilToon(data).Key;

            var saved = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
                check(MainTextureBakePlan.CreateLilToon(data, "_MainTex").Key == mainInv, "Main bake key depended on locale.");
                check(NormalMapBlendPlan.CreateLilToon(data).Key == normInv, "Normal blend key depended on locale.");
                check(MultiEmissionPlan.CreateLilToon(data).Key == emitInv, "Multi-emission key depended on locale.");
                check(MetallicGlossPackPlan.CreateLilToon(data).Key == mgInv, "Metallic pack key depended on locale.");
            }
            finally
            {
                CultureInfo.CurrentCulture = saved;
            }
        });

        test("lilToon real property aliases _Color2nd/_Color3rd/_Main2ndTexAngle and default DecalAnimation work accurately", () =>
        {
            var data = new UnityMaterialData();
            data.Textures["_MainTex"] = ("base", 1, 1, 0, 0);
            data.Numbers["_UseMain2ndTex"] = 1f;
            data.Textures["_Main2ndTex"] = ("ov2", 1, 1, 0, 0);
            data.Colors["_Color2nd"] = (0f, 1f, 0f, 1f);
            data.Numbers["_Main2ndTexAngle"] = MathF.PI * 0.5f;
            data.Colors["_Main2ndTexDecalAnimation"] = (1f, 1f, 1f, 30f);

            var plan = MainTextureBakePlan.CreateLilToon(data, "_MainTex");
            check(plan.Warnings.Count == 0, $"Default 1-frame DecalAnimation must not warn: {string.Join("; ", plan.Warnings)}");
            var px = plan.Evaluate(0.5f, 0.5f, (g, _, _) => (1f, 1f, 1f, 1f));
            Near(px.r, 0f); Near(px.g, 1f); Near(px.b, 0f);

            data.Colors["_Main2ndTexDecalAnimation"] = (4f, 4f, 16f, 30f);
            var animated = MainTextureBakePlan.CreateLilToon(data, "_MainTex");
            check(animated.Warnings.Any(w => w.Contains("Animated")), "Multi-frame sprite decal animation should warn.");
        });

        test("Poiyomi color-adjust toggle gating, shared decal mask channels, alpha mask, and MatCap rules match real shaders", () =>
        {
            var hueOff = new UnityMaterialData();
            hueOff.Textures["_MainTex"] = ("base", 1, 1, 0, 0);
            hueOff.Numbers["_MainColorAdjustToggle"] = 1f;
            hueOff.Numbers["_MainHueShiftToggle"] = 0f;
            hueOff.Numbers["_MainHueShift"] = 0.5f;
            hueOff.Textures["_MainColorAdjustTexture"] = ("cat", 1, 1, 0, 0);
            var hueOffPlan = MainTextureBakePlan.CreatePoiyomi(hueOff, pbs: false);
            check(!hueOffPlan.NeedsBake, "Disabled _MainHueShiftToggle should suppress stale _MainHueShift.");

            var decals = new UnityMaterialData();
            decals.Textures["_MainTex"] = ("base", 1, 1, 0, 0);
            decals.Numbers["_DecalEnabled1"] = 1f;
            decals.Textures["_DecalTexture1"] = ("d1", 1, 1, 0, 0);
            decals.Colors["_DecalColor1"] = (1f, 0f, 0f, 1f);
            decals.Textures["_DecalMask"] = ("shared", 1, 1, 0, 0);
            decals.Numbers["_Decal1MaskChannel"] = 1f;
            decals.Numbers["_AlphaMaskInvert"] = 1f;
            decals.Numbers["_AlphaMaskBlendStrength"] = 0.5f;
            decals.Textures["_AlphaMask"] = ("am", 1, 1, 0, 0);
            decals.Numbers["_AlphaMod"] = 0.1f;

            var plan = MainTextureBakePlan.CreatePoiyomi(decals, pbs: false);
            check(plan.NeedsBake && plan.RequiredGuids.Contains("shared") && plan.RequiredGuids.Contains("am"), "Shared decal mask and alpha mask required.");
            var greenMaskHit = plan.Evaluate(0.5f, 0.5f, (g, _, _) => g switch
            {
                "base" => (0f, 0f, 1f, 0.8f),
                "d1" => (1f, 0f, 0f, 1f),
                "shared" => (0f, 1f, 0f, 1f),
                _ => (0.25f, 0f, 0f, 1f)
            });
            Near(greenMaskHit.r, 1f);
            Near(greenMaskHit.b, 0f);
            Near(greenMaskHit.a, 0.8f);

            var redOnly = plan.Evaluate(0.5f, 0.5f, (g, _, _) => g switch
            {
                "base" => (0f, 0f, 1f, 0.8f),
                "d1" => (1f, 0f, 0f, 1f),
                "shared" => (1f, 0f, 0f, 1f),
                _ => (0f, 0f, 0f, 1f)
            });
            Near(redOnly.b, 1f);

            var maskedCap = new UnityMaterialData();
            maskedCap.Numbers["_MatcapEnable"] = 1f;
            maskedCap.Textures["_MatcapMask"] = ("mask", 1, 1, 0, 0);
            check(!PoiyomiSettings.Matcap(maskedCap).Supported && PoiyomiSettings.Matcap(maskedCap).Warning != null, "Masked MatCap must be skipped with warning.");

            var mulCap = new UnityMaterialData();
            mulCap.Numbers["_MatcapEnable"] = 1f;
            mulCap.Numbers["_MatcapAdd"] = 0f;
            mulCap.Numbers["_MatcapMultiply"] = 1f;
            check(!PoiyomiSettings.Matcap(mulCap).Supported, "Multiply-only MatCap must not become bright additive glow.");

            var weightedAdd = new UnityMaterialData();
            weightedAdd.Numbers["_MatcapEnable"] = 1f;
            weightedAdd.Numbers["_MatcapAdd"] = 0.4f;
            weightedAdd.Numbers["_MatcapMultiply"] = 0f;
            check(PoiyomiSettings.Matcap(weightedAdd).Supported, "Weighted additive MatCap should be supported.");
            Near(PoiyomiSettings.Matcap(weightedAdd).IntensityScale, 0.4f);
        });

        test("StandardMaterialSettings handles blend modes, URP surface, glossiness, emission keyword, and base color", () =>
        {
            var std = new UnityMaterialData();
            std.Numbers["_Mode"] = 2f;
            check(StandardMaterialSettings.Blend(std) == StandardBlend.Alpha, "Standard Fade mode.");
            std.Numbers["_Mode"] = 3f;
            check(StandardMaterialSettings.Blend(std) == StandardBlend.Transparent, "Standard Transparent mode.");
            std.Numbers["_Glossiness"] = 0.85f;
            std.Numbers["_GlossMapScale"] = 0.65f;
            Near(StandardMaterialSettings.Smoothness(std, hasMetallicMap: false), 0.85f);
            Near(StandardMaterialSettings.Smoothness(std, hasMetallicMap: true), 0.65f);

            std.Colors["_EmissionColor"] = (1f, 1f, 1f, 1f);
            check(!StandardMaterialSettings.EmissionEnabled(std), "Disabled _EMISSION keyword must suppress stale _EmissionColor.");
            std.Keywords.Add("_EMISSION");
            check(StandardMaterialSettings.EmissionEnabled(std), "Enabled _EMISSION keyword allows emission.");

            var urp = new UnityMaterialData();
            urp.Numbers["_Surface"] = 0f;
            urp.Numbers["_AlphaClip"] = 1f;
            check(StandardMaterialSettings.Blend(urp) == StandardBlend.Cutout, "URP AlphaClip cutout.");
            urp.Numbers["_Surface"] = 1f;
            check(StandardMaterialSettings.Blend(urp) == StandardBlend.Transparent, "URP transparent surface.");
            urp.Colors["_BaseColor"] = (0.2f, 0.3f, 0.4f, 0.9f);
            Near(StandardMaterialSettings.AlbedoColor(urp).r, 0.2f);
        });
    }
}
