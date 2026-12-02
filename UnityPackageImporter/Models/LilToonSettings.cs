// Conversion rules adapted from Resonite.UnitySDK's LilToonXiexeConverter.
// Copyright (c) 2026 Yellow Dog Man Studios. MIT; see THIRD_PARTY_NOTICES.md.
#nullable enable
using System;

namespace UnityPackageImporter.Models;

internal enum ToonBlend { Opaque, Cutout, Alpha, Additive }


internal static class LilToonSettings
{
    public static ToonBlend Blend(UnityMaterialData data, string? shaderName)
    {
        string leaf = shaderName?[(shaderName.LastIndexOf('/') + 1)..] ?? "";
        if (leaf.Contains("Multi", StringComparison.OrdinalIgnoreCase))
            return (int)data.Number("_TransparentMode") switch
            {
                1 or 5 => ToonBlend.Cutout,
                2 or 3 or 4 => ToonBlend.Alpha,
                6 => ToonBlend.Additive,
                _ => ToonBlend.Opaque
            };
        if (leaf.Contains("Refraction", StringComparison.OrdinalIgnoreCase)) return ToonBlend.Alpha;
        if (leaf.Contains("Cutout", StringComparison.OrdinalIgnoreCase)) return ToonBlend.Cutout;
        if (leaf.Contains("Transparent", StringComparison.OrdinalIgnoreCase) ||
            leaf.Contains("Overlay", StringComparison.OrdinalIgnoreCase) ||
            leaf.Contains("Fur", StringComparison.OrdinalIgnoreCase) ||
            (shaderName?.Contains("/[Optional] FurOnly/", StringComparison.OrdinalIgnoreCase) ?? false))
            return ToonBlend.Alpha;
        if (leaf.Contains("Gem", StringComparison.OrdinalIgnoreCase)) return ToonBlend.Additive;


        if (string.IsNullOrEmpty(shaderName))
            return data.RenderType switch
            {
                "TransparentCutout" => ToonBlend.Cutout,
                "Transparent" => ToonBlend.Alpha,
                _ => ToonBlend.Opaque
            };
        return ToonBlend.Opaque;
    }

    public static string? NormalProperty(UnityMaterialData data) =>
        data.Enabled("_UseBumpMap") ? "_BumpMap" :
        data.Enabled("_UseBump2ndMap") ? "_Bump2ndMap" : null;

    public static bool MatcapSupported(UnityMaterialData data) =>
        data.Enabled("_UseMatCap") && data.Number("_MatCapBlendMode") == 1 && data.Texture("_MatCapBlendMask") == null;

    public static bool OutlineEnabled(UnityMaterialData data, string? shaderName) =>
        data.Enabled("_UseOutline") || (shaderName?.Contains("Outline", StringComparison.OrdinalIgnoreCase) ?? false);

    public static float EmissionStrength(UnityMaterialData data) =>
        Math.Clamp(data.Number("_EmissionBlend", 1), 0, 1) *
        (1 - 0.625f * Math.Clamp(data.Number("_EmissionFluorescence"), 0, 1));

    public static float Emission2ndStrength(UnityMaterialData data) =>
        Math.Clamp(data.Number("_Emission2ndBlend", 1), 0, 1) *
        (1 - 0.625f * Math.Clamp(data.Number("_Emission2ndFluorescence"), 0, 1));

    public static bool NeedsMainBake(UnityMaterialData data) =>
        data.Enabled("_UseMain2ndTex") || data.Enabled("_UseMain3rdTex") ||
        data.Enabled("_MainGradationStrength") ||
        data.Color("_MainTexHSVG", (0, 1, 1, 1)) != (0f, 1f, 1f, 1f) ||
        (data.Enabled("_AlphaMaskMode") && data.Texture("_AlphaMask") != null);

