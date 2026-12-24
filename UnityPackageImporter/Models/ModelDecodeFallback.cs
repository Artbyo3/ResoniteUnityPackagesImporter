#nullable enable
using System;
using System.IO;

namespace UnityPackageImporter.Models;

internal enum ModelDecodeStatus
{
    Imported,
    Recovered,
    Skipped
}

internal readonly record struct ModelDecodeResult<T>(ModelDecodeStatus Status, T? Scene, int StrippedConnections, Exception? Error) where T : class;

internal static class ModelDecodeFallback
{
    internal static bool IsAssimpDecodeFailure(Exception? error) =>
        error != null && string.Equals(error.GetType().FullName, "Assimp.AssimpException", StringComparison.Ordinal);

    internal static string SkipWarning(string fileName) =>
        "Skipped model '" + fileName + "' because Assimp could not decode it after the FBX sanitizer fallback. Renderers that depend on this model are marked as missing meshes.";

    internal static string MissingMeshWarning(ulong rendererId, string? modelGuid) =>
        "Missing mesh for renderer " + rendererId + ": model GUID " + (modelGuid ?? "") + " was skipped after Assimp decode failure. Renderer skipped; owning object retained.";

    internal static ModelDecodeResult<T> Decode<T>(
        string sourcePath,
        Func<string, T> importFile,
        Func<Exception, bool>? isDecodeFailure = null,
        Func<string, string, SanitizeAttempt>? trySanitize = null) where T : class
    {
        ArgumentNullException.ThrowIfNull(importFile);
        isDecodeFailure ??= IsAssimpDecodeFailure;
        trySanitize ??= DefaultSanitize;
        try
        {
            return new(ModelDecodeStatus.Imported, importFile(sourcePath), 0, null);
        }
        catch (Exception error) when (isDecodeFailure(error))
        {
            string sanitizedPath = Path.Combine(Path.GetTempPath(), "importer-fbx-" + Guid.NewGuid().ToString("N") + ".fbx");
            try
            {
                SanitizeAttempt sanitized = trySanitize(sourcePath, sanitizedPath);
                if (!sanitized.Succeeded)
                    return new(ModelDecodeStatus.Skipped, null, 0, error);
                try
                {
                    return new(ModelDecodeStatus.Recovered, importFile(sanitizedPath), sanitized.RemovedCount, null);
                }
                catch (Exception retryError) when (isDecodeFailure(retryError))
                {
                    return new(ModelDecodeStatus.Skipped, null, sanitized.RemovedCount, retryError);
                }
            }
            finally
            {
                if (File.Exists(sanitizedPath)) File.Delete(sanitizedPath);
            }
        }
    }

    private static SanitizeAttempt DefaultSanitize(string sourcePath, string destinationPath)
    {
        bool succeeded = FbxBinaryConnectionSanitizer.TrySanitizeFile(sourcePath, destinationPath, out int removedCount);
        return new(succeeded, removedCount);
    }
}

internal readonly record struct SanitizeAttempt(bool Succeeded, int RemovedCount);
