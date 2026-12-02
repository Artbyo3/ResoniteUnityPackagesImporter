#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityPackageImporter.Models;

namespace UnityPackageImporter.Materials;

internal enum LayerBlendMode { Normal, Add, Screen, Multiply, Darken, Lighten, Subtract, Overlay }

internal enum LayerAlphaMode { Keep, Replace, Multiply, Add, Subtract }

internal sealed record BakeTextureOverlay(
    string TextureGuid,
    LayerUvTransform UvTransform,
    (float r, float g, float b, float a) Color,
    LayerBlendMode BlendMode,
    LayerAlphaMode AlphaMode,
    bool IsDetailMultiply,
    float BlendAlpha,
    string? MaskGuid,
    LayerUvTransform MaskTransform,
    int MaskChannel,
    bool MaskUsesColorAlpha);

internal sealed record AlphaMaskOperation(
    string MaskGuid,
    LayerUvTransform MaskTransform,
    LayerAlphaMode Mode,
    float Scale,
    float Value);

internal sealed record ColorAdjustmentSpec(
    bool Enabled,
    float HueShift,
    float SaturationMultiplier,
    float BrightnessMultiplier,
    float MinBrightness,
    float Gamma,
    bool UseLilToonHsvg,
    string? MaskGuid,
    LayerUvTransform MaskTransform);

internal sealed record GradationSpec(
    string TextureGuid,
    float Strength);

internal sealed class MainTextureBakePlan
{
    private readonly string? baseGuid;
    private readonly LayerUvTransform baseTransform;
    private readonly (float r, float g, float b, float a) baseColor;
    private readonly ColorAdjustmentSpec? colorAdjustment;
    private readonly GradationSpec? gradation;
    private readonly IReadOnlyList<BakeTextureOverlay> overlays;
    private readonly AlphaMaskOperation? alphaMask;

    internal bool NeedsBake { get; }
    internal bool BakeBaseColor { get; }
    internal bool ColorAdjustBaked { get; }
    internal int BaseUv { get; }
    internal bool PreserveBaseOutputTransform { get; }
    internal float OutputScaleX { get; }
    internal float OutputScaleY { get; }
    internal float OutputOffsetX { get; }
    internal float OutputOffsetY { get; }
    internal string? BaseTextureGuid => baseGuid;
    internal IReadOnlyList<string> RequiredGuids { get; }
    internal IReadOnlyList<string> Warnings { get; }
    internal string Key { get; }

