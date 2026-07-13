using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ColorContrastAnalyzer.UI;

/// <summary>Shared palette, fonts, and styling helpers for a flat, modern look.</summary>
internal static class Theme
{
    // Window & surfaces
    public static readonly Color WindowBack = Color.FromArgb(243, 244, 246);
    public static readonly Color HeaderBack = Color.FromArgb(30, 41, 59);
    public static readonly Color HeaderMuted = Color.FromArgb(203, 213, 225);
    public static readonly Color CardBack = Color.White;
    public static readonly Color CardBorder = Color.FromArgb(226, 232, 240);
    public static readonly Color SwatchBorder = Color.FromArgb(203, 213, 225); // visible even around a white swatch

    // Text
    public static readonly Color TextPrimary = Color.FromArgb(15, 23, 42);
    public static readonly Color TextMuted = Color.FromArgb(100, 116, 139);

    // States (light backgrounds + dark text for badges)
    public static readonly Color PassText = Color.FromArgb(22, 101, 52);
    public static readonly Color PassBack = Color.FromArgb(220, 252, 231);
    public static readonly Color FailText = Color.FromArgb(153, 27, 27);
    public static readonly Color FailBack = Color.FromArgb(254, 226, 226);

    // Ratio readout colors on the dark header
    public static readonly Color RatioPass = Color.FromArgb(74, 222, 128);
    public static readonly Color RatioWarn = Color.FromArgb(251, 191, 36);
    public static readonly Color RatioFail = Color.FromArgb(248, 113, 113);

    // Accent (primary buttons)
    public static readonly Color AccentBack = Color.FromArgb(37, 99, 235);
    public static readonly Color AccentHover = Color.FromArgb(29, 78, 216);

    // Fonts
    public static readonly Font Base = new("Segoe UI", 9.75f);
    public static readonly Font Small = new("Segoe UI", 8.5f);
    public static readonly Font SectionTitle = new("Segoe UI Semibold", 10.5f);
    public static readonly Font Mono = new("Consolas", 11f);
    public static readonly Font RatioBig = new("Segoe UI", 28f, FontStyle.Bold);

    public static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        int d = Math.Max(2, radius * 2);
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>Flat button styling; accent = filled blue primary action.</summary>
    public static void StyleButton(Button b, bool accent = false)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.AutoSize = true;
        b.Font = Base;
        b.Padding = new Padding(8, 3, 8, 3);
        b.Cursor = Cursors.Hand;
        b.FlatAppearance.BorderSize = 1;
        if (accent)
        {
            b.BackColor = AccentBack;
            b.ForeColor = Color.White;
            b.FlatAppearance.BorderColor = AccentBack;
            b.FlatAppearance.MouseOverBackColor = AccentHover;
        }
        else
        {
            b.BackColor = Color.White;
            b.ForeColor = TextPrimary;
            b.FlatAppearance.BorderColor = CardBorder;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 245, 249);
        }
    }
}