    public static LilToonRimSettings Rim(UnityMaterialData data)
    {
        if (data.Enabled("_UseRim"))
        {
            var color = data.Color("_RimColor", (1f, 1f, 1f, 1f));
            float intensity = Math.Clamp(color.a, 0f, 1f) * Math.Clamp(data.Number("_RimBlend", 1f), 0f, 1f);
            float albedoTint = Math.Clamp(data.Number("_RimMainStrength", 0f), 0f, 1f);
            float attenuation = Math.Clamp(data.Number("_RimEnableLighting", 1f), 0f, 1f);
            float sharpness = Math.Clamp(data.Number("_RimBlur", 0.1f), 0f, 1f);
            float border = Math.Clamp(data.Number("_RimBorder", 0.5f), 0.01f, 1f);
            float power = MathF.Max(0.5f, data.Number("_RimFresnelPower", 3f));
            float range = Math.Clamp(MathF.Pow(border, 1f / power), 0.05f, 0.99f);
            string? warning = null;
            if (data.Texture("_RimColorTex") != null && data.Enabled("_UseBacklight"))
                warning = "Rim color texture and simultaneous backlight are approximated on XiexeToonMaterial.";
            else if (data.Texture("_RimColorTex") != null)
                warning = "Rim color texture is approximated using _RimColor on XiexeToonMaterial.";
            else if (data.Enabled("_UseBacklight"))
                warning = "Backlight is omitted when rim lighting is active because XiexeToonMaterial has a single rim channel.";
            return new(true, (color.r, color.g, color.b, 1f), intensity, range, sharpness, albedoTint, 0.1f, attenuation, warning);
        }
        if (data.Enabled("_UseBacklight"))
        {
            var color = data.Color("_BacklightColor", (0.85f, 0.8f, 1f, 1f));
            float intensity = Math.Clamp(color.a, 0f, 1f);
            float albedoTint = Math.Clamp(data.Number("_BacklightMainStrength", 0f), 0f, 1f);
            float sharpness = Math.Clamp(data.Number("_BacklightBlur", 0.05f), 0f, 1f);
            float border = data.Number("_BacklightBorder", 0.35f);
            float range = Math.Clamp(1f - border * 0.5f, 0.05f, 0.99f);
            return new(true, (color.r, color.g, color.b, 1f), intensity, range, sharpness, albedoTint, 0.1f, 1f,
                "lilToon backlight is approximated using rim lighting on XiexeToonMaterial.");
        }
        return default;
    }

    public static LilToonReflectionSettings Reflection(UnityMaterialData data)
    {
        if (!data.Enabled("_UseReflection")) return default;
        float metallic = Math.Clamp(data.Number("_Metallic", 0f), 0f, 1f);
        float smoothness = Math.Clamp(data.Number("_Smoothness", 1f), 0f, 1f);
        float reflectivity = Math.Clamp(data.Number("_Reflectance", 0.04f), 0f, 1f);
        bool applySpecular = data.Number("_ApplySpecular", 1f) != 0f;
        bool applyReflection = data.Number("_ApplyReflection", 1f) != 0f;
        float specularIntensity = applySpecular ? 100f * smoothness : 0f;
        float specularArea = Math.Clamp(1f - data.Number("_SpecularBorder", 0.5f), 0.05f, 1f);
        float glossiness = applyReflection ? smoothness : 0f;
        return new(true, metallic, smoothness, reflectivity, specularIntensity, specularArea, glossiness);
    }

    public static LilToonMatcapResult MatcapApproximation(UnityMaterialData data)
    {
        if (!data.Enabled("_UseMatCap"))
        {
            return data.Enabled("_UseMatCap2nd")
                ? new(LilToonMatcapSupport.Unsupported, 0f, "Second MatCap layer is not natively supported by XiexeToonMaterial.")
                : new(LilToonMatcapSupport.Disabled, 0f, null);
        }
        if (data.Texture("_MatCapBlendMask") != null)
            return new(LilToonMatcapSupport.Unsupported, 0f, "Masked MatCap cannot be restricted natively on XiexeToonMaterial and was skipped to avoid tinting the whole surface.");
        int blendMode = (int)data.Number("_MatCapBlendMode");
        string? secondWarn = data.Enabled("_UseMatCap2nd") ? " Second MatCap layer was skipped." : null;
        if (blendMode == 1)
            return new(LilToonMatcapSupport.AdditiveExact, 1f, secondWarn?.TrimStart());
        if (blendMode == 2)
            return new(LilToonMatcapSupport.ScreenApproximate, 0.75f, "Screen-blend MatCap is approximated as additive on XiexeToonMaterial." + (secondWarn ?? ""));
        return new(LilToonMatcapSupport.Unsupported, 0f, "Only additive or screen unmasked MatCap is supported on XiexeToonMaterial." + (secondWarn ?? ""));
    }
}

internal enum LilToonMatcapSupport { Disabled, AdditiveExact, ScreenApproximate, Unsupported }

internal readonly record struct LilToonMatcapResult(LilToonMatcapSupport Support, float IntensityScale, string? Warning);

internal readonly record struct LilToonRimSettings(
    bool Enabled,
    (float r, float g, float b, float a) Color,
    float Intensity,
    float Range,
    float Sharpness,
    float AlbedoTint,
    float Threshold,
    float AttenuationEffect,
    string? Warning);

internal readonly record struct LilToonReflectionSettings(
    bool Enabled,
    float Metallic,
    float Smoothness,
    float Reflectivity,
    float SpecularIntensity,
    float SpecularArea,
    float Glossiness);
