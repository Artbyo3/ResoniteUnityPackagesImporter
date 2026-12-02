using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Elements.Core;
using FrooxEngine;
using Renderite.Shared;
using UnityPackageImporter.Models;

namespace UnityPackageImporter.Materials;

internal static class BakedTextureImporter
{
    internal static async Task AssignAsync(
        FileImportHelperTaskMaterial owner,
        IReadOnlyList<string> requiredGuids,
        string cacheKey,
        Func<IReadOnlyDictionary<string, string>, string, Action, (int WrapU, int WrapV, bool Point)> bake,
        AssetRef<ITexture2D> target,
        string slotLabel,
        bool isNormalMap = false,
        bool linear = false,
        string fallbackGuid = null,
        Action<bool> setReady = null)
    {
        await default(ToWorld);
        owner.importer.Session?.Check();
        target.Target = null;
        setReady?.Invoke(false);

        async Task<StaticTexture2D> Load()
        {
            await default(ToBackground);
            owner.importer.Session?.Check();
            var index = owner.importer.AssetIDDict;
            if (requiredGuids.Any(g => !index.ContainsKey(g))) return null;
            owner.importer.TextureImports.RetryUnsuccessful(cacheKey);
            return await owner.importer.TextureImports.GetOrAdd(cacheKey, async () =>
            {
                string temporary = Path.Combine(Path.GetTempPath(), "importer-bake-" + Guid.NewGuid().ToString("N") + ".png");
                try
                {
                    var paths = requiredGuids.Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToDictionary(g => g, g => index[g], StringComparer.OrdinalIgnoreCase);
                    var wrap = bake(paths, temporary, () => owner.importer.Session?.Check());
                    var texture = await owner.ImportLocalTextureFile(temporary, slotLabel);
                    await default(ToWorld);
                    owner.importer.Session?.Check();
                    if (texture != null)
                    {
                        texture.IsNormalMap.Value = isNormalMap;
                        texture.WrapModeU.Value = wrap.WrapU == 1 ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                        texture.WrapModeV.Value = wrap.WrapV == 1 ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                        texture.PreferredProfile.Value = linear ? ColorProfile.Linear : ColorProfile.sRGB;
                        texture.FilterMode.Value = wrap.Point ? TextureFilterMode.Point : TextureFilterMode.Bilinear;
                    }
                    return texture;
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    string msg = $"{Path.GetFileName(owner.SourceFile)}: {slotLabel} failed: {error.Message}";
                    UnityPackageImporter.Warn(msg);
                    owner.importer?.RegisterMaterialWarning(owner.MaterialGuid, msg);
                    return null;
                }
                finally
                {
                    await default(ToBackground);
                    if (File.Exists(temporary)) File.Delete(temporary);
                }
            });
        }

        bool initiallyMissing = requiredGuids.Any(g => !owner.importer.AssetIDDict.ContainsKey(g));
        var result = await Load();
        await default(ToWorld);
        owner.importer.Session?.Check();
        if (owner.matslot.IsDestroyed || target.IsDisposed) return;

        if (result != null)
        {
            target.Target = result;
            setReady?.Invoke(true);
            return;
        }

        if (fallbackGuid != null && owner.importer.AssetIDDict.ContainsKey(fallbackGuid))
        {
            await owner.AssignTextureAsync(fallbackGuid, target, normalMap: isNormalMap, requiredForCompletion: false);
            await default(ToWorld);
            owner.importer.Session?.Check();
        }

        var missing = requiredGuids.Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(g => !owner.importer.AssetIDDict.ContainsKey(g)).ToArray();
        if (missing.Length == 0)
        {
            if (!initiallyMissing) return;
            result = await Load();
            await default(ToWorld);
            owner.importer.Session?.Check();
            if (!target.IsDisposed && result != null)
            {
                target.Target = result;
                setReady?.Invoke(true);
            }
            return;
        }

        owner.importer.MissingTextureAssignments.RegisterMany(target, missing, Load, async (restored, cancellation) =>
        {
            await default(ToWorld);
            cancellation.ThrowIfCancellationRequested();
            owner.importer.Session?.Check();
            if (owner.matslot.IsDestroyed || target.IsDisposed) return true;
            if (restored != null)
            {
                target.Target = restored;
                setReady?.Invoke(true);
            }
            return true;
        });
    }
}
