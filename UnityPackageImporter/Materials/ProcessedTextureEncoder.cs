#nullable enable
using System;
using System.IO;
using UnityPackageImporter.Models;

namespace UnityPackageImporter.Materials;

internal static class ProcessedTextureEncoder
{
    internal static byte[] EncodeProcessedRgba(int width, int height,
        Func<int, int, (float r, float g, float b, float a)> readPixel,
        bool multiplyRgbByAlpha = false, TexturePixelTransform? transform = null,
        Action? checkCancellation = null)
    {
        ArgumentNullException.ThrowIfNull(readPixel);
        if (width <= 0 || height <= 0)
            throw ReportFailureDetails.Tag(
                new InvalidDataException("Decoded material texture has invalid dimensions."),
                ReportFailureReason.TextureDecodeFailed);
        var output = new byte[checked(width * height * 4)];
        for (int y = 0; y < height; y++)
        {
            checkCancellation?.Invoke();
            for (int x = 0; x < width; x++)
            {
                var (r, g, b, a) = readPixel(x, y);
                if (multiplyRgbByAlpha)
                {
                    r *= a;
                    g *= a;
                    b *= a;
                }
                if (transform != null)
                    (r, g, b, a) = transform.ApplyStored(r, g, b, a);
                int index = (y * width + x) * 4;
                output[index] = ToByte(r);
                output[index + 1] = ToByte(g);
                output[index + 2] = ToByte(b);
                output[index + 3] = ToByte(a);
            }
        }
        checkCancellation?.Invoke();
        return RgbaPng.Encode(output, width, height);
    }

    private static byte ToByte(float value) =>
        (byte)Math.Clamp((int)(Math.Clamp(float.IsFinite(value) ? value : 0f, 0f, 1f) * 255f + 0.5f), 0, 255);
}
