// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Globalization;

namespace JAMThemeBuilder;

internal readonly record struct RgbColor(byte R, byte G, byte B)
{
    internal string Hex => $"#{R:X2}{G:X2}{B:X2}";

    internal static bool TryParse(string input, out RgbColor color)
    {
        var hex = input.Trim();
        if (!hex.StartsWith('#')) hex = "#" + hex;
        color = default;
        if (!ThemeFields.IsHex(hex)) return false;
        int rgb = int.Parse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        color = new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        return true;
    }

    // Hue in degrees. Saturation and brightness are fractions of full intensity.
    internal (double Hue, double Saturation, double Brightness) ToHsv(double previousHue)
    {
        double r = R, g = G, b = B;
        double max = Math.Max(r, Math.Max(g, b));
        double delta = max - Math.Min(r, Math.Min(g, b));
        if (delta == 0) return (previousHue, 0, max / 255);
        double sector = max == r ? (g - b) / delta
                      : max == g ? (b - r) / delta + 2 : (r - g) / delta + 4;
        return ((sector * 60 + 360) % 360, delta / max, max / 255);
    }

    internal static RgbColor FromHsv(double hue, double saturation, double value)
    {
        double sector = hue / 60;
        double chroma = value * saturation;
        double x = chroma * (1 - Math.Abs(sector % 2 - 1));
        var (r, g, b) = sector switch
        {
            < 1 => (chroma, x, 0d),
            < 2 => (x, chroma, 0d),
            < 3 => (0d, chroma, x),
            < 4 => (0d, x, chroma),
            < 5 => (x, 0d, chroma),
            _ => (chroma, 0d, x)
        };
        byte Channel(double amount) => (byte)Math.Round(255 * (value - chroma + amount));
        return new(Channel(r), Channel(g), Channel(b));
    }
}
