using System.Drawing;
using ColorContrastAnalyzer.Core;
using Xunit;

namespace ColorContrastAnalyzer.Tests;

public class ColorModelsTests
{
    [Theory]
    [InlineData("#FF8800", 255, 136, 0)]
    [InlineData("FF8800", 255, 136, 0)]
    [InlineData("#f80", 255, 136, 0)]      // shorthand
    [InlineData("#000000", 0, 0, 0)]
    public void TryParseHex_ParsesValidForms(string input, int r, int g, int b)
    {
        Assert.True(ColorModels.TryParseHex(input, out var c));
        Assert.Equal((r, g, b), (c.R, c.G, c.B));
    }

    [Fact]
    public void TryParseHex_EightDigit_ParsesAlpha()
    {
        // Documented "#RRGGBBAA" form - the alpha pair is last.
        Assert.True(ColorModels.TryParseHex("#112233AA", out var c));
        Assert.Equal((0xAA, 0x11, 0x22, 0x33), (c.A, c.R, c.G, c.B));
    }

    [Theory]
    [InlineData("#ff8800")]      // lowercase 6-digit
    [InlineData("  #FF8800  ")]  // surrounding whitespace
    public void TryParseHex_AcceptsLowercaseAndWhitespace(string input)
    {
        Assert.True(ColorModels.TryParseHex(input, out var c));
        Assert.Equal((255, 136, 0), (c.R, c.G, c.B));
    }

    [Theory]
    [InlineData("#GG0000")]  // right length, non-hex digits
    [InlineData("12345")]    // length 5
    [InlineData("#FFFF")]    // length 4
    [InlineData("#FFFFFFF")] // length 7
    [InlineData("")]
    [InlineData(null)]
    public void TryParseHex_RejectsGarbage(string? input)
        => Assert.False(ColorModels.TryParseHex(input, out _));

    [Theory]
    [InlineData(0, 0, 0, "#000000")]
    [InlineData(255, 255, 255, "#FFFFFF")]
    [InlineData(0x1A, 0x2B, 0x3C, "#1A2B3C")]
    public void ToHex_FormatsUppercaseNoAlpha(int r, int g, int b, string expected)
        // Alpha (128 here) must never appear in the output.
        => Assert.Equal(expected, ColorModels.ToHex(Color.FromArgb(128, r, g, b)));

    [Theory]
    [InlineData(255, 0, 0)]
    [InlineData(0, 128, 64)]
    [InlineData(17, 17, 17)]
    [InlineData(200, 180, 90)]
    [InlineData(0, 0, 0)]        // black (L = 0)
    [InlineData(255, 255, 255)]  // white (L = 1)
    public void HslRoundTrip_PreservesColor(int r, int g, int b)
    {
        var original = Color.FromArgb(255, r, g, b);
        var (h, s, l) = ColorModels.ToHsl(original);
        var back = ColorModels.FromHsl(h, s, l);
        // Allow +/- 1 per channel for rounding through the HSL space.
        Assert.InRange(back.R, r - 1, r + 1);
        Assert.InRange(back.G, g - 1, g + 1);
        Assert.InRange(back.B, b - 1, b + 1);
    }

    [Theory]
    [InlineData(255, 0, 0, 0)]     // red
    [InlineData(0, 255, 0, 120)]   // green
    [InlineData(0, 0, 255, 240)]   // blue
    public void ToHsl_PrimariesHaveExpectedHue(int r, int g, int b, double expectedHue)
    {
        var (h, s, l) = ColorModels.ToHsl(Color.FromArgb(r, g, b));
        Assert.Equal(expectedHue, h, 1);
        Assert.Equal(1.0, s, 3);
        Assert.Equal(0.5, l, 3);
    }

    [Fact]
    public void ToHsl_GrayHasZeroSaturation()
    {
        var (h, s, _) = ColorModels.ToHsl(Color.FromArgb(80, 80, 80));
        Assert.Equal(0.0, s, 6);
        Assert.Equal(0.0, h, 6);
    }

    [Fact]
    public void ToHsl_WrapsHue_WhenGreenBelowBlue()
    {
        // max == red with blue > green exercises the "+6" wrap branch (hue ≈ 330).
        var (h, _, _) = ColorModels.ToHsl(Color.FromArgb(255, 0, 128));
        Assert.InRange(h, 329.0, 331.0);
    }

    [Theory]
    [InlineData(-120, 240)]  // negative wraps up
    [InlineData(480, 120)]   // > 360 wraps down
    public void FromHsl_NormalizesHue(double inputHue, double equivalentHue)
    {
        var a = ColorModels.FromHsl(inputHue, 1.0, 0.5);
        var b = ColorModels.FromHsl(equivalentHue, 1.0, 0.5);
        Assert.Equal((b.R, b.G, b.B), (a.R, a.G, a.B));
    }

    [Fact]
    public void FromHsl_ClampsOutOfRangeSaturationAndLightness()
    {
        Assert.Equal(Color.FromArgb(255, 255, 255, 255), ColorModels.FromHsl(0, 5, 5));   // over-bright -> white
        Assert.Equal(Color.FromArgb(255, 0, 0, 0), ColorModels.FromHsl(0, -1, -1));       // under-dark  -> black
    }
}