    private MainTextureBakePlan(
        bool needsBake,
        bool bakeBaseColor,
        bool colorAdjustBaked,
        int baseUv,
        string? baseGuid,
        LayerUvTransform baseTransform,
        (float r, float g, float b, float a) baseColor,
        ColorAdjustmentSpec? colorAdjustment,
        GradationSpec? gradation,
        IReadOnlyList<BakeTextureOverlay> overlays,
        AlphaMaskOperation? alphaMask,
        IReadOnlyList<string> warnings)
    {
        NeedsBake = needsBake;
        BakeBaseColor = bakeBaseColor;
        ColorAdjustBaked = colorAdjustBaked;
        BaseUv = baseUv;
        this.baseGuid = baseGuid;
        this.baseTransform = baseTransform;
        this.baseColor = baseColor;
        this.colorAdjustment = colorAdjustment;
        this.gradation = gradation;
        this.overlays = overlays;
        this.alphaMask = alphaMask;
        Warnings = warnings;

        bool canKeepOutputTransform = overlays.Count == 0 && alphaMask == null && colorAdjustment?.MaskGuid == null;
        PreserveBaseOutputTransform = canKeepOutputTransform;
        OutputScaleX = canKeepOutputTransform ? baseTransform.ScaleX : 1f;
        OutputScaleY = canKeepOutputTransform ? baseTransform.ScaleY : 1f;
        OutputOffsetX = canKeepOutputTransform ? baseTransform.OffsetX : 0f;
        OutputOffsetY = canKeepOutputTransform ? baseTransform.OffsetY : 0f;

        var guids = new List<string>();
        void AddGuid(string? guid)
        {
            if (!string.IsNullOrWhiteSpace(guid) && !guids.Contains(guid, StringComparer.OrdinalIgnoreCase))
                guids.Add(guid);
        }
        AddGuid(baseGuid);
        AddGuid(colorAdjustment?.MaskGuid);
        AddGuid(gradation?.TextureGuid);
        foreach (var overlay in overlays)
        {
            AddGuid(overlay.TextureGuid);
            AddGuid(overlay.MaskGuid);
        }
        AddGuid(alphaMask?.MaskGuid);
        RequiredGuids = Array.AsReadOnly(guids.ToArray());

        string caKey = colorAdjustment == null
            ? "0"
            : string.Create(CultureInfo.InvariantCulture,
                $"{colorAdjustment.HueShift:R}:{colorAdjustment.SaturationMultiplier:R}:{colorAdjustment.BrightnessMultiplier:R}:{colorAdjustment.MinBrightness:R}:{colorAdjustment.Gamma:R}:{(colorAdjustment.UseLilToonHsvg ? 1 : 0)}:{colorAdjustment.MaskGuid?.ToLowerInvariant() ?? ""}:{colorAdjustment.MaskTransform.Key}");
        string gradKey = gradation == null
            ? "0"
            : string.Create(CultureInfo.InvariantCulture, $"{gradation.TextureGuid.ToLowerInvariant()}:{gradation.Strength:R}");
        string ovKey = string.Join("|", overlays.Select(o => string.Create(CultureInfo.InvariantCulture,
            $"{o.TextureGuid.ToLowerInvariant()}:{o.UvTransform.Key}:{o.Color.r:R}:{o.Color.g:R}:{o.Color.b:R}:{o.Color.a:R}:{o.BlendMode}:{o.AlphaMode}:{o.IsDetailMultiply}:{o.BlendAlpha:R}:{o.MaskGuid?.ToLowerInvariant() ?? ""}:{o.MaskTransform.Key}:{o.MaskChannel}:{o.MaskUsesColorAlpha}")));
        string amKey = alphaMask == null
            ? "0"
            : string.Create(CultureInfo.InvariantCulture,
                $"{alphaMask.MaskGuid.ToLowerInvariant()}:{alphaMask.MaskTransform.Key}:{alphaMask.Mode}:{alphaMask.Scale:R}:{alphaMask.Value:R}");

        Key = string.Create(CultureInfo.InvariantCulture,
            $"mainbake-v1:{(NeedsBake ? 1 : 0)}:{(BakeBaseColor ? 1 : 0)}:{BaseUv}:{PreserveBaseOutputTransform}:{baseGuid?.ToLowerInvariant() ?? ""}:{baseTransform.Key}:{baseColor.r:R}:{baseColor.g:R}:{baseColor.b:R}:{baseColor.a:R}:ca={caKey}:grad={gradKey}:ov=[{ovKey}]:am={amKey}");
    }

