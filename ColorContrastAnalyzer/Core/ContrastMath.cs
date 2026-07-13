using System.Drawing;

namespace ColorContrastAnalyzer.Core;

/// <summary>
/// WCAG 2.1 relative-luminance and contrast-ratio math, plus threshold checks.
/// Reference: https://www.w3.org/TR/WCAG21/#dfn-relative-luminance and #dfn-contrast-ratio
/// </summary>
public static class ContrastMath
{
    // WCAG conformance thresholds.
    public const double AaNormal = 4.5;
    public const double AaLarge = 3.0;
    public const double AaaNormal = 7.0;
    public const double AaaLarge = 4.5;
    public const double NonText = 3.0; // SC 1.4.11 Non-text Contrast (UI components & graphics)

    /// <summary>Linearize a single 0..255 sRGB channel to its light-intensity value.</summary>
    private static double Linearize(int channel)
    {
        double s = channel / 255.0;
        return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }

    /// <summary>WCAG relative luminance of a color, 0.0 (black) .. 1.0 (white).</summary>
    public static double RelativeLuminance(Color c)
        => 0.2126 * Linearize(c.R) + 0.7152 * Linearize(c.G) + 0.0722 * Linearize(c.B);

    /// <summary>Contrast ratio between two opaque colors, 1.0 .. 21.0.</summary>
    public static double ContrastRatio(Color a, Color b)
    {
        double la = RelativeLuminance(a);
        double lb = RelativeLuminance(b);
        double lighter = Math.Max(la, lb);
        double darker = Math.Min(la, lb);
        return (lighter + 0.05) / (darker + 0.05);
    }

    /// <summary>
    /// Composite a (possibly translucent) foreground over an opaque background,
    /// producing the opaque color the eye actually sees. Mirrors CCA's opacity feature.
    /// </summary>
    public static Color Blend(Color foreground, Color opaqueBackground)
    {
        double a = foreground.A / 255.0;
        int Mix(int f, int b) => (int)Math.Round(f * a + b * (1 - a));
        return Color.FromArgb(
            255,
            Mix(foreground.R, opaqueBackground.R),
            Mix(foreground.G, opaqueBackground.G),
            Mix(foreground.B, opaqueBackground.B));
    }

    /// <summary>Contrast ratio honoring foreground alpha, blended over the background.</summary>
    public static double ContrastRatioBlended(Color foreground, Color background)
    {
        Color bg = Color.FromArgb(255, background.R, background.G, background.B);
        Color fg = foreground.A == 255 ? foreground : Blend(foreground, bg);
        return ContrastRatio(fg, bg);
    }

    /// <summary>Pass/fail against every WCAG level for a given ratio.</summary>
    public static ContrastResult Evaluate(double ratio) => new(
        Ratio: ratio,
        AaNormalPass: ratio >= AaNormal,
        AaLargePass: ratio >= AaLarge,
        AaaNormalPass: ratio >= AaaNormal,
        AaaLargePass: ratio >= AaaLarge,
        NonTextPass: ratio >= NonText);
}

public readonly record struct ContrastResult(
    double Ratio,
    bool AaNormalPass,
    bool AaLargePass,
    bool AaaNormalPass,
    bool AaaLargePass,
    bool NonTextPass);
