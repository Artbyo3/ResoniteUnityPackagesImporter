#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityPackageImporter.Models;

namespace UnityPackageImporter.Materials;

internal sealed record EmissionLayerContribution(
    string? MapGuid,
    LayerUvTransform MapTransform,
    string? MaskGuid,
    LayerUvTransform MaskTransform,
    bool MaskUsesColorAlpha,
    int MaskChannel,
    bool MaskInvert,
    (float r, float g, float b) LinearHdrColor);

internal sealed class MultiEmissionPlan
{
    internal IReadOnlyList<EmissionLayerContribution> Layers { get; }
    internal bool HasEmission { get; }
    internal bool RequiresBake { get; }
    internal int Uv { get; }
    internal (float r, float g, float b) OutputHdrScale { get; }
    internal IReadOnlyList<string> RequiredGuids { get; }
    internal IReadOnlyList<string> Warnings { get; }
    internal string Key { get; }

    private MultiEmissionPlan(
        IReadOnlyList<EmissionLayerContribution> layers,
        int uv,
        bool requiresBake,
        IReadOnlyList<string> warnings)
    {
        Layers = layers;
        Uv = uv;
        Warnings = warnings;

        float scaleR = 0f, scaleG = 0f, scaleB = 0f;
        var guids = new List<string>();
        foreach (var layer in layers)
        {
            scaleR += layer.LinearHdrColor.r;
            scaleG += layer.LinearHdrColor.g;
            scaleB += layer.LinearHdrColor.b;
            if (!string.IsNullOrWhiteSpace(layer.MapGuid) && !guids.Contains(layer.MapGuid, StringComparer.OrdinalIgnoreCase))
                guids.Add(layer.MapGuid);
            if (!string.IsNullOrWhiteSpace(layer.MaskGuid) && !guids.Contains(layer.MaskGuid, StringComparer.OrdinalIgnoreCase))
                guids.Add(layer.MaskGuid);
        }

        OutputHdrScale = (scaleR, scaleG, scaleB);
        HasEmission = layers.Count > 0 && (scaleR > 0f || scaleG > 0f || scaleB > 0f);
        RequiresBake = HasEmission && requiresBake && guids.Count > 0;
        RequiredGuids = Array.AsReadOnly(guids.ToArray());

        Key = "multiemission-v1:" + Uv.ToString(CultureInfo.InvariantCulture) + ":" + string.Join("|", layers.Select(l =>
            string.Create(CultureInfo.InvariantCulture,
                $"{l.MapGuid?.ToLowerInvariant() ?? ""}:{l.MapTransform.Key}:{l.MaskGuid?.ToLowerInvariant() ?? ""}:{l.MaskTransform.Key}:{(l.MaskUsesColorAlpha ? 1 : 0)}:{l.MaskChannel}:{(l.MaskInvert ? 1 : 0)}:{l.LinearHdrColor.r:R}:{l.LinearHdrColor.g:R}:{l.LinearHdrColor.b:R}")));
    }

