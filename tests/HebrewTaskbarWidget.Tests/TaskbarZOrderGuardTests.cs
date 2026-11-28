using System.Diagnostics;
using System.Runtime.InteropServices;
using HebrewTaskbarWidget.Interop;
using HebrewTaskbarWidget.Services;
using Microsoft.UI.Dispatching;
using Xunit;
using Xunit.Abstractions;

namespace HebrewTaskbarWidget.Tests;

/// <summary>מעלים את שורת המשימות האמיתית מעל חלון בדיקה ובודקים שהשומר מחזיר אותו. בלי שורת משימות לא נבדק כלום.
/// חלון הבדיקה שקוף לגמרי (שכבה עם אלפא 0), לא מקבל לחיצות ולא פעיל, ולכן לא נראה על המסך.</summary>
[Collection("Taskbar")]
public class TaskbarZOrderGuardTests
{
    private readonly ITestOutputHelper _output;

    public TaskbarZOrderGuardTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void Guard_KeepsWidgetAboveTaskbar()
    {
        IntPtr tray = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (tray == IntPtr.Zero)
        {
            return;
        }

        using var ui = new UiThread();
        IntPtr hwnd = ui.Invoke(CreateInvisibleTopmostWindow);
        TaskbarZOrderGuard guard = ui.Invoke(() => new TaskbarZOrderGuard(hwnd, ui.Queue));
        try
        {
            ui.Invoke(guard.Start);
            Assert.True(WaitUntil(() => !IsAbove(tray, hwnd), TimeSpan.FromSeconds(1)), "החלון לא עלה מעל שורת המשימות בהפעלה");

            // החלון בבעלות שורת המשימות, ולכן Windows עצמו מעלה אותו יחד איתה - בלי רגע מוסתר.
            for (int i = 0; i < 5; i++)
            {
                RaiseTaskbar(tray);
                Assert.False(IsAbove(tray, hwnd), "שורת המשימות עלתה מעל החלון");
            }

            // רשת הביטחון, למקרה שאין בעלות (למשל רגע אחרי ש-Explorer עלה מחדש):
            // מבטלים את הבעלות, מעלים את שורת המשימות, והשומר מחזיר את החלון.
            ui.Invoke(() =>
            {
                NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWLP_HWNDPARENT, IntPtr.Zero);
                RaiseTaskbar(tray);
                Assert.True(IsAbove(tray, hwnd), "הסימולציה לא העלתה את שורת המשימות");
            });

            var stopwatch = Stopwatch.StartNew();
            Assert.True(WaitUntil(() => !IsAbove(tray, hwnd), TimeSpan.FromSeconds(1)), "השומר לא החזיר את החלון מעל שורת המשימות");
            _output.WriteLine($"הוחזר מעל שורת המשימות אחרי {stopwatch.ElapsedMilliseconds} מ\"ש");
            // מאירוע שינוי הסדר או לכל המאוחר מהטיימר (כל 100 מ"ש). ב-Windows 11 החדש העלאת שורת המשימות
            // לא תמיד מדווחת כ-EVENT_OBJECT_REORDER, ולכן הגבול הוא של הטיימר.
            Assert.True(stopwatch.ElapsedMilliseconds < 200, $"{stopwatch.ElapsedMilliseconds} ms");

            // והבעלות חוזרת בבדיקה הבאה של הטיימר.
            Assert.True(WaitUntil(() => NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWLP_HWNDPARENT) == tray, TimeSpan.FromSeconds(1)), "הבעלות לא חזרה");
        }
        finally
        {
            ui.Invoke(() =>
            {
                guard.Dispose();
                DestroyWindow(hwnd);
            });
        }
    }

    [Fact]
    public void Guard_MakesTaskbarTheOwner_WithoutAttachingInput_AndRestoresOnDispose()
    {
        IntPtr tray = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (tray == IntPtr.Zero)
        {
            return;
        }

        using var ui = new UiThread();
        IntPtr hwnd = ui.Invoke(CreateInvisibleTopmostWindow);
        ui.Invoke(() =>
        {
            IntPtr originalOwner = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWLP_HWNDPARENT);
            var guard = new TaskbarZOrderGuard(hwnd, ui.Queue);
            try
            {
                guard.Start();
                Assert.Equal(tray, NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWLP_HWNDPARENT));

                // ניתוק שמצליח = התורים היו מחוברים. אחרי Start הם כבר מנותקים.
                uint trayThread = NativeMethods.GetWindowThreadProcessId(tray, out _);
                Assert.False(NativeMethods.AttachThreadInput(NativeMethods.GetCurrentThreadId(), trayThread, false), "תורי הקלט עדיין מחוברים לשורת המשימות");

                guard.Dispose();
                Assert.Equal(originalOwner, NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWLP_HWNDPARENT));
            }
            finally
            {
                guard.Dispose();
                DestroyWindow(hwnd);
            }
        });
    }

    /// <summary>פותח את התחל באמת ובודק שהחלון עובר לשכבה של שורת המשימות.
    /// רק עם TARICHON_INTERACTIVE_TESTS=1, כי זה פותח את התפריט על המסך.</summary>
    [Fact]
    public void Guard_KeepsWidgetWithTaskbar_WhileStartMenuIsOpen()
    {
        IntPtr tray = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (Environment.GetEnvironmentVariable("TARICHON_INTERACTIVE_TESTS") != "1" || tray == IntPtr.Zero)
        {
            return;
        }

        using var ui = new UiThread();
        IntPtr hwnd = ui.Invoke(CreateInvisibleTopmostWindow);
        TaskbarZOrderGuard guard = ui.Invoke(() => new TaskbarZOrderGuard(hwnd, ui.Queue));
        bool startOpen = false;
        try
        {
            ui.Invoke(guard.Start);
            Thread.Sleep(100);

            PressKey(0x5B); // Windows
            startOpen = true;
            WaitUntil(() => Band(tray) != Band(hwnd) || Band(tray) > 1, TimeSpan.FromSeconds(2));
            Thread.Sleep(300);
            uint trayBand = Band(tray);
            uint widgetBand = Band(hwnd);
            bool trayAbove = IsAbove(tray, hwnd);
            _output.WriteLine($"התחל פתוח: שכבת שורת המשימות {trayBand}, שכבת החלון {widgetBand}, שורת המשימות מעליו: {trayAbove}");

            Assert.True(trayBand > 1, "תפריט ההתחל לא נפתח (שורת המשימות לא עברה שכבה)");
            Assert.Equal(trayBand, widgetBand);
            Assert.False(trayAbove);

            PressKey(0x1B); // Escape
            startOpen = false;
            Thread.Sleep(400);
            Assert.False(IsAbove(tray, hwnd), "אחרי סגירת התחל שורת המשימות מעל החלון");
        }
        finally
        {
            if (startOpen)
            {
                PressKey(0x1B);
            }

            ui.Invoke(() =>
            {
                guard.Dispose();
                DestroyWindow(hwnd);
            });
        }
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowBand(IntPtr hwnd, out uint band);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extraInfo);

    private static uint Band(IntPtr hwnd) => GetWindowBand(hwnd, out uint band) ? band : 0;

    private static void PressKey(byte vk)
    {
        keybd_event(vk, 0, 0, UIntPtr.Zero);
        keybd_event(vk, 0, 2, UIntPtr.Zero);
    }

    [Fact]
    public void ChevronLookup_DoesNotBlockTheUiThread()
    {
        if (NativeMethods.FindWindow("Shell_TrayWnd", null) == IntPtr.Zero)
        {
            return;
        }

        // הקריאה הראשונה ממתינה לתוצאה הראשונה מהרקע; אחריה - רק קריאת התוצאה.
        bool found = TaskbarClockLocator.TryLocateChevronButton(out RECT first);

        var stopwatch = Stopwatch.StartNew();
        for (int i = 0; i < 20; i++)
        {
            Assert.Equal(found, TaskbarClockLocator.TryLocateChevronButton(out RECT again));
            if (found)
            {
                Assert.InRange(Math.Abs(first.Left - again.Left), 0, 40);
            }
        }

        double perCall = stopwatch.Elapsed.TotalMilliseconds / 20;
        _output.WriteLine($"נמצא: {found} ({first.Left},{first.Top},{first.Right},{first.Bottom}), {perCall:0.00} מ\"ש לקריאה");
        Assert.True(perCall < 5, $"{perCall:0.00} ms per call");
    }

    /// <summary>תהליכון ממשק עם DispatcherQueue, כמו של הוידג'ט: מריץ את הטיימרים ואת אירועי המערכת.</summary>
    private sealed class UiThread : IDisposable
    {
        private readonly DispatcherQueueController _controller = CreateController();

        /// <summary>testhost.exe לא מצהיר על מחלקות Windows App SDK; ההצהרות נלקחות מה-manifest של התוכנה,
        /// שמועתקת לתיקיית הבדיקות.</summary>
        private static DispatcherQueueController CreateController()
        {
            var context = new ACTCTXW
            {
                cbSize = Marshal.SizeOf<ACTCTXW>(),
                dwFlags = ACTCTX_FLAG_RESOURCE_NAME_VALID | ACTCTX_FLAG_ASSEMBLY_DIRECTORY_VALID,
                lpSource = Path.Combine(AppContext.BaseDirectory, "HebrewTaskbarWidget.exe"),
                lpAssemblyDirectory = AppContext.BaseDirectory,
                lpResourceName = (IntPtr)1,
            };
            IntPtr handle = CreateActCtxW(ref context);
            Assert.True(handle != new IntPtr(-1), $"CreateActCtx נכשל: {Marshal.GetLastPInvokeError()}");
            Assert.True(ActivateActCtx(handle, out IntPtr cookie));
            try
            {
                return DispatcherQueueController.CreateOnDedicatedThread();
            }
            finally
            {
                DeactivateActCtx(0, cookie);
            }
        }

        public DispatcherQueue Queue => _controller.DispatcherQueue;

        public T Invoke<T>(Func<T> func)
        {
            T result = default!;
            Invoke(() => { result = func(); });
            return result;
        }

        public void Invoke(Action action)
        {
            Exception? error = null;
            using var done = new ManualResetEventSlim();
            Assert.True(Queue.TryEnqueue(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    error = ex;
                }
                finally
                {
                    done.Set();
                }
            }));
            Assert.True(done.Wait(TimeSpan.FromSeconds(10)), "תהליכון הממשק לא הגיב");
            if (error is not null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
            }
        }

        public void Dispose() => _controller.ShutdownQueueAsync().AsTask().Wait(TimeSpan.FromSeconds(5));
    }

    /// <summary>חלון עליון בגודל 40x20, שקוף לגמרי ולא פעיל - כמו הוידג'ט, אבל לא נראה.</summary>
    private static IntPtr CreateInvisibleTopmostWindow()
    {
        const uint WS_POPUP = 0x80000000;
        const uint exStyle = NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE
            | NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TRANSPARENT;
        IntPtr hwnd = CreateWindowExW(exStyle, "STATIC", "TarichonGuardTest", WS_POPUP, 0, 0, 40, 20,
            IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        Assert.NotEqual(IntPtr.Zero, hwnd);
        Assert.True(SetLayeredWindowAttributes(hwnd, 0, 0, LWA_ALPHA));
        NativeMethods.ShowWindow(hwnd, SW_SHOWNOACTIVATE);
        return hwnd;
    }

    /// <summary>מה ש-Explorer עושה בכל לחיצה על שורת המשימות.</summary>
    private static void RaiseTaskbar(IntPtr tray) =>
        NativeMethods.SetWindowPos(tray, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);

    private static bool IsAbove(IntPtr upper, IntPtr lower)
    {
        IntPtr window = lower;
        for (int i = 0; i < 4096; i++)
        {
            window = NativeMethods.GetWindow(window, NativeMethods.GW_HWNDPREV);
            if (window == IntPtr.Zero)
            {
                return false;
            }

            if (window == upper)
            {
                return true;
            }
        }

        return false;
    }

    private static bool WaitUntil(Func<bool> condition, TimeSpan timeout)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < timeout)
        {
            if (condition())
            {
                return true;
            }

            Thread.Sleep(2);
        }

        return condition();
    }

    private const uint ACTCTX_FLAG_ASSEMBLY_DIRECTORY_VALID = 0x4, ACTCTX_FLAG_RESOURCE_NAME_VALID = 0x8;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ACTCTXW
    {
        public int cbSize;
        public uint dwFlags;
        public string lpSource;
        public ushort wProcessorArchitecture, wLangId;
        public string? lpAssemblyDirectory;
        public IntPtr lpResourceName;
        public string? lpApplicationName;
        public IntPtr hModule;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateActCtxW(ref ACTCTXW context);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ActivateActCtx(IntPtr context, out IntPtr cookie);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeactivateActCtx(uint flags, IntPtr cookie);

    private const int SW_SHOWNOACTIVATE = 4;
    private const uint LWA_ALPHA = 0x2;

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowExW(uint exStyle, string className, string windowName, uint style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hwnd);
}
