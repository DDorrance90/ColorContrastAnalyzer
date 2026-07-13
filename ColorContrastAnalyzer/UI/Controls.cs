using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ColorContrastAnalyzer.UI;

/// <summary>A flat white card with a subtle border.</summary>
internal class Card : Panel
{
    public const int Pad = 20;

    public Card()
    {
        BackColor = Theme.CardBack;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Margin = new Padding(0, 0, 12, 12);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.CardBorder);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}

/// <summary>
/// A rounded pass/fail pill
/// </summary>
internal sealed class PillBadge : Control
{
    private static readonly Font BadgeFont = new("Segoe UI", 9f);
    private static readonly Font BadgeBoldFont = new("Segoe UI", 9f, FontStyle.Bold);
    private const int IconLogical = 13; // status glyph size in DIPs

    private readonly string _caption;
    private bool _pass;

    public PillBadge(string caption)
    {
        _caption = caption;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Font = BadgeFont;
        Margin = new Padding(0, 3, 10, 3);
        TabStop = false;
        AccessibleRole = AccessibleRole.StaticText;

        int prefixW = IconLogical + 6 + TextRenderer.MeasureText("Fail", BadgeBoldFont).Width;
        int captionW = TextRenderer.MeasureText(_caption, BadgeFont).Width;
        Size = new Size(14 + prefixW + 8 + captionW + 14, 30);
        UpdateAccessibility();
    }

    public bool Pass
    {
        get => _pass;
        set { _pass = value; UpdateAccessibility(); Invalidate(); }
    }

    private void UpdateAccessibility()
        => AccessibleName = $"{_caption}: {(_pass ? "Pass" : "Fail")}";

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.CardBack);

        using var path = Theme.RoundedRect(new Rectangle(0, 0, Width - 1, Height - 1), (Height - 1) / 2);
        using var back = new SolidBrush(_pass ? Theme.PassBack : Theme.FailBack);
        g.FillPath(back, path);

        Color fore = _pass ? Theme.PassText : Theme.FailText;
        string word = _pass ? "Pass" : "Fail";
        const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        int x = 14;

        // Status glyph (green check / red cross) in place of the old ✓/✗ characters.
        Bitmap icon = Icons.Get(_pass ? Icons.Check : Icons.Cross, IconLogical, DeviceDpi);
        g.DrawImage(icon, x, (Height - icon.Height) / 2);
        x += icon.Width + 6;

        TextRenderer.DrawText(g, word, BadgeBoldFont, new Rectangle(x, 0, Width - x, Height), fore, flags);
        x += TextRenderer.MeasureText(g, word, BadgeBoldFont, Size, flags).Width + 8;
        TextRenderer.DrawText(g, _caption, BadgeFont, new Rectangle(x, 0, Width - x, Height), fore, flags);
    }
}
