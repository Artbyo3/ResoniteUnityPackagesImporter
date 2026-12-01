using System;
using System.Collections.Generic;
using System.IO;

namespace UnityPackageImporter.Models;

internal static class UnityPackageFiles
{
    public const string Extension = ".unitypackage";

    public static bool IsPackage(string path) =>
        string.Equals(Path.GetExtension(path), Extension, StringComparison.OrdinalIgnoreCase);

    public static (List<string> Packages, List<string> Others) Split(IEnumerable<string> files)
    {
        var packages = new List<string>();
        var others = new List<string>();
        foreach (var file in files)
            (IsPackage(file) ? packages : others).Add(file);
        return (packages, others);
    }
}
