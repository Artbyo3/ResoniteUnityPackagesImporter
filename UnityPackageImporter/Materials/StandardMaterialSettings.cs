#nullable enable
using System;
using UnityPackageImporter.Models;

namespace UnityPackageImporter.Materials;

internal enum StandardBlend { Opaque, Cutout, Alpha, Transparent }

internal static class StandardMaterialSettings
{
    internal static StandardBlend Blend(UnityMaterialData data)
    {
        if (data.Numbers.TryGetValue("_Mode", out float mode))
        {
            return (int)mode switch
            {
                1 => StandardBlend.Cutout,
                2 => StandardBlend.Alpha,
                3 => StandardBlend.Transparent,
                _ => StandardBlend.Opaque
            };
        }

        if (data.Numbers.TryGetValue("_Surface", out float surface))
        {
            if (surface != 0f) return StandardBlend.Transparent;
            return data.Enabled("_AlphaClip") ? StandardBlend.Cutout : StandardBlend.Opaque;
        }

        return data.RenderType switch
        {
            "TransparentCutout" => StandardBlend.Cutout,
            "Transparent" => StandardBlend.Alpha,
            _ => StandardBlend.Opaque
        };
    }

    internal static float Smoothness(UnityMaterialData data, bool hasMetallicMap)
    {
        if (hasMetallicMap && data.Numbers.TryGetValue("_GlossMapScale", out float glossScale))
            return Math.Clamp(glossScale, 0f, 1f);
        if (data.Numbers.TryGetValue("_Smoothness", out float smoothness))
            return Math.Clamp(smoothness, 0f, 1f);
        if (data.Numbers.TryGetValue("_Glossiness", out float glossiness))
            return Math.Clamp(glossiness, 0f, 1f);
        return 0.5f;
    }

    internal static bool EmissionEnabled(UnityMaterialData data)
    {
        if (data.Keywords.Contains("_EMISSION")) return true;
        var em = data.Color("_EmissionColor", (0f, 0f, 0f, 1f));
        bool nonBlack = MathF.Abs(em.r) > 1e-5f || MathF.Abs(em.g) > 1e-5f || MathF.Abs(em.b) > 1e-5f;
        if (data.Texture("_EmissionMap") != null) return nonBlack;
        return !data.Numbers.ContainsKey("_Mode") && !data.Numbers.ContainsKey("_Surface") && nonBlack;
    }

    internal static (float r, float g, float b, float a) AlbedoColor(UnityMaterialData data) =>
        data.Color("_Color", data.Color("_BaseColor", (1f, 1f, 1f, 1f)));
}
