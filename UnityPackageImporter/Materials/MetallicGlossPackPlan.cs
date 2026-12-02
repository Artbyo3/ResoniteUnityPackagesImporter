#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityPackageImporter.Models;

namespace UnityPackageImporter.Materials;

internal sealed class MetallicGlossPackPlan
{
    private readonly string? metallicGuid;
    private readonly LayerUvTransform metallicTransform;
    private readonly string? smoothnessGuid;
    private readonly LayerUvTransform smoothnessTransform;

    internal bool NeedsPack { get; }
    internal IReadOnlyList<string> RequiredGuids { get; }
    internal string Key { get; }

    private MetallicGlossPackPlan(
        bool needsPack,
        string? metallicGuid,
        LayerUvTransform metallicTransform,
        string? smoothnessGuid,
        LayerUvTransform smoothnessTransform)
    {
        NeedsPack = needsPack;
        this.metallicGuid = metallicGuid;
        this.metallicTransform = metallicTransform;
        this.smoothnessGuid = smoothnessGuid;
        this.smoothnessTransform = smoothnessTransform;

        var guids = new List<string>();
        if (needsPack)
        {
            if (metallicGuid != null) guids.Add(metallicGuid);
            if (smoothnessGuid != null && !guids.Contains(smoothnessGuid, StringComparer.OrdinalIgnoreCase))
                guids.Add(smoothnessGuid);
        }
        RequiredGuids = Array.AsReadOnly(guids.ToArray());

        Key = string.Create(CultureInfo.InvariantCulture,
            $"mgpack-v1:{(NeedsPack ? 1 : 0)}:{metallicGuid?.ToLowerInvariant() ?? ""}:{metallicTransform.Key}:{smoothnessGuid?.ToLowerInvariant() ?? ""}:{smoothnessTransform.Key}");
    }

    internal static MetallicGlossPackPlan CreateLilToon(UnityMaterialData data)
    {
        if (!data.Enabled("_UseReflection") || data.Texture("_MetallicGlossMap") != null)
        {
            return new MetallicGlossPackPlan(false, null, LayerUvTransform.Identity, null, LayerUvTransform.Identity);
        }

        string? metallic = data.Texture("_MetallicMap");
        string? smoothness = data.Texture("_SmoothnessTex");
        if (metallic == null && smoothness == null)
        {
            return new MetallicGlossPackPlan(false, null, LayerUvTransform.Identity, null, LayerUvTransform.Identity);
        }

        var mst = metallic != null && data.Textures.TryGetValue("_MetallicMap", out var mt)
            ? LayerUvTransform.FromUnitySt(mt.sx, mt.sy, mt.ox, mt.oy)
            : LayerUvTransform.Identity;
        var sst = smoothness != null && data.Textures.TryGetValue("_SmoothnessTex", out var st)
            ? LayerUvTransform.FromUnitySt(st.sx, st.sy, st.ox, st.oy)
            : LayerUvTransform.Identity;

        return new MetallicGlossPackPlan(true, metallic, mst, smoothness, sst);
    }

    internal (float r, float g, float b, float a) Evaluate(
        float uImg, float vImg, Func<string, float, float, (float r, float g, float b, float a)> sample)
    {
        float metallic = 1f;
        if (metallicGuid != null)
        {
            var (mu, mv, _) = metallicTransform.TransformImageUv(uImg, vImg);
            metallic = Math.Clamp(sample(metallicGuid, mu, mv).r, 0f, 1f);
        }

        float smoothness = 1f;
        if (smoothnessGuid != null)
        {
            var (su, sv, _) = smoothnessTransform.TransformImageUv(uImg, vImg);
            smoothness = Math.Clamp(sample(smoothnessGuid, su, sv).r, 0f, 1f);
        }

        return (metallic, smoothness, 1f, 1f);
    }
}
