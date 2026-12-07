using System;
using System.IO;
using Elements.Assets;
using UnityPackageImporter.Models;

namespace UnityPackageImporter.Materials;


internal static class MaterialTextureProcessor
{
    internal static void ProcessFile(string source, string destination, bool multiplyRgbByAlpha = false,
        TexturePixelTransform transform = null, Action checkCancellation = null)
    {
        checkCancellation?.Invoke();

        Bitmap2D bitmap;
        try
        {
            bitmap = Bitmap2D.Load(source, generateMipmaps: false, alphaHandling: AlphaHandling.ForceRGBA);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not FileNotFoundException and not DirectoryNotFoundException)
        {
            ReportFailureDetails.Tag(ex, ReportFailureReason.TextureDecodeFailed);
            throw;
        }
        if (bitmap == null || bitmap.Size.x <= 0 || bitmap.Size.y <= 0)
            throw ReportFailureDetails.Tag(
                new InvalidDataException("Decoded material texture has invalid dimensions."),
                ReportFailureReason.TextureDecodeFailed);
        byte[] png = ProcessedTextureEncoder.EncodeProcessedRgba(
            bitmap.Size.x,
            bitmap.Size.y,
            (x, y) =>
            {
                var c = bitmap[x, y];
                return (c.r, c.g, c.b, c.a);
            },
            multiplyRgbByAlpha,
            transform,
            checkCancellation);
        try
        {
            File.WriteAllBytes(destination, png);
        }
        catch (IOException ex)
        {
            ReportFailureDetails.Tag(ex, ReportFailureReason.TextureEncodeFailed);
            throw;
        }
    }
}
