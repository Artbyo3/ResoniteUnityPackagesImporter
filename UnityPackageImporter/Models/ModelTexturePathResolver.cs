#nullable enable
using System;
using System.Globalization;
using System.IO;

namespace UnityPackageImporter.Models;

internal static class ModelTexturePathResolver
{
    internal static bool IsResolvableTexturePath(
        string? modelFilePath,
        string? textureFilePath,
        int embeddedTextureCount,
        Func<string, bool>? fileExists = null)
    {
        if (string.IsNullOrWhiteSpace(textureFilePath))
            return false;

        string trimmed = textureFilePath.Trim();
        if (trimmed.StartsWith("*", StringComparison.Ordinal))
        {
            return int.TryParse(trimmed.AsSpan(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int index)
                && index >= 0
                && index < embeddedTextureCount;
        }

        string normalized = trimmed
            .Replace('\\', Path.DirectorySeparatorChar)
            .Replace('/', Path.DirectorySeparatorChar);
        if (normalized.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            return false;

        Func<string, bool> exists = fileExists ?? File.Exists;
        if (Path.IsPathRooted(normalized))
            return exists(normalized);

        string? modelDir = string.IsNullOrWhiteSpace(modelFilePath) ? null : Path.GetDirectoryName(modelFilePath);
        if (string.IsNullOrEmpty(modelDir))
            return exists(normalized);

        if (exists(Path.Combine(modelDir, normalized)))
            return true;

        string fileName = Path.GetFileName(normalized);
        if (string.IsNullOrEmpty(fileName))
            return false;

        return exists(Path.Combine(modelDir, fileName))
            || exists(Path.Combine(modelDir, "Textures", fileName));
    }
}