    internal static MainTextureBakePlan CreateLilToon(UnityMaterialData data, string? mainProperty)
    {
        var warnings = new List<string>();
        string? mainGuid = mainProperty != null ? data.Texture(mainProperty) : null;
        var baseSt = mainProperty != null && data.Textures.TryGetValue(mainProperty, out var tex)
            ? LayerUvTransform.FromUnitySt(tex.sx, tex.sy, tex.ox, tex.oy)
            : LayerUvTransform.Identity;
        var rawBaseColor = data.Color("_Color", data.Color("_BaseColor", (1f, 1f, 1f, 1f)));

        ColorAdjustmentSpec? colorAdj = null;
        var hsvg = data.Color("_MainTexHSVG", (0f, 1f, 1f, 1f));
        if (hsvg != (0f, 1f, 1f, 1f))
        {
            colorAdj = new ColorAdjustmentSpec(
                true, hsvg.r, hsvg.g, hsvg.b, 0f, MathF.Max(0.0001f, hsvg.a), true, null, LayerUvTransform.Identity);
        }

        GradationSpec? gradation = null;
        float gradStrength = Math.Clamp(data.Number("_MainGradationStrength"), 0f, 1f);
        string? gradTex = data.Texture("_MainGradationTex");
        if (gradStrength > 0f && gradTex != null)
            gradation = new GradationSpec(gradTex, gradStrength);
        else if (gradStrength > 0f)
            warnings.Add("Main gradation color mapping has no gradation texture and was skipped.");

        var overlays = new List<BakeTextureOverlay>();
        void ReadLayer(string enableProp, string texProp, string colorProp, string maskProp, string blendProp,
            string alphaProp, string decalProp, string uvModeProp, string scrollProp, string angleProp, string msdfProp, string decalAnimProp, string label)
        {
            if (!data.Enabled(enableProp)) return;
            string? guid = data.Texture(texProp);
            if (guid == null) return;
            int uvMode = (int)data.Number(uvModeProp);
            if (uvMode != 0)
            {
                warnings.Add($"{label} main texture uses UV/projection mode {uvMode} and was not baked onto UV0.");
                return;
            }
            if (data.Enabled(msdfProp))
                warnings.Add($"{label} main MSDF mode is approximated as standard RGBA sampling.");

            var scroll = data.Color(scrollProp, (0f, 0f, 0f, 0f));
            if (scroll.r != 0f || scroll.g != 0f || scroll.a != 0f || data.Enabled(decalAnimProp))
                warnings.Add($"Animated {label.ToLowerInvariant()} main texture coordinates are not reproduced; baking static frame.");

            var layerSt = data.Textures[texProp];
            float angle = data.Numbers.TryGetValue(angleProp, out float explicitAngle) ? explicitAngle : scroll.b;
            bool isDecal = data.Enabled(decalProp);
            var transform = LayerUvTransform.FromUnitySt(layerSt.sx, layerSt.sy, layerSt.ox, layerSt.oy, angle, isDecal);

            string? maskGuid = data.Texture(maskProp);
            var maskTransform = LayerUvTransform.Identity;
            if (maskGuid != null && data.Textures.TryGetValue(maskProp, out var mst))
                maskTransform = LayerUvTransform.FromUnitySt(mst.sx, mst.sy, mst.ox, mst.oy).ComposeAfter(baseSt);

            var blend = (int)data.Number(blendProp) switch
            {
                1 => LayerBlendMode.Add,
                2 => LayerBlendMode.Screen,
                3 => LayerBlendMode.Multiply,
                _ => LayerBlendMode.Normal
            };
            var alpha = (int)data.Number(alphaProp) switch
            {
                1 => LayerAlphaMode.Replace,
                2 => LayerAlphaMode.Multiply,
                3 => LayerAlphaMode.Add,
                4 => LayerAlphaMode.Subtract,
                _ => LayerAlphaMode.Keep
            };
            overlays.Add(new BakeTextureOverlay(
                guid, transform, data.Color(colorProp, (1f, 1f, 1f, 1f)),
                blend, alpha, false, 1f, maskGuid, maskTransform, 0, true));
        }

        ReadLayer("_UseMain2ndTex", "_Main2ndTex", "_Main2ndTexColor", "_Main2ndBlendMask",
            "_Main2ndTexBlendMode", "_Main2ndTexAlphaMode", "_Main2ndTexIsDecal", "_Main2ndTex_UVMode",
            "_Main2ndTex_ScrollRotate", "_Main2ndTex_Angle", "_Main2ndTexIsMSDF", "_Main2ndTexDecalAnimation", "Second");
        ReadLayer("_UseMain3rdTex", "_Main3rdTex", "_Main3rdTexColor", "_Main3rdBlendMask",
            "_Main3rdTexBlendMode", "_Main3rdTexAlphaMode", "_Main3rdTexIsDecal", "_Main3rdTex_UVMode",
            "_Main3rdTex_ScrollRotate", "_Main3rdTex_Angle", "_Main3rdTexIsMSDF", "_Main3rdTexDecalAnimation", "Third");

        AlphaMaskOperation? alphaMask = null;
        int alphaModeVal = (int)data.Number("_AlphaMaskMode");
        string? alphaMaskGuid = data.Texture("_AlphaMask");
        if (alphaModeVal is >= 1 and <= 4 && alphaMaskGuid != null)
        {
            var ast = data.Textures["_AlphaMask"];
            var mode = alphaModeVal switch
            {
                1 => LayerAlphaMode.Replace,
                2 => LayerAlphaMode.Multiply,
                3 => LayerAlphaMode.Add,
                _ => LayerAlphaMode.Subtract
            };
            alphaMask = new AlphaMaskOperation(
                alphaMaskGuid,
                LayerUvTransform.FromUnitySt(ast.sx, ast.sy, ast.ox, ast.oy),
                mode,
                data.Number("_AlphaMaskScale", 1f),
                data.Number("_AlphaMaskValue", 0f));
        }

        bool bakeBaseColor = overlays.Count > 0;
        bool needsBake = colorAdj != null || gradation != null || overlays.Count > 0 || alphaMask != null;
        return new MainTextureBakePlan(
            needsBake, bakeBaseColor, colorAdj != null, 0,
            mainGuid, baseSt, rawBaseColor, colorAdj, gradation,
            Array.AsReadOnly(overlays.ToArray()), alphaMask,
            Array.AsReadOnly(warnings.ToArray()));
    }

