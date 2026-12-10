using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.Graphics;
using WinRT.Interop;

namespace HebrewTaskbarWidget.Interop
{
    /// <summary>עזרי חלונות ל-WinUI 3: חלונות צפים, חלון מודאלי, מדידה והמרת יחידות.
    /// AppWindow עובד בפיקסלים פיזיים ו-XAML ב-DIP; Scale ממיר ביניהם.</summary>
    public static partial class WindowHelper
    {
        private const int GWL_EXSTYLE = -20;
        private const uint WM_NCCALCSIZE = 0x0083, WM_NCDESTROY = 0x0082;
        private static readonly UIntPtr FramelessSubclassId = new(0x7A71);

        // מחזיק את ה-delegate של ה-subclass בחיים (אחרת ה-GC אוסף אותו); כל החלונות על תהליכון הממשק
        private static readonly Dictionary<IntPtr, NativeMethods.SubclassProc> FramelessProcs = new();
        private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010, SWP_FRAMECHANGED = 0x0020;
        private const int GWLP_HWNDPARENT = -8;
        private const long WS_EX_TOOLWINDOW = 0x00000080L;
        private const long WS_EX_APPWINDOW = 0x00040000L;
        private const long WS_EX_NOACTIVATE = 0x08000000L;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_TRANSITIONS_FORCEDISABLED = 3;
        private const int DWMWCP_DONOTROUND = 1;
        private const uint DWMWA_COLOR_NONE = 0xFFFFFFFE;
        private const int Windows11 = 22000;

        public static IntPtr GetHwnd(Window window) => WindowNative.GetWindowHandle(window);

        /// <summary>יחס פיקסלים פיזיים ליחידת XAML במסך שבו החלון נמצא כרגע (1.0 = 96 DPI).</summary>
        public static double GetScale(Window window)
        {
            if (window.Content?.XamlRoot is { } root)
            {
                return root.RasterizationScale;
            }

            uint dpi = GetDpiForWindow(GetHwnd(window));
            return dpi == 0 ? 1.0 : dpi / 96.0;
        }

        /// <summary>חלון צף: בלי מסגרת, לא ב-Alt+Tab ולא בשורת המשימות.
        /// noActivate: לחיצה עליו לא לוקחת את המיקוד מהחלון הפעיל.</summary>
        public static void ConfigureFloating(Window window, bool transparent = true, bool topmost = true, bool noActivate = false)
        {
            var presenter = OverlappedPresenter.Create();
            presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsAlwaysOnTop = topmost;
            window.AppWindow.SetPresenter(presenter);
            RemoveFrame(GetHwnd(window));
            try
            {
                window.AppWindow.IsShownInSwitchers = false;
            }
            catch (NotImplementedException)
            {
                // נכשל כשאין ממשק מתג משימות (שולחן עבודה נפרד, Explorer לא רץ); WS_EX_TOOLWINDOW מכסה
            }

            IntPtr hwnd = GetHwnd(window);
            long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE);
            ex = (ex | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW;
            if (noActivate)
            {
                ex |= WS_EX_NOACTIVATE;
            }

            SetWindowLongPtr(hwnd, GWL_EXSTYLE, (IntPtr)ex);

            if (transparent)
            {
                window.SystemBackdrop = new WinUIEx.TransparentTintBackdrop();
                RemoveSystemFrame(hwnd);
            }
        }

        /// <summary>SetBorderAndTitleBar(false, false) משאיר WS_DLGFRAME, שמצייר פס לבן סביב החלון (WindowsAppSDK #3622),
        /// ו-AppWindow מחזיר אותו גם אחרי הסרה. לכן לחלון אין אזור מסגרת בכלל: WM_NCCALCSIZE מחזיר את כל החלון
        /// כאזור התוכן, בלי תלות בסגנון.</summary>
        private static void RemoveFrame(IntPtr hwnd)
        {
            if (FramelessProcs.ContainsKey(hwnd))
            {
                return;
            }

            NativeMethods.SubclassProc proc = FramelessWndProc;
            FramelessProcs[hwnd] = proc;
            if (!NativeMethods.SetWindowSubclass(hwnd, proc, FramelessSubclassId, UIntPtr.Zero))
            {
                FramelessProcs.Remove(hwnd);
                return;
            }

            // חישוב המסגרת מחדש עכשיו, ולא רק בשינוי הגודל הבא
            _ = SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        }

