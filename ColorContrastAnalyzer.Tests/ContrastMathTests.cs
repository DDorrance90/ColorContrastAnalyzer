using System.Drawing;
using ColorContrastAnalyzer.Core;
using Xunit;

namespace ColorContrastAnalyzer.Tests;

public class ContrastMathTests
{
    [Fact]
    public void BlackOnWhite_IsMaximumRatio()
        => Assert.Equal(21.0, ContrastMath.ContrastRatio(Color.Black, Color.White), 2);

    [Fact]
    public void SameColor_IsMinimumRatio()
        => Assert.Equal(1.0, ContrastMath.ContrastRatio(Color.White, Color.White), 2);

    [Theory]
    // Well-known WCAG reference pairs (ratio is symmetric).
    [InlineData(0x76, 0x76, 0x76, 4.54)]  // #767676 on white - the AA-normal boundary color
    [InlineData(0x00, 0x00, 0xFF, 8.59)]  // pure blue on white
    [InlineData(0xEE, 0x00, 0x00, 4.53)]  // red on white
    public void KnownPairs_MatchPublishedRatios(int r, int g, int b, double expected)
    {
        double actual = ContrastMath.ContrastRatio(Color.FromArgb(r, g, b), Color.White);
        Assert.Equal(expected, actual, 2);
    }

    [Fact]
    public void RatioIsSymmetric()
    {
        var a = Color.FromArgb(12, 34, 56);
        var b = Color.FromArgb(200, 180, 90);
        Assert.Equal(ContrastMath.ContrastRatio(a, b), ContrastMath.ContrastRatio(b, a), 10);
    }

    [Fact]
    public void Thresholds_EvaluatedCorrectly()
    {
        var r = ContrastMath.Evaluate(4.5);
        Assert.True(r.AaNormalPass);   // exactly at AA-normal
        Assert.True(r.AaLargePass);
        Assert.False(r.AaaNormalPass); // below AAA-normal (7.0)
        Assert.True(r.AaaLargePass);   // exactly at AAA-large
        Assert.True(r.NonTextPass);

        var low = ContrastMath.Evaluate(2.9);
        Assert.False(low.NonTextPass);
        Assert.False(low.AaLargePass);
    }

    [Fact]
    public void HalfAlphaBlack_OverWhite_BlendsToMidGray()
    {
        var blended = ContrastMath.Blend(Color.FromArgb(128, 0, 0, 0), Color.White);
        Assert.Equal(127, blended.R);
        Assert.Equal(127, blended.G);
        Assert.Equal(127, blended.B);
        Assert.Equal(255, blended.A);
    }

    [Fact]
    public void BlendedRatio_UsesAlpha()
    {
        double blended = ContrastMath.ContrastRatioBlended(Color.FromArgb(128, 0, 0, 0), Color.White);
        Assert.InRange(blended, 3.8, 4.1);
    }

    // ---- RelativeLuminance --------------------------------------------------

    [Fact]
    public void RelativeLuminance_BlackIsZero_WhiteIsOne()
    {
        Assert.Equal(0.0, ContrastMath.RelativeLuminance(Color.Black), 6);
        Assert.Equal(1.0, ContrastMath.RelativeLuminance(Color.White), 6);
    }

    [Fact]
    public void RelativeLuminance_MidGray_UsesGammaCurve()
        // 128 is on the non-linear branch (s > 0.03928); ~0.2159, NOT 0.5.
        => Assert.Equal(0.2159, ContrastMath.RelativeLuminance(Color.FromArgb(128, 128, 128)), 4);

    [Fact]
    public void RelativeLuminance_IsMonotonicAcrossTheLinearBoundary()
    {
        // Channel 10 (s ≈ 0.0392, linear branch) vs 11 (s ≈ 0.0431, gamma branch):
        // luminance must keep increasing across the piecewise seam.
        double l9 = ContrastMath.RelativeLuminance(Color.FromArgb(9, 9, 9));
        double l10 = ContrastMath.RelativeLuminance(Color.FromArgb(10, 10, 10));
        double l11 = ContrastMath.RelativeLuminance(Color.FromArgb(11, 11, 11));
        Assert.True(l9 < l10 && l10 < l11);
    }