    internal static MainTextureBakePlan CreatePoiyomi(UnityMaterialData data, bool pbs)
    {
        var warnings = new List<string>();
        int baseUv = (int)data.Number("_MainTexUV");
        string? mainGuid = data.Texture("_MainTex");
        var baseSt = data.Textures.TryGetValue("_MainTex", out var tex)
            ? LayerUvTransform.FromUnitySt(tex.sx, tex.sy, tex.ox, tex.oy)
            : LayerUvTransform.Identity;
        var rawBaseColor = data.Color("_Color", (1f, 1f, 1f, 1f));

        ColorAdjustmentSpec? colorAdj = null;
        bool hasHue = false;
        bool hasMask = false;
        bool hasBrightness = false;
        bool hasMinBright = false;
        float hue = 0f;
        float sat = 0f;
        float bright = 0f;
        float minBright = 0f;
        string? adjustMaskGuid = null;
        var adjustMaskSt = LayerUvTransform.Identity;

        if (data.Enabled("_MainColorAdjustToggle"))
        {
            hue = data.Numbers.TryGetValue("_HueShift", out float h) ? h : data.Number("_MainHueShift");
            sat = data.Number("_Saturation");
            bright = data.Number("_MainBrightness");
            minBright = data.Number("_MainMinBrightness");
            if (data.Number("_MainHueShiftSpeed") != 0f)
                warnings.Add("Animated Poiyomi hue shift is not reproduced; baking static hue adjustment.");

            string? rawMask = data.Texture("_MainColorAdjustMask");
            if (rawMask != null)
            {
                int maskUv = (int)data.Number("_MainColorAdjustMaskUV");
                if (maskUv != baseUv)
                    warnings.Add($"Color adjustment mask uses UV{maskUv} instead of main UV{baseUv} and was skipped.");
                else
                {
                    adjustMaskGuid = rawMask;
                    var mst = data.Textures["_MainColorAdjustMask"];
                    adjustMaskSt = LayerUvTransform.FromUnitySt(mst.sx, mst.sy, mst.ox, mst.oy);
                    hasMask = true;
                }
            }
            hasHue = MathF.Abs(hue) > 1e-5f;
            hasBrightness = MathF.Abs(bright) > 1e-5f;
            hasMinBright = minBright > 1e-5f;
        }

        var overlays = new List<BakeTextureOverlay>();
        if (!pbs && data.Enabled("_DetailEnabled"))
        {
            string? detailGuid = data.Texture("_DetailTex");
            if (detailGuid != null)
            {
                int detailUv = (int)data.Number("_DetailTexUV");
                if (detailUv != baseUv)
                {
                    warnings.Add($"Poiyomi detail albedo uses UV{detailUv} instead of main UV{baseUv} and was not baked.");
                }
                else
                {
                    var dst = data.Textures["_DetailTex"];
                    string? detailMaskGuid = null;
                    var detailMaskSt = LayerUvTransform.Identity;
                    if (data.Texture("_DetailMask") is string rawMask)
                    {
                        int dmaskUv = (int)data.Number("_DetailMaskUV");
                        if (dmaskUv != baseUv)
                            warnings.Add($"Poiyomi detail mask uses UV{dmaskUv} instead of main UV{baseUv} and was skipped.");
                        else
                        {
                            detailMaskGuid = rawMask;
                            var dmst = data.Textures["_DetailMask"];
                            detailMaskSt = LayerUvTransform.FromUnitySt(dmst.sx, dmst.sy, dmst.ox, dmst.oy);
                        }
                    }
                    var dtint = data.Color("_DetailTint", (1f, 1f, 1f, 1f));
                    float dbright = data.Number("_DetailBrightness", 1f);
                    float dintensity = Math.Clamp(data.Number("_DetailTexIntensity", 1f), 0f, 1f);
                    overlays.Add(new BakeTextureOverlay(
                        detailGuid,
                        LayerUvTransform.FromUnitySt(dst.sx, dst.sy, dst.ox, dst.oy),
                        (dtint.r * dbright, dtint.g * dbright, dtint.b * dbright, dtint.a),
                        LayerBlendMode.Multiply,
                        LayerAlphaMode.Keep,
                        true,
                        dintensity,
                        detailMaskGuid,
                        detailMaskSt,
                        1,
                        false));
                }
            }
        }

        foreach (string suffix in new[] { "", "1", "2", "3" })
        {
            if (!data.Enabled("_DecalEnabled" + suffix)) continue;
            string texProp = "_DecalTexture" + suffix;
            string? decalGuid = data.Texture(texProp);
            if (decalGuid == null) continue;
            int decalUv = (int)data.Number(texProp + "UV");
            if (decalUv != baseUv)
            {
                warnings.Add($"Poiyomi decal{(suffix == "" ? "" : " " + suffix)} uses UV{decalUv} instead of main UV{baseUv} and was not baked.");
                continue;
            }
            if (data.Number("_DecalRotationSpeed" + suffix) != 0f)
                warnings.Add($"Animated Poiyomi decal{(suffix == "" ? "" : " " + suffix)} rotation is not reproduced; baking static rotation.");

            var tst = data.Textures[texProp];
            var pos = data.Color("_DecalPosition" + suffix, (0.5f, 0.5f, 0f, 0f));
            var scale = data.Color("_DecalScale" + suffix, (1f, 1f, 0f, 0f));
            float rot = data.Number("_DecalRotation" + suffix);
            bool tiled = data.Enabled("_DecalTiled" + suffix);
            var transform = LayerUvTransform.CreatePoiyomiDecal(
                pos.r, pos.g, scale.r, scale.g, rot, tst.sx, tst.sy, tst.ox, tst.oy, tiled);

            string? maskGuid = null;
            var maskSt = LayerUvTransform.Identity;
            string maskProp = "_DecalMask" + suffix;
            if (data.Texture(maskProp) is string rawMask)
            {
                int maskUv = (int)data.Number(maskProp + "UV");
                if (maskUv != baseUv)
                    warnings.Add($"Poiyomi decal mask uses UV{maskUv} instead of main UV{baseUv} and was skipped.");
                else
                {
                    maskGuid = rawMask;
                    var mst = data.Textures[maskProp];
                    maskSt = LayerUvTransform.FromUnitySt(mst.sx, mst.sy, mst.ox, mst.oy);
                }
            }

            var blend = (int)data.Number("_DecalBlendType" + suffix) switch
            {
                1 => LayerBlendMode.Darken,
                2 => LayerBlendMode.Multiply,
                3 => LayerBlendMode.Lighten,
                4 => LayerBlendMode.Screen,
                5 => LayerBlendMode.Subtract,
                6 => LayerBlendMode.Add,
                7 => LayerBlendMode.Overlay,
                _ => LayerBlendMode.Normal
            };
            float blendAlpha = Math.Clamp(data.Number("_DecalBlendAlpha" + suffix, 1f), 0f, 1f);
            var dcolor = data.Color("_DecalColor" + suffix, (1f, 1f, 1f, 1f));
            overlays.Add(new BakeTextureOverlay(
                decalGuid, transform, dcolor, blend, LayerAlphaMode.Keep,
                false, blendAlpha, maskGuid, maskSt, 0, true));
        }

        bool satOnlyOnToon = !pbs && MathF.Abs(sat) > 1e-5f && !hasHue && !hasBrightness && !hasMinBright && !hasMask && overlays.Count == 0;
        bool needColorAdjustBake = data.Enabled("_MainColorAdjustToggle") && !satOnlyOnToon &&
            (pbs ? (MathF.Abs(sat) > 1e-5f || hasHue || hasBrightness || hasMinBright) : (hasHue || hasBrightness || hasMinBright || (hasMask && MathF.Abs(sat) > 1e-5f)));

        if (needColorAdjustBake || (data.Enabled("_MainColorAdjustToggle") && overlays.Count > 0 && MathF.Abs(sat) > 1e-5f))
        {
            colorAdj = new ColorAdjustmentSpec(
                true, hue, MathF.Max(0f, 1f + sat), MathF.Max(0f, 1f + bright), MathF.Max(0f, minBright), 1f,
                false, adjustMaskGuid, adjustMaskSt);
        }

        bool bakeBaseColor = overlays.Count > 0;
        bool needsBake = colorAdj != null || overlays.Count > 0;
        return new MainTextureBakePlan(
            needsBake, bakeBaseColor, colorAdj != null, baseUv,
            mainGuid, baseSt, rawBaseColor, colorAdj, null,
            Array.AsReadOnly(overlays.ToArray()), null,
            Array.AsReadOnly(warnings.ToArray()));
    }