        private static IntPtr FramelessWndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam, UIntPtr id, UIntPtr refData)
        {
            // wParam=TRUE: המלבן המוצע לחלון נשאר כמו שהוא כאזור התוכן, כלומר מסגרת ברוחב 0
            if (msg == WM_NCCALCSIZE && wParam != IntPtr.Zero)
            {
                return IntPtr.Zero;
            }

            if (msg == WM_NCDESTROY && FramelessProcs.Remove(hwnd, out NativeMethods.SubclassProc? proc))
            {
                NativeMethods.RemoveWindowSubclass(hwnd, proc, id);
            }

            return NativeMethods.DefSubclassProc(hwnd, msg, wParam, lParam);
        }

        /// <summary>מסיר את המסגרת הדקה והפינות המעוגלות ש-Windows 11 מוסיף לכל חלון (ב-Windows 10 אין כאלה).</summary>
        public static void RemoveSystemFrame(IntPtr hwnd)
        {
            if (Environment.OSVersion.Version.Build < Windows11)
            {
                return;
            }

            uint none = DWMWA_COLOR_NONE;
            _ = DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref none, sizeof(uint));
            uint corner = DWMWCP_DONOTROUND;
            _ = DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(uint));
        }

        /// <summary>בלי אנימציית הפתיחה והסגירה של המערכת (לחלון עם אנימציה משלו).</summary>
        public static void DisableSystemTransitions(Window window)
        {
            uint on = 1;
            _ = DwmSetWindowAttribute(GetHwnd(window), DWMWA_TRANSITIONS_FORCEDISABLED, ref on, sizeof(uint));
        }

        /// <summary>מציג את החלון בלי להפעיל אותו (בלי לקחת מיקוד מהחלון הנוכחי).</summary>
        public static void ShowWithoutActivating(Window window) => window.AppWindow.Show(activateWindow: false);

        /// <summary>מודד את התוכן (ביחידות XAML) בלי הגבלה, או עד הגבולות הנתונים.</summary>
        public static Size MeasureContent(Window window, double maxWidth = double.PositiveInfinity, double maxHeight = double.PositiveInfinity)
        {
            if (window.Content is not FrameworkElement root)
            {
                return new Size(0, 0);
            }

            root.Measure(new Size(maxWidth, maxHeight));
            return root.DesiredSize;
        }

        /// <summary>משנה את גודל אזור התוכן ליחידות XAML נתונות, לפי קנה המידה של המסך הנוכחי.</summary>
        public static void ResizeClientDip(Window window, double width, double height)
        {
            double scale = GetScale(window);
            var size = new SizeInt32(
                Math.Max(1, (int)Math.Ceiling(width * scale)),
                Math.Max(1, (int)Math.Ceiling(height * scale)));

            // ResizeClient מוסיף מסגרת לפי הסגנון, אבל לחלון בלי מסגרת (RemoveFrame) כל החלון הוא התוכן
            if (FramelessProcs.ContainsKey(GetHwnd(window)))
            {
                window.AppWindow.Resize(size);
            }
            else
            {
                window.AppWindow.ResizeClient(size);
            }
        }

        /// <summary>ממקם כך שאזור התוכן יהיה בדיוק המלבן (פיקסלים): MoveAndResize קובע גודל חיצוני,
        /// ומסגרת של המערכת הייתה חותכת את התוכן.</summary>
        public static void MoveAndResizeClient(Window window, RectInt32 client)
        {
            SizeInt32 outer = window.AppWindow.Size;
            SizeInt32 inner = window.AppWindow.ClientSize;
            int frameX = Math.Max(0, outer.Width - inner.Width);
            int frameY = Math.Max(0, outer.Height - inner.Height);
            window.AppWindow.MoveAndResize(new RectInt32(client.X - frameX / 2, client.Y - frameY / 2, client.Width + frameX, client.Height + frameY));
        }

        /// <summary>אזור העבודה (בלי שורת המשימות) של המסך שבו נמצא החלון, בפיקסלים פיזיים.</summary>
        public static RectInt32 GetWorkArea(Window window) =>
            DisplayArea.GetFromWindowId(window.AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;

        /// <summary>אזור העבודה של המסך שמכיל את הנקודה (פיקסלים פיזיים).</summary>
        public static RectInt32 GetWorkAreaAt(PointInt32 point) =>
            DisplayArea.GetFromPoint(point, DisplayAreaFallback.Nearest).WorkArea;

        /// <summary>ממקם את החלון במרכז חלון הבעלים, או במרכז אזור העבודה, ומוודא שהוא בתוך המסך.</summary>
        public static void CenterOn(Window window, Window? owner)
        {
            SizeInt32 size = window.AppWindow.Size;
            RectInt32 area;
            int cx, cy;
            if (owner is not null && owner.AppWindow is { IsVisible: true } ownerApp)
            {
                area = GetWorkArea(owner);
                cx = ownerApp.Position.X + ownerApp.Size.Width / 2;
                cy = ownerApp.Position.Y + ownerApp.Size.Height / 2;
            }
            else
            {
                area = DisplayArea.Primary.WorkArea;
                cx = area.X + area.Width / 2;
                cy = area.Y + area.Height / 2;
            }

            int x = Math.Clamp(cx - size.Width / 2, area.X, Math.Max(area.X, area.X + area.Width - size.Width));
            int y = Math.Clamp(cy - size.Height / 2, area.Y, Math.Max(area.Y, area.Y + area.Height - size.Height));
            window.AppWindow.Move(new PointInt32(x, y));
        }

        /// <summary>קובע חלון בעלים (Win32): החלון נשאר מעל הבעלים, ונסגר/ממוזער איתו.</summary>
        public static void SetOwner(Window window, IntPtr ownerHwnd) =>
            SetWindowLongPtr(GetHwnd(window), GWLP_HWNDPARENT, ownerHwnd);

        /// <summary>
        /// מציג חלון כמודאלי לחלון הבעלים (הבעלים חסום עד הסגירה) וממתין לסגירתו.
        /// בלי בעלים החלון מוצג רגיל, מעל כל החלונות.
        /// </summary>
        public static Task ShowModalAsync(Window dialog, Window? owner)
        {
            var closed = new TaskCompletionSource();
            dialog.Closed += (_, _) => closed.TrySetResult();

            if (owner is not null && owner.AppWindow is { IsVisible: true })
            {
                SetOwner(dialog, GetHwnd(owner));
                if (dialog.AppWindow.Presenter is OverlappedPresenter presenter)
                {
                    presenter.IsModal = true;
                }
            }

            dialog.Activate();
            return closed.Task;
        }

        /// <summary>סמל התוכנה בשורת הכותרת ובשורת המשימות.</summary>
        public static void SetAppIcon(Window window)
        {
            string icon = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
            if (File.Exists(icon))
            {
                window.AppWindow.SetIcon(icon);
            }
        }

        [LibraryImport("user32.dll")]
        private static partial uint GetDpiForWindow(IntPtr hwnd);

        [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static partial long GetWindowLongPtr(IntPtr hwnd, int index);

        [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static partial IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

        [LibraryImport("dwmapi.dll")]
        private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref uint value, int size);
    }
}
