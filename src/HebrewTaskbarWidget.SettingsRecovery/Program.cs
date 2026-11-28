using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace HebrewTaskbarWidget
{
    /// <summary>בודקת את גרסת Windows לפני ש-WinUI עולה: מתחת ל-1809 אין Windows App SDK
    /// והתהליך היה נופל בלי הסבר.</summary>
    public static partial class Program
    {
        private const int Windows10_1809 = 17763;
        private const uint MB_ICONERROR = 0x10, MB_RTLREADING = 0x2000, MB_RIGHT = 0x80000;

        [STAThread]
        private static int Main(string[] args)
        {
            if (Environment.OSVersion.Version.Build < Windows10_1809)
            {
                _ = MessageBoxW(0, "תאריכון דורש Windows 10 גרסה 1809 ומעלה.", "תאריכון", MB_ICONERROR | MB_RTLREADING | MB_RIGHT);
                return 1;
            }

            WinRT.ComWrappersSupport.InitializeComWrappers();
            Application.Start(_p =>
            {
                var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
                SynchronizationContext.SetSynchronizationContext(context);
                _ = new App(args);
            });
            return Environment.ExitCode;
        }

        [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
        private static partial int MessageBoxW(nint hwnd, string text, string caption, uint type);
    }
}
