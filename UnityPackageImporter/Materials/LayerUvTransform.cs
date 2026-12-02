#nullable enable
using System;
using System.Globalization;

namespace UnityPackageImporter.Materials;

internal sealed record LayerUvTransform(
    float ScaleX = 1f,
    float ScaleY = 1f,
    float OffsetX = 0f,
    float OffsetY = 0f,
    float AngleRadians = 0f,
    float CenterX = 0.5f,
    float CenterY = 0.5f,
    bool ClampOutsideBounds = false,
    bool UseDecalMatrix = false)
{
    internal static readonly LayerUvTransform Identity = new();

    internal string Key => string.Create(CultureInfo.InvariantCulture,
        $"{ScaleX:R}:{ScaleY:R}:{OffsetX:R}:{OffsetY:R}:{AngleRadians:R}:{CenterX:R}:{CenterY:R}:{(ClampOutsideBounds ? 1 : 0)}:{(UseDecalMatrix ? 1 : 0)}");

    internal static LayerUvTransform FromUnitySt(float sx, float sy, float ox, float oy, float angleRadians = 0f, bool clamp = false) =>
        new(sx, sy, ox, oy, angleRadians, 0.5f, 0.5f, clamp, false);

    internal static LayerUvTransform CreatePoiyomiDecal(
        float posX, float posY,
        float decalScaleX, float decalScaleY,
        float angleDegrees,
        float texScaleX, float texScaleY,
        float texOffsetX, float texOffsetY,
        bool tiled) =>
        new(
            decalScaleX * (tiled ? texScaleX : 1f),
            decalScaleY * (tiled ? texScaleY : 1f),
            tiled ? texOffsetX : 0f,
            tiled ? texOffsetY : 0f,
            angleDegrees * (MathF.PI / 180f),
            posX,
            posY,
            !tiled,
            true);

    internal LayerUvTransform ComposeAfter(LayerUvTransform outer) =>
        new(
            ScaleX * outer.ScaleX,
            ScaleY * outer.ScaleY,
            outer.OffsetX * ScaleX + OffsetX,
            outer.OffsetY * ScaleY + OffsetY,
            AngleRadians,
            CenterX,
            CenterY,
            ClampOutsideBounds,
            UseDecalMatrix);

    internal (float uImg, float vImg, bool inBounds) TransformImageUv(float uImg, float vImg)
    {
        float vUnity = 1f - vImg;
        float uOut;
        float vOut;

        if (UseDecalMatrix)
        {
            if (MathF.Abs(ScaleX) < 1e-6f || MathF.Abs(ScaleY) < 1e-6f)
                return (0f, 0f, false);
            float dx = uImg - CenterX;
            float dy = vUnity - CenterY;
            float cos = MathF.Cos(-AngleRadians);
            float sin = MathF.Sin(-AngleRadians);
            float rx = dx * cos - dy * sin;
            float ry = dx * sin + dy * cos;
            uOut = rx / ScaleX + 0.5f + OffsetX;
            vOut = ry / ScaleY + 0.5f + OffsetY;
            if (ClampOutsideBounds && (uOut < 0f || uOut > 1f || vOut < 0f || vOut > 1f))
                return (uOut, 1f - vOut, false);
        }
        else if (AngleRadians != 0f)
        {
            float scaledU = uImg * ScaleX + OffsetX - CenterX;
            float scaledV = vUnity * ScaleY + OffsetY - CenterY;
            float cos = MathF.Cos(-AngleRadians);
            float sin = MathF.Sin(-AngleRadians);
            uOut = scaledU * cos - scaledV * sin + CenterX;
            vOut = scaledU * sin + scaledV * cos + CenterY;
            if (ClampOutsideBounds && (uOut < 0f || uOut > 1f || vOut < 0f || vOut > 1f))
                return (uOut, 1f - vOut, false);
        }
        else
        {
            uOut = uImg * ScaleX + OffsetX;
            vOut = vUnity * ScaleY + OffsetY;
            if (ClampOutsideBounds && (uOut < 0f || uOut > 1f || vOut < 0f || vOut > 1f))
                return (uOut, 1f - vOut, false);
        }

        return (uOut, 1f - vOut, true);
    }
}

internal static class ColorSpaceMath
{
    internal static float SrgbToLinear(float c)
    {
        if (c <= 0f) return 0f;
        return c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    }

    internal static float LinearToSrgb(float c)
    {
        if (c <= 0f) return 0f;
        return c <= 0.0031308f ? c * 12.92f : 1.055f * MathF.Pow(c, 1f / 2.4f) - 0.055f;
    }

    internal static float Luminance(float linearR, float linearG, float linearB) =>
        0.2126f * linearR + 0.7152f * linearG + 0.0722f * linearB;

    internal static (float r, float g, float b) ApplyHsvAdjustment(
        float r, float g, float b, float hueShift, float saturationMultiplier, float valueMultiplier)
    {
        var (h, s, v) = RgbToHsv(r, g, b);
        h = (h + hueShift) % 1f;
        if (h < 0f) h += 1f;
        s = Math.Clamp(s * MathF.Max(0f, saturationMultiplier), 0f, 1f);
        v = MathF.Max(0f, v * MathF.Max(0f, valueMultiplier));
        return HsvToRgb(h, s, v);
    }

    internal static (float h, float s, float v) RgbToHsv(float r, float g, float b)
    {
        float max = MathF.Max(r, MathF.Max(g, b));
        float min = MathF.Min(r, MathF.Min(g, b));
        float delta = max - min;
        float h = 0f;
        if (delta > 1e-6f)
        {
            if (max == r) h = (g - b) / delta + (g < b ? 6f : 0f);
            else if (max == g) h = (b - r) / delta + 2f;
            else h = (r - g) / delta + 4f;
            h /= 6f;
        }
        float s = max > 1e-6f ? delta / max : 0f;
        return (h, s, max);
    }

    internal static (float r, float g, float b) HsvToRgb(float h, float s, float v)
    {
        if (s <= 1e-6f) return (v, v, v);
        float scaled = (h - MathF.Floor(h)) * 6f;
        int sector = (int)MathF.Floor(scaled);
        float f = scaled - sector;
        float p = v * (1f - s);
        float q = v * (1f - s * f);
        float t = v * (1f - s * (1f - f));
        return (sector % 6) switch
        {
            0 => (v, t, p),
            1 => (q, v, p),
            2 => (p, v, t),
            3 => (p, q, v),
            4 => (t, p, v),
            _ => (v, p, q)
        };
    }
}
