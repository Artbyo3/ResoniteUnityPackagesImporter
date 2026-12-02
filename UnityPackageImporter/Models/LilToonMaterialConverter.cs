// Runtime adaptation of Resonite.UnitySDK LilToonXiexeConverter.
// Copyright (c) 2026 Yellow Dog Man Studios. MIT; see THIRD_PARTY_NOTICES.md.
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Elements.Core;
using FrooxEngine;
using Renderite.Shared;
using UnityPackageImporter.Materials;
using UnityPackageImporter.Materials.LilToon;

namespace UnityPackageImporter.Models;

internal static class LilToonMaterialConverter
{
    internal static async Task<XiexeToonMaterial> ConvertAsync(
        FileImportHelperTaskMaterial owner, UnityMaterialData data, string shaderName, bool generic = false)
    {
        await default(ToWorld);
        owner.importer.Session?.Check();
        var toon = owner.matslot.GetComponentOrAttach<XiexeToonMaterial>();
        toon.Saturation.Value = 1;
        toon.Color.Value = Color(data.Color("_Color", data.Color("_BaseColor", (1, 1, 1, 1))), ColorProfile.sRGB);
        toon.BlendMode.Value = LilToonSettings.Blend(data, generic ? null : shaderName) switch
        {
            ToonBlend.Cutout => BlendMode.Cutout,
            ToonBlend.Alpha => BlendMode.Alpha,
            ToonBlend.Additive => BlendMode.Additive,
            _ => BlendMode.Opaque
        };
        toon.AlphaClip.Value = data.Number("_Cutoff", 0.5f);
        toon.ZWrite.Value = data.Number("_ZWrite", 1) > 0 ? ZWrite.On : ZWrite.Off;
        toon.Culling.Value = (Culling)(int)data.Number("_Cull", 2);
        toon.ColorMask.Value = (ColorMask)(int)data.Number("_ColorMask", 15);
        toon.RenderQueue.Value = data.RenderQueue;
        toon.ShadowRim.Value = colorX.White;
        toon.RimIntensity.Value = 0;
        toon.EmissionColor.Value = colorX.Black;
        toon.SpecularIntensity.Value = 0;
        toon.Metallic.Value = 0;
        toon.Glossiness.Value = 0;
        toon.Reflectivity.Value = 1;
        toon.Outline.Value = XiexeToonMaterial.OutlineStyle.None;
        toon.ShadowRamp.Target = null;
        toon.MainTexture.Target = null;
        toon.NormalMap.Target = null;
        toon.EmissionMap.Target = null;
        toon.Matcap.Target = null;
        toon.OcclusionMap.Target = null;
        toon.OutlineMask.Target = null;
        toon.ShadowRampMask.Target = null;
        toon.MetallicGlossMap.Target = null;

        string main = new[] { "_MainTex", "_BaseMap", "_MainTexture", "_1st_ShadeMap" }
            .FirstOrDefault(property => data.Texture(property) != null);
        if (!generic)
        {
            var mainPlan = MainTextureBakePlan.CreateLilToon(data, main);
            foreach (string warning in mainPlan.Warnings) Warn(warning);
            if (mainPlan.NeedsBake && mainPlan.RequiredGuids.Count > 0)
            {
                await BakedTextureImporter.AssignAsync(
                    owner,
                    mainPlan.RequiredGuids,
                    mainPlan.Key,
                    (paths, destination, check) => TextureCompositionBaker.BakeMain(mainPlan, paths, destination, check),
                    toon.MainTexture,
                    "Baked lilToon main texture",
                    fallbackGuid: mainPlan.BaseTextureGuid);
                await default(ToWorld);
                owner.importer.Session?.Check();
                toon.MainTextureScale.Value = new float2(mainPlan.OutputScaleX, mainPlan.OutputScaleY);
                toon.MainTextureOffset.Value = new float2(mainPlan.OutputOffsetX, mainPlan.OutputOffsetY);
                if (mainPlan.BakeBaseColor) toon.Color.Value = colorX.White;
            }
            else if (main != null)
            {
                await Texture(main, toon.MainTexture, toon.MainTextureScale, toon.MainTextureOffset);
            }
        }
        else if (main != null)
        {
            await Texture(main, toon.MainTexture, toon.MainTextureScale, toon.MainTextureOffset);
        }

        if (!generic)
        {
            var normalPlan = NormalMapBlendPlan.CreateLilToon(data);
            foreach (string warning in normalPlan.Warnings) Warn(warning);
            if (normalPlan.NeedsBake)
            {
                await BakedTextureImporter.AssignAsync(
                    owner,
                    normalPlan.RequiredGuids,
                    normalPlan.Key,
                    (paths, destination, check) => TextureCompositionBaker.BakeNormal(normalPlan, paths, destination, check),
                    toon.NormalMap,
                    "Blended lilToon normal map",
                    isNormalMap: true,
                    linear: true,
                    fallbackGuid: normalPlan.FallbackGuid);
                await default(ToWorld);
                owner.importer.Session?.Check();
                toon.NormalScale.Value = 1f;
                toon.NormalMapScale.Value = new float2(1, 1);
                toon.NormalMapOffset.Value = new float2(0, 0);
                toon.NormalUV.Value = normalPlan.Uv;
            }
            else
            {
                string normal = LilToonSettings.NormalProperty(data);
                if (normal != null)
                {
                    await Texture(normal, toon.NormalMap, toon.NormalMapScale, toon.NormalMapOffset);
                    await default(ToWorld);
                    toon.NormalScale.Value = data.Number(normal == "_Bump2ndMap" ? "_Bump2ndScale" : "_BumpScale", 1);
                    toon.NormalUV.Value = normal == "_Bump2ndMap" ? (int)data.Number("_Bump2ndMap_UVMode") : 0;
                }
            }
        }
        else
        {
            if (data.Texture("_BumpMap") != null)
            {
                await Texture("_BumpMap", toon.NormalMap, toon.NormalMapScale, toon.NormalMapOffset);
                await default(ToWorld);
                toon.NormalScale.Value = data.Number("_BumpScale", 1);
                toon.NormalUV.Value = 0;
            }
        }

        if (generic)
        {
            await Texture("_EmissionMap", toon.EmissionMap, toon.EmissionMapScale, toon.EmissionMapOffset);
            await default(ToWorld);
            var emission = data.Color("_EmissionColor", (0, 0, 0, 1));
            toon.EmissionColor.Value = Color((emission.r * emission.a, emission.g * emission.a, emission.b * emission.a, 1), ColorProfile.Linear);
            toon.EmissionUV.Value = (int)data.Number("_EmissionMap_UVMode");
        }
        else if (data.Enabled("_UseEmission") || data.Enabled("_UseEmission2nd"))
        {
            var singlePlan = data.Enabled("_UseEmission") && !data.Enabled("_UseEmission2nd")
                ? LilToonEmissionPlan.Create(data) : null;
            if (singlePlan != null && singlePlan.UnsupportedReason == null)
            {
                await EmissionTextureImporter.AssignAsync(owner, singlePlan, toon.EmissionMap);
                await default(ToWorld);
                owner.importer.Session?.Check();
                toon.EmissionUV.Value = singlePlan.Uv;
                var input = singlePlan.Inputs.Count == 0 ? null : singlePlan.Inputs[0];
                toon.EmissionMapScale.Value = input == null ? new float2(1, 1) : new float2(input.ScaleX, input.ScaleY);
                toon.EmissionMapOffset.Value = input == null ? new float2(0, 0) : new float2(input.OffsetX, input.OffsetY);
                var emission = data.Color("_EmissionColor", (0, 0, 0, 1));
                float strength = LilToonSettings.EmissionStrength(data) * emission.a;
                toon.EmissionColor.Value = Color((emission.r * strength, emission.g * strength, emission.b * strength, 1), ColorProfile.Linear);
            }
            else
            {
                var multiPlan = MultiEmissionPlan.CreateLilToon(data);
                foreach (string warning in multiPlan.Warnings) Warn(warning);
                if (multiPlan.RequiresBake)
                {
                    var hdr = multiPlan.OutputHdrScale;
                    await BakedTextureImporter.AssignAsync(
                        owner,
                        multiPlan.RequiredGuids,
                        multiPlan.Key,
                        (paths, destination, check) => TextureCompositionBaker.BakeMultiEmission(multiPlan, paths, destination, check),
                        toon.EmissionMap,
                        "Baked lilToon multi-layer emission",
                        setReady: ready => toon.EmissionColor.Value = ready
                            ? Color((hdr.r, hdr.g, hdr.b, 1), ColorProfile.Linear)
                            : colorX.Black);
                    await default(ToWorld);
                    owner.importer.Session?.Check();
                    toon.EmissionUV.Value = multiPlan.Uv;
                    toon.EmissionMapScale.Value = new float2(1, 1);
                    toon.EmissionMapOffset.Value = new float2(0, 0);
                }
                else if (multiPlan.HasEmission)
                {
                    var hdr = multiPlan.OutputHdrScale;
                    toon.EmissionColor.Value = Color((hdr.r, hdr.g, hdr.b, 1), ColorProfile.Linear);
                }
            }
        }

        if (!generic)
        {
            var matcap = LilToonSettings.MatcapApproximation(data);
            if (matcap.Warning != null) Warn(matcap.Warning);
            if (matcap.Support is LilToonMatcapSupport.AdditiveExact or LilToonMatcapSupport.ScreenApproximate)
            {
                await Texture("_MatCapTex", toon.Matcap);
                await default(ToWorld);
                var tint = data.Color("_MatCapColor", (1, 1, 1, 1));
                float strength = data.Number("_MatCapBlend", 1) * tint.a * matcap.IntensityScale;
                toon.MatcapTint.Value = Color((tint.r * strength, tint.g * strength, tint.b * strength, 1), ColorProfile.sRGB);
            }
        }

        if (!generic && LilToonSettings.OutlineEnabled(data, shaderName))
        {
            await Texture("_OutlineWidthMask", toon.OutlineMask);
            var outlineTexAvg = await AverageTextureTintAsync("_OutlineTex", "Outline texture");
            await default(ToWorld);
            owner.importer.Session?.Check();
            toon.Outline.Value = data.Enabled("_OutlineEnableLighting") ? XiexeToonMaterial.OutlineStyle.Lit : XiexeToonMaterial.OutlineStyle.Emissive;
            toon.OutlineWidth.Value = data.Number("_OutlineWidth");
            var oc = data.Color("_OutlineColor", (0, 0, 0, 1));
            if (outlineTexAvg != null)
                oc = (oc.r * outlineTexAvg.Value.r, oc.g * outlineTexAvg.Value.g, oc.b * outlineTexAvg.Value.b, oc.a);
            toon.OutlineColor.Value = Color(oc, ColorProfile.sRGB);
            toon.OutlineAlbedoTint.Value = data.Enabled("_OutlineLitApplyTex");
        }

        if (!generic && data.Enabled("_UseShadow") && data.Number("_AsUnlit") < 0.99f)
        {
            var shadow1Tint = await AverageTextureTintAsync("_ShadowColorTex", "First shadow color texture");
            var shadow2Tint = await AverageTextureTintAsync("_Shadow2ndColorTex", "Second shadow color texture");
            var shadow3Tint = await AverageTextureTintAsync("_Shadow3rdColorTex", "Third shadow color texture");

            await Texture("_ShadowBorderMask", toon.OcclusionMap, toon.OcclusionMapScale, toon.OcclusionMapOffset);
            await default(ToWorld);
            var shadow = data.Color("_ShadowColor", (0.82f, 0.76f, 0.85f, 1));
            if (shadow1Tint != null)
                shadow = (shadow.r * shadow1Tint.Value.r, shadow.g * shadow1Tint.Value.g, shadow.b * shadow1Tint.Value.b, shadow.a);
            float strength = Math.Clamp(data.Number("_ShadowStrength", 1), 0, 1);
            toon.OcclusionColor.Value = Color((1 + (shadow.r - 1) * strength, 1 + (shadow.g - 1) * strength,
                1 + (shadow.b - 1) * strength, 1), ColorProfile.sRGB);
            await Texture("_ShadowStrengthMask", toon.ShadowRampMask, toon.ShadowRampMaskScale, toon.ShadowRampMaskOffset);
            await default(ToBackground);
            string path = LilToonRamp.GetOrCreateFile(
                Path.Combine(Path.GetTempPath(), "ResoniteRamps"),
                data, shadow1Tint, shadow2Tint, shadow3Tint);
            var ramp = await owner.ImportLocalTextureFile(path, "lilToon shadow ramp", clamp: true, mipmaps: false);
            var white = data.Texture("_ShadowStrengthMask") == null
                ? await owner.ImportLocalTextureFile(LilToonRamp.GetWhiteFile(Path.Combine(Path.GetTempPath(), "ResoniteRamps")),
                    "Unmasked lilToon shadows", clamp: true, mipmaps: false) : null;
            await default(ToWorld);
            owner.importer.Session?.Check();
            toon.ShadowRamp.Target = ramp;
            if (white != null) toon.ShadowRampMask.Target = white;
        }
        else if (!generic)
        {
            await default(ToBackground);
            owner.importer.Session?.Check();
            var whiteRamp = await owner.ImportLocalTextureFile(
                LilToonRamp.GetWhiteFile(Path.Combine(Path.GetTempPath(), "ResoniteRamps")),
                "Unlit lilToon flat ramp", clamp: true, mipmaps: false);
            await default(ToWorld);
            owner.importer.Session?.Check();
            toon.ShadowRamp.Target = whiteRamp;
            if (whiteRamp != null) toon.ShadowRampMask.Target = whiteRamp;
        }

        if (!generic)
        {
            var rim = LilToonSettings.Rim(data);
            if (rim.Warning != null) Warn(rim.Warning);
            if (rim.Enabled)
            {
                toon.RimColor.Value = Color(rim.Color, ColorProfile.sRGB);
                toon.RimIntensity.Value = rim.Intensity;
                toon.RimRange.Value = rim.Range;
                toon.RimSharpness.Value = rim.Sharpness;
                toon.RimAlbedoTint.Value = rim.AlbedoTint;
                toon.RimThreshold.Value = rim.Threshold;
                toon.RimAttenuationEffect.Value = rim.AttenuationEffect;
            }

            var reflection = LilToonSettings.Reflection(data);
            if (reflection.Enabled)
            {
                toon.Metallic.Value = reflection.Metallic;
                toon.Glossiness.Value = reflection.Glossiness;
                toon.Reflectivity.Value = reflection.Reflectivity;
                toon.SpecularIntensity.Value = reflection.SpecularIntensity;
                toon.SpecularArea.Value = reflection.SpecularArea;
                if (data.Texture("_MetallicGlossMap") != null)
                {
                    await Texture("_MetallicGlossMap", toon.MetallicGlossMap, toon.MetallicGlossMapScale, toon.MetallicGlossMapOffset);
                }
                else
                {
                    var mgPlan = MetallicGlossPackPlan.CreateLilToon(data);
                    if (mgPlan.NeedsPack)
                    {
                        await BakedTextureImporter.AssignAsync(
                            owner,
                            mgPlan.RequiredGuids,
                            mgPlan.Key,
                            (paths, destination, check) => TextureCompositionBaker.BakeMetallicGloss(mgPlan, paths, destination, check),
                            toon.MetallicGlossMap,
                            "Packed lilToon metallic gloss map",
                            linear: true);
                    }
                }
            }
        }
        else
        {
            await Texture("_MetallicGlossMap", toon.MetallicGlossMap);
            await default(ToWorld);
            toon.Metallic.Value = data.Number("_Metallic");
            toon.Glossiness.Value = data.Number("_Smoothness", 0.5f);
        }

        if (!generic && data.Enabled("_UseAudioLink"))
            Warn("Audio-driven shader behavior is not converted.");
        if (!generic && data.Enabled("_UseGlitter"))
            Warn("Glitter and procedural specular effects are not converted.");
        if (!generic && data.Enabled("_UseParallax"))
            Warn("Parallax interior/depth effects are not converted.");

        await default(ToWorld);
        owner.importer.Session?.Check();
        return toon;

        void Warn(string message)
        {
            string msg = Path.GetFileName(owner.SourceFile) + ": " + message;
            UnityPackageImporter.Warn(msg);
            owner.importer?.RegisterMaterialWarning(owner.MaterialGuid, msg);
        }
        async Task<(float r, float g, float b)?> AverageTextureTintAsync(string property, string label)
        {
            string guid = data.Texture(property);
            if (guid == null) return null;
            await default(ToBackground);
            owner.importer.Session?.Check();
            if (!owner.importer.AssetIDDict.TryGetValue(guid, out string path) || !File.Exists(path)) return null;
            var avg = TextureCompositionBaker.ComputeAverageColor(path, srgb: true, () => owner.importer.Session?.Check());
            if (avg.stdDev > 0.08f)
                Warn($"{label} is approximated with its average color.");
            return (avg.r, avg.g, avg.b);
        }
        async Task Texture(string property, AssetRef<ITexture2D> target, Sync<float2> scale = null, Sync<float2> offset = null)
        {
            var guid = data.Texture(property);
            if (guid == null) return;
            await owner.AssignTextureAsync(guid, target, multiplyRgbByAlpha:
                !generic && (property == "_EmissionMap" || property == "_MatCapTex"),
                normalMap: property == "_BumpMap" || property == "_Bump2ndMap",
                requiredForCompletion: property == main);
            await default(ToWorld);
            owner.importer.Session?.Check();
            var uv = data.Textures[property];
            if (scale != null) scale.Value = new float2(uv.sx, uv.sy);
            if (offset != null) offset.Value = new float2(uv.ox, uv.oy);
        }
    }

    private static colorX Color((float r, float g, float b, float a) c, ColorProfile profile) =>
        new(c.r, c.g, c.b, c.a, profile);
}
