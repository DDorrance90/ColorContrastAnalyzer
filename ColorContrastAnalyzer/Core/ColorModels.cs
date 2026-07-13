using System.Drawing;
using System.Globalization;

namespace ColorContrastAnalyzer.Core;

/// <summary>
/// Conversions and parsing between the color representations the UI exposes:
/// hex, RGB, and HSL. Alpha is preserved but hex uses #RRGGBB by convention.
/// </summary>
public static class ColorModels
{
    /// <summary>Format as "#RRGGBB" (uppercase, no alpha).</summary>
    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    /// <summary>
    /// Parse "#RGB", "#RRGGBB", "#RRGGBBAA", or the same without the leading '#'.
    /// Returns false on malformed input rather than throwing.
    /// </summary>
    public static bool TryParseHex(string? text, out Color color)
    {
        color = Color.Black;
        if (string.IsNullOrWhiteSpace(text)) return false;

        string s = text.Trim();
        if (s.StartsWith('#')) s = s[1..];
        if (!s.All(Uri.IsHexDigit)) return false;

        try
        {
            switch (s.Length)
            {
                case 3: // RGB shorthand
                    int r3 = Convert.ToInt32($"{s[0]}{s[0]}", 16);
                    int g3 = Convert.ToInt32($"{s[1]}{s[1]}", 16);
                    int b3 = Convert.ToInt32($"{s[2]}{s[2]}", 16);
                    color = Color.FromArgb(255, r3, g3, b3);
                    return true;
                case 6:
                    color = Color.FromArgb(255,
                        Convert.ToInt32(s[0..2], 16),
                        Convert.ToInt32(s[2..4], 16),
                        Convert.ToInt32(s[4..6], 16));
                    return true;
                case 8:
                    color = Color.FromArgb(
                        Convert.ToInt32(s[6..8], 16),
                        Convert.ToInt32(s[0..2], 16),
                        Convert.ToInt32(s[2..4], 16),
                        Convert.ToInt32(s[4..6], 16));
                    return true;
                default:
                    return false;
            }
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>Convert RGB to HSL. H in [0,360), S and L in [0,1].</summary>
    public static (double H, double S, double L) ToHsl(Color c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double l = (max + min) / 2.0;
        double h = 0, s = 0;
        double d = max - min;

        if (d > 1e-9)
        {
            s = l > 0.5 ? d / (2.0 - max - min) : d / (max + min);
            if (max == r) h = (g - b) / d + (g < b ? 6.0 : 0.0);
            else if (max == g) h = (b - r) / d + 2.0;
            else h = (r - g) / d + 4.0;
            h *= 60.0;
        }
        return (h, s, l);
    }

    /// <summary>Convert HSL back to RGB (opaque). H in degrees, S/L in [0,1].</summary>
    public static Color FromHsl(double h, double s, double l)
    {
        h = ((h % 360) + 360) % 360;
        s = Math.Clamp(s, 0, 1);
        l = Math.Clamp(l, 0, 1);

        if (s <= 1e-9)
        {
            int v = (int)Math.Round(l * 255);
            return Color.FromArgb(255, v, v, v);
        }

        double q = l < 0.5 ? l * (1 + s) : l + s - l * s;
        double p = 2 * l - q;
        double hk = h / 360.0;

        double Channel(double t)
        {
            if (t < 0) t += 1;
            if (t > 1) t -= 1;
            if (t < 1.0 / 6) return p + (q - p) * 6 * t;
            if (t < 1.0 / 2) return q;
            if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6;
            return p;
        }

        return Color.FromArgb(255,
            (int)Math.Round(Channel(hk + 1.0 / 3) * 255),
            (int)Math.Round(Channel(hk) * 255),
            (int)Math.Round(Channel(hk - 1.0 / 3) * 255));
    }
}