    internal static MultiEmissionPlan CreateLilToon(UnityMaterialData data)
    {
        var warnings = new List<string>();
        var layers = new List<EmissionLayerContribution>();
        int? commonUv = null;

        var mainSt = data.Textures.TryGetValue("_MainTex", out var mt)
            ? LayerUvTransform.FromUnitySt(mt.sx, mt.sy, mt.ox, mt.oy)
            : LayerUvTransform.Identity;

        void TryAddLayer(string prefix, string label)
        {
            string mapProp = prefix + "Map";
            string maskProp = prefix + "BlendMask";
            string colorProp = prefix + "Color";
            string blendProp = prefix + "Blend";
            string fluoProp = prefix + "Fluorescence";
            string uvProp = mapProp + "_UVMode";
            string mapScrollProp = mapProp + "_ScrollRotate";
            string maskScrollProp = maskProp + "_ScrollRotate";
            string blinkProp = prefix + "Blink";
            string gradProp = prefix + "UseGrad";
            string parallaxProp = prefix + "ParallaxDepth";
            string mainStrengthProp = prefix + "MainStrength";
            string blendModeProp = prefix + "BlendMode";

            string? mapGuid = data.Texture(mapProp);
            string? maskGuid = data.Texture(maskProp);

            string? reason = null;
            if ((mapGuid != null && EmissionPlanInputs.Moves(data, mapScrollProp)) ||
                (maskGuid != null && (EmissionPlanInputs.Moves(data, maskScrollProp) || EmissionPlanInputs.Moves(data, "_MainTex_ScrollRotate"))))
                reason = "animated emission texture coordinates";
            else if (data.Enabled(mainStrengthProp))
                reason = "emission blending with the fully shaded base color";
            else if (data.Enabled(gradProp) || data.Enabled(parallaxProp))
                reason = "dynamic emission gradients or parallax";
            else if (data.Color(blinkProp, (0f, 0f, 0f, 0f)).g != 0f)
                reason = "animated emission blinking";
            else if (data.Numbers.TryGetValue(blendModeProp, out float blendMode) && blendMode != 1f)
                reason = "non-additive emission blending";

            if (reason != null)
            {
                warnings.Add($"{label} static emission is not converted: {reason}.");
                return;
            }

            int uv = mapGuid != null ? (int)data.Number(uvProp) : 0;
            if (uv < 0 || uv > 3)
            {
                warnings.Add($"{label} static emission uses view-dependent or generated UV coordinates and was skipped.");
                return;
            }
            if (commonUv == null) commonUv = uv;
            else if (commonUv != uv)
            {
                warnings.Add($"{label} emission uses UV{uv} instead of UV{commonUv} and was skipped.");
                return;
            }

            var color = data.Color(colorProp, (1f, 1f, 1f, 1f));
            float strength = Math.Clamp(data.Number(blendProp, 1f), 0f, 1f) *
                (1f - 0.625f * Math.Clamp(data.Number(fluoProp), 0f, 1f)) *
                Math.Clamp(color.a, 0f, 1f);
            var hdr = (
                MathF.Max(0f, color.r * strength),
                MathF.Max(0f, color.g * strength),
                MathF.Max(0f, color.b * strength));

            var mapSt = mapGuid != null && data.Textures.TryGetValue(mapProp, out var mapTex)
                ? LayerUvTransform.FromUnitySt(mapTex.sx, mapTex.sy, mapTex.ox, mapTex.oy)
                : LayerUvTransform.Identity;
            var maskSt = maskGuid != null && data.Textures.TryGetValue(maskProp, out var maskTex)
                ? LayerUvTransform.FromUnitySt(maskTex.sx, maskTex.sy, maskTex.ox, maskTex.oy).ComposeAfter(mainSt)
                : LayerUvTransform.Identity;

            layers.Add(new EmissionLayerContribution(mapGuid, mapSt, maskGuid, maskSt, true, 0, false, hdr));
        }

        if (data.Enabled("_UseEmission")) TryAddLayer("_Emission", "First");
        if (data.Enabled("_UseEmission2nd")) TryAddLayer("_Emission2nd", "Second");

        return new MultiEmissionPlan(
            Array.AsReadOnly(layers.ToArray()),
            commonUv ?? 0,
            layers.Count > 0,
            Array.AsReadOnly(warnings.ToArray()));
    }

