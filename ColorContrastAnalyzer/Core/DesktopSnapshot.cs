using System.Drawing;
using System.Drawing.Drawing2D;
using ColorContrastAnalyzer.Native;

namespace ColorContrastAnalyzer.Core;

/// <summary>
/// A frozen copy of the entire virtual desktop
/// </summary>
public sealed class DesktopSnapshot : IDisposable
{
    private readonly Bitmap _image;

    /// <summary>Virtual-desktop top-left in physical pixels (may be negative).</summary>
    public Point Origin { get; }

    /// <summary>Full snapshot bounds in physical virtual-desktop coordinates.</summary>
    public Rectangle Bounds { get; }

    private DesktopSnapshot(Bitmap image, Point origin)
    {
        _image = image;
        Origin = origin;
        Bounds = new Rectangle(origin, image.Size);
    }

    /// <summary>BitBlt the whole virtual desktop into a managed bitmap.</summary>
    public static DesktopSnapshot Capture()
    {
        Rectangle vb = ScreenColorReader.GetVirtualScreenBounds();
        IntPtr screenDc = Win32.GetDC(IntPtr.Zero);
        IntPtr memDc = Win32.CreateCompatibleDC(screenDc);
        IntPtr bmp = Win32.CreateCompatibleBitmap(screenDc, vb.Width, vb.Height);
        try
        {
            IntPtr oldBmp = Win32.SelectObject(memDc, bmp);
            Win32.BitBlt(memDc, 0, 0, vb.Width, vb.Height, screenDc, vb.Left, vb.Top,
                Win32.SRCCOPY | Win32.CAPTUREBLT);
            // Deselect BEFORE reading the bits out: GetDIBits (used by FromHbitmap)
            // requires that the bitmap not be selected into any DC.
            Win32.SelectObject(memDc, oldBmp);
            using var fromHandle = Image.FromHbitmap(bmp);
            return new DesktopSnapshot(new Bitmap(fromHandle), vb.Location);
        }
        finally
        {
            Win32.DeleteObject(bmp);
            Win32.DeleteDC(memDc);
            Win32.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    /// <summary>Color at a physical virtual-desktop coordinate; black if out of bounds.</summary>
    public Color ReadPixel(int virtualX, int virtualY)
    {
        int x = virtualX - Origin.X;
        int y = virtualY - Origin.Y;
        if (x < 0 || y < 0 || x >= _image.Width || y >= _image.Height) return Color.Black;
        Color c = _image.GetPixel(x, y);
        return Color.FromArgb(255, c.R, c.G, c.B);
    }

    /// <summary>
    /// Crop a size×size block centered on a virtual coordinate for the loupe. Areas
    /// outside the snapshot (near screen edges) are left black. Caller owns the bitmap.
    /// </summary>
    public Bitmap CaptureRegion(int virtualCenterX, int virtualCenterY, int size)
    {
        int half = size / 2;
        var region = new Bitmap(size, size);
        using var g = Graphics.FromImage(region);
        g.Clear(Color.Black);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;

        int sx = virtualCenterX - Origin.X - half;
        int sy = virtualCenterY - Origin.Y - half;
        int ix0 = Math.Max(0, sx);
        int iy0 = Math.Max(0, sy);
        int ix1 = Math.Min(_image.Width, sx + size);
        int iy1 = Math.Min(_image.Height, sy + size);
        if (ix1 > ix0 && iy1 > iy0)
        {
            var dest = new Rectangle(ix0 - sx, iy0 - sy, ix1 - ix0, iy1 - iy0);
            g.DrawImage(_image, dest, ix0, iy0, ix1 - ix0, iy1 - iy0, GraphicsUnit.Pixel);
        }
        return region;
    }

    public void Dispose() => _image.Dispose();
}
