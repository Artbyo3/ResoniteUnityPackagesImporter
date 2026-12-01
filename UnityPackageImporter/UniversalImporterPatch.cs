using System.Collections.Generic;
using System.Threading.Tasks;
using Elements.Assets;
using Elements.Core;
using FrooxEngine;
using HarmonyLib;
using UnityPackageImporter.Models;

namespace UnityPackageImporter;

[HarmonyPatch(typeof(UniversalImporter), nameof(UniversalImporter.Import),
    typeof(AssetClass), typeof(IEnumerable<string>), typeof(World), typeof(float3), typeof(floatQ), typeof(bool))]
internal static class UniversalImporterBatchPatch
{
    public static bool Prefix(ref IEnumerable<string> files, World world, float3 position, floatQ rotation)
    {
        var (packages, others) = UnityPackageFiles.Split(files);
        if (packages.Count > 0) UnityPackageImportLauncher.Start(packages, world, position, rotation);
        files = others;
        return others.Count > 0;
    }
}

[HarmonyPatch(typeof(UniversalImporter), nameof(UniversalImporter.Import),
    typeof(string), typeof(World), typeof(float3), typeof(floatQ), typeof(bool), typeof(bool))]
internal static class UniversalImporterSinglePatch
{
    public static bool Prefix(string path, World world, float3 position, floatQ rotation, ref Task __result)
    {
        if (!UnityPackageFiles.IsPackage(path)) return true;
        __result = UnityPackageImportLauncher.Start(new List<string> { path }, world, position, rotation);
        return false;
    }
}

internal static class UnityPackageImportLauncher
{
    public static Task Start(List<string> packages, World world, float3 position, floatQ rotation)
    {
        UnityPackageImporter.Msg("Start import of unity packages.");
        var slot = world.AddSlot("Unity Package Import");
        slot.PersistentSelf = false;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        slot.StartGlobalTask(async () =>
        {
            try { await PackageImportCoordinator.ImportAsync(packages, slot, world, position, rotation); completion.TrySetResult(); }
            catch (System.Exception ex) { UnityPackageImporter.Error("Unity package import failed: " + ex); completion.TrySetException(ex); }
        });
        return completion.Task;
    }
}
