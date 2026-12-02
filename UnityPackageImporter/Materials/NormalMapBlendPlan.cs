#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityPackageImporter.Models;

namespace UnityPackageImporter.Materials;

internal sealed class NormalMapBlendPlan
{
    private readonly string? primaryGuid;
    private readonly LayerUvTransform primaryTransform;
    private readonly float primaryScale;
    private readonly string secondaryGuid;
    private readonly LayerUvTransform secondaryTransform;
    private readonly float secondaryScale;
    private readonly string? maskGuid;
    private readonly LayerUvTransform maskTransform;
    private readonly int maskChannel;

    internal bool NeedsBake { get; }
    internal int Uv { get; }
    internal string? FallbackGuid { get; }
    internal IReadOnlyList<string> RequiredGuids { get; }
    internal IReadOnlyList<string> Warnings { get; }
    internal string Key { get; }

    private NormalMapBlendPlan(
        bool needsBake,
        int uv,
        string? primaryGuid,
        LayerUvTransform primaryTransform,
        float primaryScale,
        string secondaryGuid,
        LayerUvTransform secondaryTransform,
        float secondaryScale,
        string? maskGuid,
        LayerUvTransform maskTransform,
        int maskChannel,
        IReadOnlyList<string> warnings)
    {
        NeedsBake = needsBake;
        Uv = uv;
        this.primaryGuid = primaryGuid;
        this.primaryTransform = primaryTransform;
        this.primaryScale = primaryScale;
        this.secondaryGuid = secondaryGuid;
        this.secondaryTransform = secondaryTransform;
        this.secondaryScale = secondaryScale;
        this.maskGuid = maskGuid;
        this.maskTransform = maskTransform;
        this.maskChannel = maskChannel;
        FallbackGuid = primaryGuid ?? (string.IsNullOrEmpty(secondaryGuid) ? null : secondaryGuid);
        Warnings = warnings;

        var guids = new List<string>();
        void AddGuid(string? g)
        {
            if (!string.IsNullOrWhiteSpace(g) && !guids.Contains(g, StringComparer.OrdinalIgnoreCase))
                guids.Add(g);
        }
        if (needsBake)
        {
            AddGuid(primaryGuid);
            AddGuid(secondaryGuid);
            AddGuid(maskGuid);
        }
        RequiredGuids = Array.AsReadOnly(guids.ToArray());

        Key = string.Create(CultureInfo.InvariantCulture,
            $"normblend-v1:{(NeedsBake ? 1 : 0)}:{Uv}:{primaryGuid?.ToLowerInvariant() ?? ""}:{primaryTransform.Key}:{primaryScale:R}:{secondaryGuid.ToLowerInvariant()}:{secondaryTransform.Key}:{secondaryScale:R}:{maskGuid?.ToLowerInvariant() ?? ""}:{maskTransform.Key}:{maskChannel}");
    }

    internal static NormalMapBlendPlan CreateLilToon(UnityMaterialData data)
    {
        var warnings = new List<string>();
        string? bumpGuid = data.Enabled("_UseBumpMap") ? data.Texture("_BumpMap") : null;
        string? bump2Guid = data.Enabled("_UseBump2ndMap") ? data.Texture("_Bump2ndMap") : null;
        string? maskGuid = data.Texture("_Bump2ndScaleMask");

        bool active = bump2Guid != null && (bumpGuid != null || maskGuid != null);
        if (!active)
        {
            return new NormalMapBlendPlan(false, 0, bumpGuid, LayerUvTransform.Identity, 1f, "", LayerUvTransform.Identity, 1f, null, LayerUvTransform.Identity, 0, Array.Empty<string>());
        }

        int secondUv = (int)data.Number("_Bump2ndMap_UVMode");
        if (secondUv != 0)
        {
            warnings.Add($"Second normal map uses UV/projection mode {secondUv} and was not blended onto UV0.");
            return new NormalMapBlendPlan(false, 0, bumpGuid, LayerUvTransform.Identity, 1f, "", LayerUvTransform.Identity, 1f, null, LayerUvTransform.Identity, 0, Array.AsReadOnly(warnings.ToArray()));
        }

        var st1 = bumpGuid != null && data.Textures.TryGetValue("_BumpMap", out var t1)
            ? LayerUvTransform.FromUnitySt(t1.sx, t1.sy, t1.ox, t1.oy)
            : LayerUvTransform.Identity;
        var st2 = data.Textures.TryGetValue("_Bump2ndMap", out var t2)
            ? LayerUvTransform.FromUnitySt(t2.sx, t2.sy, t2.ox, t2.oy)
            : LayerUvTransform.Identity;
        var maskSt = LayerUvTransform.Identity;
        if (maskGuid != null && data.Textures.TryGetValue("_Bump2ndScaleMask", out var tm))
        {
            var mainSt = data.Textures.TryGetValue("_MainTex", out var mt)
                ? LayerUvTransform.FromUnitySt(mt.sx, mt.sy, mt.ox, mt.oy)
                : LayerUvTransform.Identity;
            maskSt = LayerUvTransform.FromUnitySt(tm.sx, tm.sy, tm.ox, tm.oy).ComposeAfter(mainSt);
        }

        return new NormalMapBlendPlan(
            true, 0,
            bumpGuid, st1, data.Number("_BumpScale", 1f),
            bump2Guid!, st2, data.Number("_Bump2ndScale", 1f),
            maskGuid, maskSt, 0,
            Array.AsReadOnly(warnings.ToArray()));
    }

