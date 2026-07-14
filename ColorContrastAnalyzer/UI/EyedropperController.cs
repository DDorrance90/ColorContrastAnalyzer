using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ColorContrastAnalyzer.Core;
using ColorContrastAnalyzer.Native;

namespace ColorContrastAnalyzer.UI;

/// <summary>
/// Drives a single "pick a color from the screen" session. On start it hides the main
/// window and freezes a snapshot of the whole desktop; every reading then comes from
/// that snapshot. Low-level hooks capture the commit click and keys.
/// </summary>
internal sealed class EyedropperController : IDisposable
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 16 }; // ~60 Hz
    private LoupeOverlay? _loupe;
    private DesktopSnapshot? _snapshot;
    private Form? _owner;


    private readonly Win32.HookProc _mouseProc;
    private readonly Win32.HookProc _keyboardProc;
    private IntPtr _mouseHook;
    private IntPtr _keyboardHook;

    private bool _active;
    private Size _nudge;            // arrow-key offset from the cursor, in physical pixels
    private Point _samplePoint;     // where we're currently reading
    private bool _hasFrame;         // false until the first loupe frame is rendered
    private Action<Color>? _onCommit;
    private Action? _onCancel;

    public EyedropperController()
    {
        _mouseProc = MouseHookProc;
        _keyboardProc = KeyboardHookProc;
        _timer.Tick += (_, _) => Sample();
    }

    public bool IsActive => _active;

    /// <summary>
    /// Begin a pick session. The owner window is hidden while picking so it isn't baked
    /// into the frozen snapshot. <paramref name="onCommit"/> receives the chosen color.
    /// Any failure to set up (capture error, hook rejection) restores the owner window.
    /// </summary>
    public async void Start(Form owner, Action<Color> onCommit, Action? onCancel = null)
    {
        if (_active) return;
        _owner = owner;
        _onCommit = onCommit;
        _onCancel = onCancel;
        _nudge = Size.Empty;
        _hasFrame = false;
        _active = true;

        try
        {
            owner.Hide();
            await Task.Delay(180);
            if (!_active) return;

            _snapshot = DesktopSnapshot.Capture();

            _loupe = new LoupeOverlay();
            _loupe.Show();

            IntPtr hMod = Win32.GetModuleHandle(null);
            _mouseHook = Win32.SetWindowsHookEx(Win32.WH_MOUSE_LL, _mouseProc, hMod, 0);
            _keyboardHook = Win32.SetWindowsHookEx(Win32.WH_KEYBOARD_LL, _keyboardProc, hMod, 0);
            if (_mouseHook == IntPtr.Zero || _keyboardHook == IntPtr.Zero)
            {
                Cancel();
                return;
            }

            _timer.Start();
            Sample();
        }
        catch
        {
            Cancel();
        }
    }

    private void Sample()
    {
        if (_snapshot == null) return;

        Point cursor = ScreenColorReader.GetCursorPosition();
        Point p = new(cursor.X + _nudge.Width, cursor.Y + _nudge.Height);

        Rectangle b = _snapshot.Bounds;
        p.X = Math.Clamp(p.X, b.Left, b.Right - 1);
        p.Y = Math.Clamp(p.Y, b.Top, b.Bottom - 1);

        // Fold the clamped position back into the nudge offset so it never
        // accumulates past the screen edge. Otherwise a nudge pushed off-screen
        // has to be "unwound" before the sample point moves again.
        _nudge = new Size(p.X - cursor.X, p.Y - cursor.Y);

        if (_hasFrame && p == _samplePoint) return;
        _samplePoint = p;
        _hasFrame = true;

        Bitmap region = _snapshot.CaptureRegion(p.X, p.Y, LoupeOverlay.CaptureSize);
        Color center = _snapshot.ReadPixel(p.X, p.Y);
        _loupe?.UpdateFrame(p, region, center);
    }

    private void Commit()
    {
        if (!_active) return;
        Color c = _snapshot?.ReadPixel(_samplePoint.X, _samplePoint.Y) ?? Color.Black;
        var cb = _onCommit;
        Stop();
        cb?.Invoke(c);
    }

    private void Cancel()
    {
        if (!_active) return;
        var cb = _onCancel;
        Stop();
        cb?.Invoke();
    }

    private void Stop()
    {
        _active = false;
        _timer.Stop();
        if (_mouseHook != IntPtr.Zero) { Win32.UnhookWindowsHookEx(_mouseHook); _mouseHook = IntPtr.Zero; }
        if (_keyboardHook != IntPtr.Zero) { Win32.UnhookWindowsHookEx(_keyboardHook); _keyboardHook = IntPtr.Zero; }
        _loupe?.Close();
        _loupe?.Dispose();
        _loupe = null;
        _snapshot?.Dispose();
        _snapshot = null;
        if (_owner is { IsDisposed: false })
        {
            _owner.Show();
            _owner.Activate();
        }
        _owner = null;
    }

    private IntPtr MouseHookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _active)
        {
            switch ((int)wParam)
            {
                case Win32.WM_LBUTTONDOWN:
                    BeginInvokeCommit();
                    return new IntPtr(1);
                case Win32.WM_RBUTTONDOWN:
                    BeginInvokeCancel();
                    return new IntPtr(1);
                case Win32.WM_LBUTTONUP:
                case Win32.WM_RBUTTONUP:
                    return new IntPtr(1);
                case Win32.WM_MOUSEWHEEL:
                    return new IntPtr(1);
            }
        }
        return Win32.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private IntPtr KeyboardHookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _active && ((int)wParam == Win32.WM_KEYDOWN || (int)wParam == Win32.WM_SYSKEYDOWN))
        {
            var data = Marshal.PtrToStructure<Win32.KBDLLHOOKSTRUCT>(lParam);
            switch ((int)data.vkCode)
            {
                case Win32.VK_ESCAPE: BeginInvokeCancel(); return new IntPtr(1);
                case Win32.VK_RETURN: BeginInvokeCommit(); return new IntPtr(1);
                case Win32.VK_LEFT: _nudge.Width--; return new IntPtr(1);
                case Win32.VK_RIGHT: _nudge.Width++; return new IntPtr(1);
                case Win32.VK_UP: _nudge.Height--; return new IntPtr(1);
                case Win32.VK_DOWN: _nudge.Height++; return new IntPtr(1);
            }
        }
        return Win32.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
    }

    // Marshal back onto the UI thread before touching windows/unhooking, so we never
    // tear down a hook from inside its own callback.
    private void BeginInvokeCommit() => _loupe?.BeginInvoke(new Action(Commit));
    private void BeginInvokeCancel() => _loupe?.BeginInvoke(new Action(Cancel));

    public void Dispose()
    {
        Stop();
        _timer.Dispose();
    }
}