    internal static MultiEmissionPlan CreatePoiyomi(UnityMaterialData data, bool requireMainUv0)
    {
        var warnings = new List<string>();
        var layers = new List<EmissionLayerContribution>();
        int? commonUv = requireMainUv0 ? 0 : null;

        foreach (string suffix in new[] { "", "1", "2", "3" })
        {
            if (!data.Enabled("_EnableEmission" + suffix)) continue;
            string label = suffix == "" ? "Base" : $"Layer {suffix}";
            string mapProp = "_EmissionMap" + suffix;
            string maskProp = "_EmissionMask" + suffix;
            string? mapGuid = data.Texture(mapProp);
            string? maskGuid = data.Texture(maskProp);

            string? reason = null;
            if ((mapGuid != null && EmissionPlanInputs.Moves(data, mapProp + "Pan")) ||
                (maskGuid != null && EmissionPlanInputs.Moves(data, maskProp + "Pan")) ||
                data.Enabled("_ScrollingEmission" + suffix) ||
                data.Enabled("_EmissionScrollingEnabled" + suffix) ||
                data.Enabled("_EmissionBlinkingEnabled" + suffix))
                reason = "animated emission coordinates or blinking";
            else if (data.Number("_EmissionMask" + suffix + "GlobalMask") > 0f || data.Number("_EmissionMask" + suffix + "0GlobalMask") > 0f)
                reason = "global emission-mask blending";
            else if (data.Enabled("_EmissionBaseColorAsMap" + suffix))
                reason = "emission blending with the fully shaded base color";

            if (reason != null)
            {
                warnings.Add($"{label} static emission is not converted: {reason}.");
                continue;
            }

            int mapUv = mapGuid != null ? (int)data.Number(mapProp + "UV") : 0;
            int maskUv = maskGuid != null ? (int)data.Number(maskProp + "UV") : mapUv;
            if (mapGuid != null && maskGuid != null && mapUv != maskUv)
            {
                warnings.Add($"{label} emission map and mask use different UV channels and could not be combined.");
                continue;
            }
            int layerUv = mapGuid != null ? mapUv : maskUv;
            if (layerUv < 0 || layerUv > 3)
            {
                warnings.Add($"{label} static emission uses generated UV coordinates and was skipped.");
                continue;
            }
            if (commonUv == null) commonUv = layerUv;
            else if (commonUv != layerUv)
            {
                warnings.Add($"{label} emission uses UV{layerUv} instead of UV{commonUv} and was skipped.");
                continue;
            }

            var color = data.Color("_EmissionColor" + suffix, (1f, 1f, 1f, 1f));
            float strength = MathF.Max(0f, data.Number("_EmissionStrength" + suffix, 1f));
            var hdr = (
                MathF.Max(0f, color.r * strength),
                MathF.Max(0f, color.g * strength),
                MathF.Max(0f, color.b * strength));

            var mapSt = mapGuid != null && data.Textures.TryGetValue(mapProp, out var mapTex)
                ? LayerUvTransform.FromUnitySt(mapTex.sx, mapTex.sy, mapTex.ox, mapTex.oy)
                : LayerUvTransform.Identity;
            var maskSt = maskGuid != null && data.Textures.TryGetValue(maskProp, out var maskTex)
                ? LayerUvTransform.FromUnitySt(maskTex.sx, maskTex.sy, maskTex.ox, maskTex.oy)
                : LayerUvTransform.Identity;
            int channel = Math.Clamp((int)data.Number(maskProp + "Channel"), 0, 3);
            bool invert = data.Enabled(maskProp + "Invert");

            layers.Add(new EmissionLayerContribution(mapGuid, mapSt, maskGuid, maskSt, false, channel, invert, hdr));
        }

        return new MultiEmissionPlan(
            Array.AsReadOnly(layers.ToArray()),
            commonUv ?? 0,
            layers.Count > 0,
            Array.AsReadOnly(warnings.ToArray()));
    }

    internal (float r, float g, float b) EvaluateNormalized(
        float uImg, float vImg, Func<string, float, float, (float r, float g, float b, float a)> sample)
    {
        float sumR = 0f, sumG = 0f, sumB = 0f;
        for (int i = 0; i < Layers.Count; i++)
        {
            var layer = Layers[i];
            float r = layer.LinearHdrColor.r;
            float g = layer.LinearHdrColor.g;
            float b = layer.LinearHdrColor.b;

            if (layer.MapGuid != null)
            {
                var (mu, mv, _) = layer.MapTransform.TransformImageUv(uImg, vImg);
                var mc = sample(layer.MapGuid, mu, mv);
                r *= mc.r * mc.a;
                g *= mc.g * mc.a;
                b *= mc.b * mc.a;
            }

            if (layer.MaskGuid != null)
            {
                var (ku, kv, _) = layer.MaskTransform.TransformImageUv(uImg, vImg);
                var kc = sample(layer.MaskGuid, ku, kv);
                if (layer.MaskUsesColorAlpha)
                {
                    r *= kc.r * kc.a;
                    g *= kc.g * kc.a;
                    b *= kc.b * kc.a;
                }
                else
                {
                    float scalar = layer.MaskChannel switch
                    {
                        0 => kc.r,
                        1 => kc.g,
                        2 => kc.b,
                        _ => kc.a
                    };
                    if (layer.MaskInvert) scalar = 1f - scalar;
                    scalar = Math.Clamp(scalar, 0f, 1f);
                    r *= scalar;
                    g *= scalar;
                    b *= scalar;
                }
            }

            sumR += r;
            sumG += g;
            sumB += b;
        }

        return (
            OutputHdrScale.r > 1e-6f ? Math.Clamp(sumR / OutputHdrScale.r, 0f, 1f) : 0f,
            OutputHdrScale.g > 1e-6f ? Math.Clamp(sumG / OutputHdrScale.g, 0f, 1f) : 0f,
            OutputHdrScale.b > 1e-6f ? Math.Clamp(sumB / OutputHdrScale.b, 0f, 1f) : 0f);
    }
}
