using ColorContrastAnalyzer.Native;
using ColorContrastAnalyzer.UI;

namespace ColorContrastAnalyzer;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Belt-and-suspenders alongside app.manifest: assert PerMonitorV2 before any
        // window exists. Must run first so no HWND is created under the wrong context.
        try
        {
            Win32.SetProcessDpiAwarenessContext(Win32.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        }
        catch
        {
            // Older Windows without SetProcessDpiAwarenessContext: the manifest still applies.
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
