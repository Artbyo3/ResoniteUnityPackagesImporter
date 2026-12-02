using System;
using System.Collections.Generic;
using UnityPackageImporter.Models;

namespace UnityPackageImporter.FrooxEngineRepresentation;

public class MModificationsParser
{
    public static bool ParseModifcation(IUnityObject targetobj, ModsPrefab mod)
    {
        if (mod == null) return false;
        if (UnityPropertyPath.IsIgnoredUnityEditorProperty(mod.propertyPath))
            return true;
        if (UnityPropertyPath.TrySet(targetobj, mod.propertyPath, mod.value, mod.objectReference, out var error, ConvertObjectReference))
            return true;
        UnityPackageImporter.Warn($"Unsupported prefab override '{mod.propertyPath}' on {targetobj?.GetType().Name}: {error}");
        return false;
    }

    private static object ConvertObjectReference(object reference, Type targetType) =>
        reference is SourceObj source && targetType == typeof(Dictionary<string, ulong>)
            ? new Dictionary<string, ulong> { ["fileID"] = unchecked((ulong)source.fileID) }
            : null;
}
