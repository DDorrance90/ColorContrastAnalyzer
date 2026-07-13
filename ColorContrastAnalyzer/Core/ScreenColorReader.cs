using System.Drawing;
using ColorContrastAnalyzer.Native;

namespace ColorContrastAnalyzer.Core;

/// <summary>
/// Cursor position and virtual-desktop geometry in TRUE physical coordinates.Actual pixel reads go
/// through <see cref="DesktopSnapshot"/> so hover states can't alter the measurement.
/// </summary>
public static class ScreenColorReader
{
    /// <summary>Current cursor position in physical virtual-desktop pixels.</summary>
    public static Point GetCursorPosition()
    {
        Win32.GetCursorPos(out Win32.POINT p);
        return new Point(p.X, p.Y);
    }

    /// <summary>Bounds of the whole virtual desktop in physical pixels (may have negative origin).</summary>
    public static Rectangle GetVirtualScreenBounds() => new(
        Win32.GetSystemMetrics(Win32.SM_XVIRTUALSCREEN),
        Win32.GetSystemMetrics(Win32.SM_YVIRTUALSCREEN),
        Win32.GetSystemMetrics(Win32.SM_CXVIRTUALSCREEN),
        Win32.GetSystemMetrics(Win32.SM_CYVIRTUALSCREEN));
}
