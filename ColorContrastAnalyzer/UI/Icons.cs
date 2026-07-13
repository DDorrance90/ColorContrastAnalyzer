using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;

namespace ColorContrastAnalyzer.UI;

/// <summary>
/// Loads the embedded UI glyph PNGs and hands out DPI-scaled copies. Masters are
/// decoded once; scaled bitmaps are cached per (name, pixel-size). The masters are
/// high-resolution (256px) so downscaling to button/badge sizes stays crisp.
/// </summary>
internal static class Icons
{
    public const string Pick = "pick.png";
    public const string Swap = "swap.png";
    public const string Check = "check.png";
    public const string Cross = "cross.png";
    public const string Copy = "copy.png";

    private static readonly Dictionary<string, Image> Masters = new();
    private static readonly Dictionary<(string, int), Bitmap> Scaled = new();

    private static Image Master(string name)
    {
        if (Masters.TryGetValue(name, out Image? img)) return img;
        using Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Embedded icon '{name}' not found.");
        img = Image.FromStream(s);
        Masters[name] = img;
        return img;
    }

    /// <summary>An icon scaled to <paramref name="logicalSize"/> DIPs at the given DPI.</summary>
    public static Bitmap Get(string name, int logicalSize, int dpi)
    {
        int px = Math.Max(1, (int)Math.Round(logicalSize * dpi / 96.0));
        var key = (name, px);
        if (Scaled.TryGetValue(key, out Bitmap? cached)) return cached;

        var bmp = new Bitmap(px, px);
        bmp.SetResolution(dpi, dpi);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.DrawImage(Master(name), new Rectangle(0, 0, px, px));
        }
        Scaled[key] = bmp;
        return bmp;
    }

    /// <summary>
    /// Put an icon on a button, left of its text, and keep it sharp when the window
    /// moves to a monitor with a different scale factor.
    /// </summary>
    public static void SetButtonIcon(Button b, string name, int logicalSize = 16)
    {
        void Apply() => b.Image = Get(name, logicalSize, b.DeviceDpi);
        Apply();
        b.ImageAlign = ContentAlignment.MiddleCenter;
        b.TextAlign = ContentAlignment.MiddleCenter;
        b.TextImageRelation = TextImageRelation.ImageBeforeText;
        b.DpiChangedAfterParent += (_, _) => Apply();
    }
}