    internal (float r, float g, float b, float a) Evaluate(
        float uImg, float vImg, Func<string, float, float, (float r, float g, float b, float a)> sample)
    {
        (float r, float g, float b, float a) c = (1f, 1f, 1f, 1f);
        if (baseGuid != null)
        {
            if (PreserveBaseOutputTransform)
            {
                c = sample(baseGuid, uImg, vImg);
            }
            else
            {
                var (bu, bv, _) = baseTransform.TransformImageUv(uImg, vImg);
                c = sample(baseGuid, bu, bv);
            }
        }

        if (BakeBaseColor)
        {
            c = (
                c.r * ColorSpaceMath.SrgbToLinear(MathF.Max(0f, baseColor.r)),
                c.g * ColorSpaceMath.SrgbToLinear(MathF.Max(0f, baseColor.g)),
                c.b * ColorSpaceMath.SrgbToLinear(MathF.Max(0f, baseColor.b)),
                c.a * Math.Clamp(baseColor.a, 0f, 1f));
        }

        if (colorAdjustment != null && colorAdjustment.Enabled)
        {
            float adjMask = 1f;
            if (colorAdjustment.MaskGuid != null)
            {
                var (mu, mv, inMask) = colorAdjustment.MaskTransform.TransformImageUv(uImg, vImg);
                adjMask = inMask ? Math.Clamp(sample(colorAdjustment.MaskGuid, mu, mv).r, 0f, 1f) : 0f;
            }
            if (adjMask > 0f)
            {
                float sr = ColorSpaceMath.LinearToSrgb(Math.Clamp(c.r, 0f, 1f));
                float sg = ColorSpaceMath.LinearToSrgb(Math.Clamp(c.g, 0f, 1f));
                float sb = ColorSpaceMath.LinearToSrgb(Math.Clamp(c.b, 0f, 1f));
                if (colorAdjustment.UseLilToonHsvg && MathF.Abs(colorAdjustment.Gamma - 1f) > 1e-5f)
                {
                    sr = MathF.Pow(MathF.Max(0f, sr), colorAdjustment.Gamma);
                    sg = MathF.Pow(MathF.Max(0f, sg), colorAdjustment.Gamma);
                    sb = MathF.Pow(MathF.Max(0f, sb), colorAdjustment.Gamma);
                }
                var hsv = ColorSpaceMath.ApplyHsvAdjustment(
                    sr, sg, sb,
                    colorAdjustment.HueShift,
                    colorAdjustment.SaturationMultiplier,
                    colorAdjustment.BrightnessMultiplier);
                float ar = ColorSpaceMath.SrgbToLinear(Math.Clamp(hsv.r, 0f, 1f));
                float ag = ColorSpaceMath.SrgbToLinear(Math.Clamp(hsv.g, 0f, 1f));
                float ab = ColorSpaceMath.SrgbToLinear(Math.Clamp(hsv.b, 0f, 1f));
                if (colorAdjustment.MinBrightness > 0f)
                {
                    float minLin = ColorSpaceMath.SrgbToLinear(colorAdjustment.MinBrightness);
                    ar = MathF.Max(ar, minLin);
                    ag = MathF.Max(ag, minLin);
                    ab = MathF.Max(ab, minLin);
                }
                c = (Lerp(c.r, ar, adjMask), Lerp(c.g, ag, adjMask), Lerp(c.b, ab, adjMask), c.a);
            }
        }

        if (gradation != null)
        {
            float luma = Math.Clamp(ColorSpaceMath.Luminance(c.r, c.g, c.b), 0f, 1f);
            var gcol = sample(gradation.TextureGuid, luma, 0.5f);
            c = (
                Lerp(c.r, gcol.r, gradation.Strength),
                Lerp(c.g, gcol.g, gradation.Strength),
                Lerp(c.b, gcol.b, gradation.Strength),
                c.a);
        }

        for (int i = 0; i < overlays.Count; i++)
        {
            var ov = overlays[i];
            var (ou, ovImg, inBounds) = ov.UvTransform.TransformImageUv(uImg, vImg);
            if (!inBounds) continue;
            var src = sample(ov.TextureGuid, ou, ovImg);
            float tintR = ColorSpaceMath.SrgbToLinear(MathF.Max(0f, ov.Color.r));
            float tintG = ColorSpaceMath.SrgbToLinear(MathF.Max(0f, ov.Color.g));
            float tintB = ColorSpaceMath.SrgbToLinear(MathF.Max(0f, ov.Color.b));
            float tintA = Math.Clamp(ov.Color.a, 0f, 1f);

            float maskFactor = 1f;
            float maskAlpha = 1f;
            if (ov.MaskGuid != null)
            {
                var (mu, mv, inMask) = ov.MaskTransform.TransformImageUv(uImg, vImg);
                var mc = inMask ? sample(ov.MaskGuid, mu, mv) : (r: 0f, g: 0f, b: 0f, a: 0f);
                if (ov.MaskUsesColorAlpha)
                    maskAlpha = Math.Clamp(mc.a, 0f, 1f);
                maskFactor = Math.Clamp(ov.MaskChannel switch
                {
                    1 => mc.g,
                    2 => mc.b,
                    3 => mc.a,
                    _ => mc.r
                }, 0f, 1f);
            }

            if (ov.IsDetailMultiply)
            {
                float weight = Math.Clamp(maskFactor * ov.BlendAlpha * src.a * tintA, 0f, 1f);
                float dr = src.r * tintR;
                float dg = src.g * tintG;
                float db = src.b * tintB;
                c = (
                    Math.Clamp(Lerp(c.r, c.r * dr * 2f, weight), 0f, 1f),
                    Math.Clamp(Lerp(c.g, c.g * dg * 2f, weight), 0f, 1f),
                    Math.Clamp(Lerp(c.b, c.b * db * 2f, weight), 0f, 1f),
                    c.a);
                continue;
            }

            float lr = src.r * tintR;
            float lg = src.g * tintG;
            float lb = src.b * tintB;
            float la = Math.Clamp(src.a * tintA * ov.BlendAlpha * maskFactor * maskAlpha, 0f, 1f);

            float blendedR = BlendChannel(c.r, lr, ov.BlendMode);
            float blendedG = BlendChannel(c.g, lg, ov.BlendMode);
            float blendedB = BlendChannel(c.b, lb, ov.BlendMode);

            float nextA = ov.AlphaMode switch
            {
                LayerAlphaMode.Replace => Lerp(c.a, Math.Clamp(src.a * tintA, 0f, 1f), maskFactor * maskAlpha),
                LayerAlphaMode.Multiply => c.a * Lerp(1f, Math.Clamp(src.a * tintA, 0f, 1f), maskFactor * maskAlpha),
                LayerAlphaMode.Add => Math.Clamp(c.a + la, 0f, 1f),
                LayerAlphaMode.Subtract => Math.Clamp(c.a - la, 0f, 1f),
                _ => c.a
            };

            c = (
                Math.Clamp(Lerp(c.r, blendedR, la), 0f, 1f),
                Math.Clamp(Lerp(c.g, blendedG, la), 0f, 1f),
                Math.Clamp(Lerp(c.b, blendedB, la), 0f, 1f),
                nextA);
        }

        if (alphaMask != null)
        {
            var (au, av, inAlpha) = alphaMask.MaskTransform.TransformImageUv(uImg, vImg);
            float rawMask = inAlpha ? sample(alphaMask.MaskGuid, au, av).r : 0f;
            float m = Math.Clamp(rawMask * alphaMask.Scale + alphaMask.Value, 0f, 1f);
            float a = alphaMask.Mode switch
            {
                LayerAlphaMode.Replace => m,
                LayerAlphaMode.Multiply => c.a * m,
                LayerAlphaMode.Add => Math.Clamp(c.a + m, 0f, 1f),
                LayerAlphaMode.Subtract => Math.Clamp(c.a - m, 0f, 1f),
                _ => c.a
            };
            c = (c.r, c.g, c.b, Math.Clamp(a, 0f, 1f));
        }

        return (Math.Clamp(c.r, 0f, 1f), Math.Clamp(c.g, 0f, 1f), Math.Clamp(c.b, 0f, 1f), Math.Clamp(c.a, 0f, 1f));
    }

    private static float BlendChannel(float dst, float src, LayerBlendMode mode) => mode switch
    {
        LayerBlendMode.Add => Math.Clamp(dst + src, 0f, 1f),
        LayerBlendMode.Screen => 1f - (1f - dst) * (1f - src),
        LayerBlendMode.Multiply => dst * src,
        LayerBlendMode.Darken => MathF.Min(dst, src),
        LayerBlendMode.Lighten => MathF.Max(dst, src),
        LayerBlendMode.Subtract => MathF.Max(0f, dst - src),
        LayerBlendMode.Overlay => dst < 0.5f ? 2f * dst * src : 1f - 2f * (1f - dst) * (1f - src),
        _ => src
    };

    private static float Lerp(float a, float b, float t) => a + (b - a) * Math.Clamp(t, 0f, 1f);
}
