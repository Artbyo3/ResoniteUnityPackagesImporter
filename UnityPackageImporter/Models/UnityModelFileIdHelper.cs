#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UnityPackageImporter.Models;

internal static class UnityModelFileIdHelper
{
    internal static string FormatHashInput(UnityModelClassId classId, string rawPath)
    {
        string type = classId.ToString();
        string ending = type.Equals("GameObject", StringComparison.Ordinal) || type.Equals("Mesh", StringComparison.Ordinal)
            ? string.Empty
            : "/" + type;
        return "Type:" + type + "->" + rawPath + ending + "0";
    }

    internal static long ResolveFileId(
        string objectName,
        UnityModelClassId classId,
        string rawPath,
        IReadOnlyList<(int ClassId, long FileId, string Name)>? internalIdToNameTable,
        IReadOnlyDictionary<long, string>? fileIdToRecycleName,
        Func<string, long> computeHash)
    {
        ArgumentNullException.ThrowIfNull(computeHash);

        int classIdInt = (int)classId;
        if (internalIdToNameTable != null && internalIdToNameTable.Count > 0)
        {
            if (TryUniqueInternalId(internalIdToNameTable, classIdInt, rawPath, out long pathMatchedId))
                return pathMatchedId;
            if (!string.IsNullOrEmpty(objectName) &&
                TryUniqueInternalId(internalIdToNameTable, classIdInt, objectName, out long nameMatchedId))
                return nameMatchedId;
        }

        if (fileIdToRecycleName != null && fileIdToRecycleName.Count > 0)
        {
            string classPrefix = classIdInt.ToString(CultureInfo.InvariantCulture);
            long uniqueRecycleId = 0;
            bool hasUniqueRecycle = false;
            bool ambiguousRecycle = false;
            foreach (var item in fileIdToRecycleName)
            {
                if (!string.Equals(objectName, item.Value, StringComparison.Ordinal)) continue;
                string nummatch = item.Key.ToString(CultureInfo.InvariantCulture);
                if (nummatch.Length > 5 && nummatch.Remove(nummatch.Length - 5).Equals(classPrefix, StringComparison.Ordinal))
                {
                    if (!hasUniqueRecycle)
                    {
                        uniqueRecycleId = item.Key;
                        hasUniqueRecycle = true;
                    }
                    else if (uniqueRecycleId != item.Key)
                    {
                        ambiguousRecycle = true;
                        break;
                    }
                }
            }
            if (hasUniqueRecycle && !ambiguousRecycle)
                return uniqueRecycleId;
        }

        return computeHash(FormatHashInput(classId, rawPath));
    }

    private static bool TryUniqueInternalId(
        IReadOnlyList<(int ClassId, long FileId, string Name)> table,
        int classId,
        string candidateName,
        out long matchedId)
    {
        matchedId = 0;
        bool found = false;
        foreach (var entry in table)
        {
            if (entry.ClassId != classId || !string.Equals(entry.Name, candidateName, StringComparison.Ordinal))
                continue;
            if (!found)
            {
                matchedId = entry.FileId;
                found = true;
            }
            else if (matchedId != entry.FileId)
            {
                matchedId = 0;
                return false;
            }
        }
        return found;
    }

    internal static bool IsAssimpPivotNodeName(string? name) =>
        !string.IsNullOrEmpty(name) && name.Contains("_$AssimpFbx$_", StringComparison.Ordinal);

    internal static string BuildSlotPath(IReadOnlyList<string>? segments)
    {
        if (segments == null || segments.Count == 0)
            return string.Empty;
        var builder = new StringBuilder();
        for (int i = 0; i < segments.Count; i++)
        {
            string segment = segments[i];
            if (i < segments.Count - 1 && IsAssimpPivotNodeName(segment))
                continue;
            builder.Append('/').Append(segment);
        }
        return builder.ToString();
    }
}