    // ---- Blend --------------------------------------------------------------

    [Fact]
    public void Blend_OpaqueForeground_ReturnsForegroundUnchanged()
    {
        var fg = Color.FromArgb(255, 10, 20, 30);
        var blended = ContrastMath.Blend(fg, Color.White);
        Assert.Equal((10, 20, 30), (blended.R, blended.G, blended.B));
    }

    [Fact]
    public void Blend_TransparentForeground_ReturnsBackground()
    {
        var blended = ContrastMath.Blend(Color.FromArgb(0, 10, 20, 30), Color.White);
        Assert.Equal((255, 255, 255), (blended.R, blended.G, blended.B));
    }

    [Fact]
    public void Blend_ColoredForeground_MixesPerChannel()
    {
        // 50%-alpha red over white: R stays 255, G/B rise to 127.
        var blended = ContrastMath.Blend(Color.FromArgb(128, 255, 0, 0), Color.White);
        Assert.Equal((255, 127, 127, 255), (blended.R, blended.G, blended.B, blended.A));
    }

    // ---- ContrastRatio / ContrastRatioBlended -------------------------------

    [Fact]
    public void ContrastRatio_IgnoresAlpha()
        // ContrastRatio works on raw RGB; alpha compositing is ContrastRatioBlended's job.
        // Transparent black must still score like opaque black (guards against a "fix"
        // that silently blends here).
        => Assert.Equal(21.0, ContrastMath.ContrastRatio(Color.FromArgb(0, 0, 0, 0), Color.White), 6);

    [Fact]
    public void ContrastRatioBlended_OpaqueForeground_EqualsContrastRatio()
    {
        var fg = Color.FromArgb(255, 0, 0, 255);
        Assert.Equal(
            ContrastMath.ContrastRatio(fg, Color.White),
            ContrastMath.ContrastRatioBlended(fg, Color.White), 10);
    }

    [Fact]
    public void ContrastRatioBlended_TreatsBackgroundAsOpaque()
        // The background's own alpha is meaningless (there's nothing behind it), so a
        // "transparent" white background is still white: black on it scores 21.
        => Assert.Equal(21.0, ContrastMath.ContrastRatioBlended(Color.Black, Color.FromArgb(0, 255, 255, 255)), 6);

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(255, 255, 255)]
    [InlineData(123, 45, 200)]
    [InlineData(255, 128, 0)]
    public void ContrastRatio_IsAlwaysWithinValidRange(int r, int g, int b)
    {
        var c = Color.FromArgb(r, g, b);
        foreach (var other in new[] { Color.Black, Color.White, Color.FromArgb(90, 90, 90) })
            Assert.InRange(ContrastMath.ContrastRatio(c, other), 1.0, 21.0);
    }

    // ---- Evaluate -----------------------------------------------------------

    [Fact]
    public void Evaluate_PassesRatioThrough()
        => Assert.Equal(12.34, ContrastMath.Evaluate(12.34).Ratio, 10);

    [Fact]
    public void Evaluate_LargeAndNonTextBoundaryAtThree()
    {
        Assert.True(ContrastMath.Evaluate(3.0).AaLargePass);
        Assert.True(ContrastMath.Evaluate(3.0).NonTextPass);
        Assert.False(ContrastMath.Evaluate(2.999).AaLargePass);
        Assert.False(ContrastMath.Evaluate(2.999).NonTextPass);
    }

    [Fact]
    public void Evaluate_AaaNormalBoundaryAtSeven()
    {
        Assert.True(ContrastMath.Evaluate(7.0).AaaNormalPass);
        Assert.False(ContrastMath.Evaluate(6.999).AaaNormalPass);
    }
}
