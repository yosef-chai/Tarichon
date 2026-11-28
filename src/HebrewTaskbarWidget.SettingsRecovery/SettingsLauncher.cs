using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace HebrewTaskbarWidget.SettingsRecovery;

/// <summary>
/// פותח את פאנל ההגדרות דרך HebrewTaskbarWidget.exe שבאותה תיקייה, בתהליך נפרד מהוידג'ט שאולי כבר רץ.
/// </summary>
internal static partial class SettingsLauncher
{
    private const uint MB_ICONERROR = 0x10, MB_RTLREADING = 0x2000, MB_RIGHT = 0x80000;

    [STAThread]
    private static int Main()
    {
        string exe = Path.Combine(AppContext.BaseDirectory, "HebrewTaskbarWidget.exe");
        try
        {
            using Process? _ = Process.Start(new ProcessStartInfo(exe, "--settings")
            {
                UseShellExecute = false,
                WorkingDirectory = AppContext.BaseDirectory,
            });
            return 0;
        }
        catch (Exception ex) when (ex is Win32Exception or FileNotFoundException or InvalidOperationException)
        {
            _ = MessageBoxW(0, $"לא ניתן לפתוח את הגדרות תאריכון.\n{exe}\n\n{ex.Message}", "הגדרות תאריכון",
                MB_ICONERROR | MB_RTLREADING | MB_RIGHT);
            return 1;
        }
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBoxW(nint hwnd, string text, string caption, uint type);
}