    internal static NormalMapBlendPlan CreatePoiyomiToon(UnityMaterialData data)
    {
        var warnings = new List<string>();
        string? bumpGuid = data.Texture("_BumpMap");
        int bumpUv = (int)data.Number("_BumpMapUV");
        string? detailGuid = data.Enabled("_DetailEnabled") ? data.Texture("_DetailNormalMap") : null;
        if (detailGuid == null)
        {
            return new NormalMapBlendPlan(false, bumpUv, bumpGuid, LayerUvTransform.Identity, 1f, "", LayerUvTransform.Identity, 1f, null, LayerUvTransform.Identity, 1, Array.Empty<string>());
        }

        int detailUv = (int)data.Number("_DetailNormalMapUV");
        if (detailUv != bumpUv)
        {
            warnings.Add($"Detail normal map uses UV{detailUv} instead of main normal UV{bumpUv} and was not blended.");
            return new NormalMapBlendPlan(false, bumpUv, bumpGuid, LayerUvTransform.Identity, 1f, "", LayerUvTransform.Identity, 1f, null, LayerUvTransform.Identity, 1, Array.AsReadOnly(warnings.ToArray()));
        }

        string? maskGuid = null;
        var maskSt = LayerUvTransform.Identity;
        if (data.Texture("_DetailMask") is string rawMask)
        {
            int maskUv = (int)data.Number("_DetailMaskUV");
            if (maskUv != bumpUv)
                warnings.Add($"Poiyomi detail normal mask uses UV{maskUv} instead of UV{bumpUv} and was skipped.");
            else
            {
                maskGuid = rawMask;
                var mst = data.Textures["_DetailMask"];
                maskSt = LayerUvTransform.FromUnitySt(mst.sx, mst.sy, mst.ox, mst.oy);
            }
        }

        var st1 = bumpGuid != null && data.Textures.TryGetValue("_BumpMap", out var t1)
            ? LayerUvTransform.FromUnitySt(t1.sx, t1.sy, t1.ox, t1.oy)
            : LayerUvTransform.Identity;
        var st2 = data.Textures.TryGetValue("_DetailNormalMap", out var t2)
            ? LayerUvTransform.FromUnitySt(t2.sx, t2.sy, t2.ox, t2.oy)
            : LayerUvTransform.Identity;

        return new NormalMapBlendPlan(
            true, bumpUv,
            bumpGuid, st1, data.Number("_BumpScale", 1f),
            detailGuid, st2, data.Number("_DetailNormalMapScale", 1f),
            maskGuid, maskSt, 1,
            Array.AsReadOnly(warnings.ToArray()));
    }

    internal (float r, float g, float b, float a) Evaluate(
        float uImg, float vImg, Func<string, float, float, (float r, float g, float b, float a)> sample)
    {
        var n1 = (x: 0f, y: 0f, z: 1f);
        if (primaryGuid != null)
        {
            var (u1, v1, _) = primaryTransform.TransformImageUv(uImg, vImg);
            n1 = UnpackNormal(sample(primaryGuid, u1, v1), primaryScale);
        }

        float mask = 1f;
        if (maskGuid != null)
        {
            var (um, vm, inMask) = maskTransform.TransformImageUv(uImg, vImg);
            var mc = inMask ? sample(maskGuid, um, vm) : (r: 0f, g: 0f, b: 0f, a: 0f);
            mask = Math.Clamp(maskChannel == 1 ? mc.g : mc.r, 0f, 1f);
        }

        var (u2, v2, _) = secondaryTransform.TransformImageUv(uImg, vImg);
        var n2 = UnpackNormal(sample(secondaryGuid, u2, v2), secondaryScale * mask);

        var t = (x: n1.x, y: n1.y, z: n1.z + 1f);
        var u = (x: -n2.x, y: -n2.y, z: n2.z);
        float d = t.x * u.x + t.y * u.y + t.z * u.z;
        float rx = t.x * d - u.x * t.z;
        float ry = t.y * d - u.y * t.z;
        float rz = t.z * d - u.z * t.z;
        float len = MathF.Sqrt(rx * rx + ry * ry + rz * rz);
        if (len > 1e-6f)
        {
            rx /= len;
            ry /= len;
            rz /= len;
        }
        else
        {
            rx = 0f;
            ry = 0f;
            rz = 1f;
        }

        return (
            Math.Clamp(rx * 0.5f + 0.5f, 0f, 1f),
            Math.Clamp(ry * 0.5f + 0.5f, 0f, 1f),
            Math.Clamp(rz * 0.5f + 0.5f, 0f, 1f),
            1f);
    }

    private static (float x, float y, float z) UnpackNormal((float r, float g, float b, float a) texel, float scale)
    {
        float x = (texel.r * 2f - 1f) * scale;
        float y = (texel.g * 2f - 1f) * scale;
        float z = MathF.Max(0.0001f, texel.b * 2f - 1f);
        float len = MathF.Sqrt(x * x + y * y + z * z);
        return len > 1e-6f ? (x / len, y / len, z / len) : (0f, 0f, 1f);
    }
}
