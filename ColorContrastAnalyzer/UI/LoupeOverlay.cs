using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using ColorContrastAnalyzer.Core;
using ColorContrastAnalyzer.Native;

namespace ColorContrastAnalyzer.UI;

/// <summary>
/// A borderless, top-most, non-activating circular magnifier that follows the sample
/// point.
/// </summary>
internal sealed class LoupeOverlay : Form
{
    public const int CaptureSize = 31;   // odd → a real center pixel
    private const int Zoom = 9;          // 31 * 9 = 279px magnified grid
    private const int Grid = CaptureSize * Zoom;
    private const int Diameter = Grid + 2;


    private static readonly Font ReadoutFont = new("Consolas", 9.5f, FontStyle.Bold);
    private static readonly Pen GridPen = new(Color.FromArgb(40, 128, 128, 128));
    private static readonly Pen BorderPen = new(Color.White, 2);
    private static readonly Pen CenterOuterPen = new(Color.Black, 3);
    private static readonly Pen CenterInnerPen = new(Color.White, 1);
    private static readonly SolidBrush ReadoutBackBrush = new(Color.FromArgb(175, 0, 0, 0));
    private static readonly StringFormat CenteredFormat = new()
    {
        Alignment = StringAlignment.Center,
        LineAlignment = StringAlignment.Center,
    };

    private Bitmap? _region;
    private Color _center = Color.Black;
    private Point _samplePoint;

    public LoupeOverlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        Width = Diameter;
        Height = Diameter;
        BackColor = Color.Black;

        // Clip the whole window to a circle.
        var path = new GraphicsPath();
        path.AddEllipse(0, 0, Width, Height);
        Region = new Region(path);
    }

    // Never steal focus from the app under the cursor.
    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int WS_EX_TOOLWINDOW = 0x00000080;
            const int WS_EX_NOACTIVATE = 0x08000000;
            const int WS_EX_TOPMOST = 0x00000008;
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
            return cp;
        }
    }

    /// <summary>Push a new frame: the captured region, its center color, and where we're sampling.</summary>
    public void UpdateFrame(Point samplePoint, Bitmap region, Color center)
    {
        _region?.Dispose();
        _region = region;
        _center = center;
        _samplePoint = samplePoint;
        Reposition();
        Invalidate();
    }

    /// <summary>Place the loupe near the sample point, flipping away from screen edges.</summary>
    private void Reposition()
    {
        Rectangle wa = Screen.FromPoint(_samplePoint).Bounds;
        int x = _samplePoint.X + 24;
        int y = _samplePoint.Y + 24;
        if (x + Width > wa.Right) x = _samplePoint.X - Width - 24;
        if (y + Height > wa.Bottom) y = _samplePoint.Y - Height - 24;

        // Use raw SetWindowPos in physical coordinates and never activate.
        Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, x, y, Width, Height,
            Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Black);

        // Confine the magnified content to the inner circle.
        using (var contentClip = new GraphicsPath())
        {
            contentClip.AddEllipse(2, 2, Width - 4, Height - 4);
            g.SetClip(contentClip);

            if (_region != null)
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(_region, new Rectangle(1, 1, Grid, Grid),
                    new Rectangle(0, 0, CaptureSize, CaptureSize), GraphicsUnit.Pixel);
            }

            // Faint grid lines so individual pixels are legible.
            for (int i = 0; i <= CaptureSize; i++)
            {
                g.DrawLine(GridPen, 1 + i * Zoom, 1, 1 + i * Zoom, 1 + Grid);
                g.DrawLine(GridPen, 1, 1 + i * Zoom, 1 + Grid, 1 + i * Zoom);
            }

            // Highlight the exact center pixel (the one that will be committed).
            int c = CaptureSize / 2;
            var box = new Rectangle(1 + c * Zoom, 1 + c * Zoom, Zoom, Zoom);
            g.DrawRectangle(CenterOuterPen, box);
            g.DrawRectangle(CenterInnerPen, box);

            // Readout strip inside the lower part of the circle.
            var strip = new Rectangle(28, Height - 82, Width - 56, 38);
            g.FillRectangle(ReadoutBackBrush, strip);
            string text = $"{ColorModels.ToHex(_center)}  rgb({_center.R},{_center.G},{_center.B})";
            g.DrawString(text, ReadoutFont, Brushes.White, strip, CenteredFormat);

            g.ResetClip();
        }

        // Circular border.
        g.DrawEllipse(BorderPen, 1, 1, Width - 3, Height - 3);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _region?.Dispose();
        base.Dispose(disposing);
    }
}
