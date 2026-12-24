using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using HebrewTaskbarWidget.Interop.Uia;
using HebrewTaskbarWidget.Interop;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>מאתר את כפתור השעה במגש של שורת המשימות הראשית, כדי להצמיד אליו את הוידג'ט.
    /// צגים משניים (Shell_SecondaryTrayWnd) לא נתמכים.</summary>
    public static class TaskbarClockLocator
    {
        /// <summary>
        /// מנסה לאתר את מלבן התצוגה (בפיקסלים פיזיים, לא DIP) של שעון/תאריך המערכת.
        /// מחזיר true אם האיתור הצליח.
        /// </summary>
        public static bool TryLocateClock(out RECT clockRect)
        {
            clockRect = default;

            IntPtr trayWnd = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (trayWnd == IntPtr.Zero)
            {
                return false;
            }

            IntPtr notifyWnd = NativeMethods.FindWindowEx(trayWnd, IntPtr.Zero, "TrayNotifyWnd", null);

            // ב-Windows 11 TrayClockWClass מקונן עמוק ולא בן ישיר של TrayNotifyWnd,
            // ולכן חיפוש רקורסיבי ולא FindWindowEx.
            IntPtr clockWnd = FindDescendantByClassName(trayWnd, "TrayClockWClass");

            // סדר עדיפויות: שעון ספציפי -> אזור ההתראות כולו -> שורת המשימות כולה
            IntPtr target = clockWnd != IntPtr.Zero
                ? clockWnd
                : (notifyWnd != IntPtr.Zero ? notifyWnd : trayWnd);

            return NativeMethods.GetWindowRect(target, out clockRect);
        }

        /// <summary>ה-HWND של השעון עצמו, בלי נפילה לאזור ההתראות כמו ב-<see cref="TryLocateClock"/>.
        /// משמש להסתרה ישירה ולהעברת קליקים.</summary>
        public static bool TryLocateClockWindow(out IntPtr clockWnd)
        {
            clockWnd = IntPtr.Zero;

            IntPtr trayWnd = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (trayWnd == IntPtr.Zero)
            {
                return false;
            }

            clockWnd = FindDescendantByClassName(trayWnd, "TrayClockWClass");
            return clockWnd != IntPtr.Zero;
        }

        /// <summary>מלבן כפתור "^": קודם UI Automation (ב-Windows 11 אין HWND לכל כפתור), ואז Win32.
        /// UIA מדווח לפעמים מלבן שגוי כשהתחל נפתח, ולכן מלבן מחוץ לשורת המשימות נדחה.</summary>
        public static bool TryLocateChevronButton(out RECT chevronRect)
        {
            if (!TryGetTaskbarRect(out RECT taskbarRect))
            {
                // אין למה להשוות (מקרה קצה נדיר) - נופלים חזרה לשתי השיטות
                // בלי אימות, עדיף מלנכשל תמיד.
                return TryLocateChevronViaUIAutomation(out chevronRect) || TryLocateChevronViaWin32(out chevronRect);
            }

            if (TryLocateChevronViaUIAutomation(out chevronRect) && IsRectPlausiblyWithinTaskbar(chevronRect, taskbarRect))
            {
                return true;
            }

            if (TryLocateChevronViaWin32(out chevronRect) && IsRectPlausiblyWithinTaskbar(chevronRect, taskbarRect))
            {
                return true;
            }

            chevronRect = default;
            return false;
        }

        /// <summary>מרכז המלבן בתוך שורת המשימות, עם סבלנות של כמה פיקסלים.</summary>
        private static bool IsRectPlausiblyWithinTaskbar(RECT candidate, RECT taskbar)
        {
            const int TolerancePhysicalPixels = 6;

            int centerX = (candidate.Left + candidate.Right) / 2;
            int centerY = (candidate.Top + candidate.Bottom) / 2;

            return centerX >= taskbar.Left - TolerancePhysicalPixels &&
                   centerX <= taskbar.Right + TolerancePhysicalPixels &&
                   centerY >= taskbar.Top - TolerancePhysicalPixels &&
                   centerY <= taskbar.Bottom + TolerancePhysicalPixels;
        }

        // --- UI Automation ברקע: קריאה בין-תהליכית ל-Explorer שנתקעת כשהוא עסוק.
        // הכפתור נמצא פעם אחת, ואחר כך רק המלבן נקרא מחדש; חוט הממשק לוקח את התוצאה האחרונה.

        private static readonly object UiaSync = new();
        private static readonly AutoResetEvent UiaWake = new(false);
        private static readonly ManualResetEventSlim UiaFreshResult = new(false);
        private static readonly TimeSpan UiaRefreshInterval = TimeSpan.FromMilliseconds(400);
        private static readonly TimeSpan UiaIdleAfter = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan UiaFirstResultWait = TimeSpan.FromSeconds(1);

        private static Thread? _uiaThread;
        private static long _uiaLastDemandTicks;
        private static RECT? _uiaChevronRect;
        private static IntPtr _uiaChevronTray;
        private static RECT? _uiaClockRect;

        /// <summary>כפתור השעון של Windows 11, לפי התווים הבלתי נראים (או התאריך) שבשמו.</summary>
        public static bool TryLocateClockButton(out RECT rect)
        {
            TryLocateChevronViaUIAutomation(out _); // מפעיל את לולאת ה-UIA ומשאיר אותה ערה
            lock (UiaSync)
            {
                rect = _uiaClockRect ?? default;
                return _uiaClockRect is not null;
            }
        }

        private static RECT? FindClockRect(IntPtr trayWnd, ref AutomationElement? cachedClock)
        {
            // כמו בחץ: שומרים את הכפתור שנמצא, וסורקים את כל שורת המשימות רק כשהוא כבר לא תקף
            if (cachedClock is not null)
            {
                try
                {
                    UiaRect bounds = cachedClock.Current.BoundingRectangle;
                    if (!bounds.IsEmpty && bounds.Width > 0 && bounds.Height > 0)
                    {
                        return ToRect(bounds);
                    }
                }
                catch
                {
                    // הכפתור הוסר - מחפשים מחדש
                }

                cachedClock = null;
            }

            try
            {
                var condition = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);
                string today = DateTime.Now.ToString("d", AppTimeService.GregorianDisplayCulture);
                foreach (AutomationElement button in AutomationElement.FromHandle(trayWnd)!.FindAll(TreeScope.Descendants, condition))
                {
                    string name = button.Current.Name;
                    if (name.IndexOf(ClockSpaceReserver.Filler) >= 0 || name.Contains(today))
                    {
                        UiaRect bounds = button.Current.BoundingRectangle;
                        if (bounds.IsEmpty)
                        {
                            return null;
                        }

                        cachedClock = button;
                        return ToRect(bounds);
                    }
                }
            }
            catch
            {
                // Explorer עסוק או עולה מחדש: ננסה בסבב הבא
            }

            return null;
        }

        private static bool TryLocateChevronViaUIAutomation(out RECT chevronRect)
        {
            chevronRect = default;

            IntPtr trayWnd = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (trayWnd == IntPtr.Zero)
            {
                return false;
            }

            long now = DateTime.UtcNow.Ticks;
            long previousDemand = Interlocked.Exchange(ref _uiaLastDemandTicks, now);
            lock (UiaSync)
            {
                if (_uiaThread is null)
                {
                    _uiaThread = new Thread(UiaLoop) { IsBackground = true, Name = "Taskbar UI Automation" };
                    _uiaThread.SetApartmentState(ApartmentState.MTA);
                    _uiaThread.Start();
                }
                else if (now - previousDemand >= UiaIdleAfter.Ticks)
                {
                    UiaWake.Set();
                }
            }

            // רק בפעם הראשונה (או אחרי הפסקה) ממתינים לתוצאה - עד שנייה.
            if (!UiaFreshResult.IsSet)
            {
                UiaFreshResult.Wait(UiaFirstResultWait);
            }

            lock (UiaSync)
            {
                if (_uiaChevronRect is RECT rect && _uiaChevronTray == trayWnd)
                {
                    chevronRect = rect;
                    return true;
                }
            }

            return false;
        }

        private static void UiaLoop()
        {
            AutomationElement? cachedChevron = null;
            AutomationElement? cachedClock = null;
            IntPtr cachedTray = IntPtr.Zero;

            while (true)
            {
                bool active = DateTime.UtcNow.Ticks - Interlocked.Read(ref _uiaLastDemandTicks) < UiaIdleAfter.Ticks;
                if (!active)
                {
                    // אף אחד לא מבקש את המיקום (מצב מיקום אחר) - התוצאה תתיישן, אז מוחקים אותה.
                    lock (UiaSync)
                    {
                        _uiaChevronRect = null;
                        UiaFreshResult.Reset();
                    }

                    UiaWake.WaitOne();
                    continue;
                }

                IntPtr trayWnd = NativeMethods.FindWindow("Shell_TrayWnd", null);
                if (trayWnd != cachedTray)
                {
                    cachedChevron = null;
                    cachedClock = null;
                    cachedTray = trayWnd;
                }

                bool completed = false;
                RECT? found = null;
                if (trayWnd != IntPtr.Zero)
                {
                    completed = TryFindChevronRect(trayWnd, ref cachedChevron, out found);
                }

                RECT? clock = trayWnd != IntPtr.Zero && ClockSpaceReserver.IsActive ? FindClockRect(trayWnd, ref cachedClock) : null;

                lock (UiaSync)
                {
                    _uiaClockRect = clock;

                    // חיפוש שנכשל באמצע (Explorer עסוק או עלה מחדש) לא מוחק את המיקום הקודם.
                    if (completed || _uiaChevronTray != trayWnd)
                    {
                        _uiaChevronRect = found;
                        _uiaChevronTray = trayWnd;
                    }

                    UiaFreshResult.Set();
                }

                UiaWake.WaitOne(UiaRefreshInterval);
            }
        }

        /// <summary>
        /// מאתר את כפתור "הצג סמלים מוסתרים" ב-UI Automation. מחזיר false אם
        /// החיפוש נכשל באמצע, ו-true עם rect = null אם הסתיים ולא נמצא כפתור.
        /// </summary>
        private static bool TryFindChevronRect(IntPtr trayWnd, ref AutomationElement? cachedChevron, out RECT? rect)
        {
            rect = null;

            if (cachedChevron is not null)
            {
                try
                {
                    UiaRect bounds = cachedChevron.Current.BoundingRectangle;
                    if (!bounds.IsEmpty && bounds.Width > 0 && bounds.Height > 0)
                    {
                        rect = ToRect(bounds);
                        return true;
                    }
                }
                catch
                {
                    // הכפתור הוסר (למשל Explorer עלה מחדש) - מחפשים מחדש.
                }

                cachedChevron = null;
            }

            try
            {
                AutomationElement? trayElement = AutomationElement.FromHandle(trayWnd);
                if (trayElement is null)
                {
                    return false;
                }

                var condition = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);
                List<AutomationElement> buttons = trayElement.FindAll(TreeScope.Descendants, condition);

                foreach (AutomationElement button in buttons)
                {
                    string name;
                    string automationId;
                    UiaRect bounds;

                    try
                    {
                        name = button.Current.Name ?? string.Empty;
                        automationId = button.Current.AutomationId ?? string.Empty;
                    }
                    catch
                    {
                        continue; // אלמנט שהתפרק/הוסר בדיוק ברגע הבדיקה - מדלגים
                    }

                    if (!LooksLikeChevron(name, automationId))
                    {
                        continue;
                    }

                    try
                    {
                        bounds = button.Current.BoundingRectangle;
                    }
                    catch
                    {
                        continue;
                    }

                    if (bounds.IsEmpty || bounds.Width <= 0 || bounds.Height <= 0)
                    {
                        continue;
                    }

                    cachedChevron = button;
                    rect = ToRect(bounds);
                    return true;
                }

                return true;
            }
            catch
            {
                // UI Automation עלולה להיכשל מכמה סיבות (תזמון, Explorer עסוק או
                // עולה מחדש) - לא קריטי, ננסה שוב בסבב הבא.
                return false;
            }
        }

        /// <summary>
        /// שמות אפשריים לכפתור "הצג סמלים מוסתרים" - אנגלית, עברית (כמה
        /// ניסוחים אפשריים בתרגום), ו-AutomationId ידועים. לא "SystemTrayIcon":
        /// הוא משותף לכל סמלי המגש. בשפה אחרת נצמדים לקצה המגש (TryLocateClock).
        /// </summary>
        private static bool LooksLikeChevron(string name, string automationId) =>
            name.IndexOf("hidden icon", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("מוסתר", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("נסתר", StringComparison.OrdinalIgnoreCase) >= 0 ||
            automationId.IndexOf("Overflow", StringComparison.OrdinalIgnoreCase) >= 0 ||
            automationId.IndexOf("Chevron", StringComparison.OrdinalIgnoreCase) >= 0;

        private static RECT ToRect(UiaRect bounds) => new()
        {
            Left = (int)Math.Round(bounds.Left),
            Top = (int)Math.Round(bounds.Top),
            Right = (int)Math.Round(bounds.Right),
            Bottom = (int)Math.Round(bounds.Bottom),
        };

        private static bool TryLocateChevronViaWin32(out RECT chevronRect)
        {
            chevronRect = default;

            IntPtr trayWnd = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (trayWnd == IntPtr.Zero)
            {
                return false;
            }

            IntPtr notifyWnd = NativeMethods.FindWindowEx(trayWnd, IntPtr.Zero, "TrayNotifyWnd", null);
            if (notifyWnd == IntPtr.Zero)
            {
                return false;
            }

            // כפתור החץ הוא בדרך כלל ה-Button היחיד מתחת ל-TrayNotifyWnd.
            IntPtr chevronWnd = FindDescendantByClassName(notifyWnd, "Button");
            if (chevronWnd == IntPtr.Zero)
            {
                return false;
            }

            return NativeMethods.GetWindowRect(chevronWnd, out chevronRect);
        }

        /// <summary>שתיהן מדווחות 10.0; Windows 11 מתחיל ב-build 22000.</summary>
        public static bool IsWindows11()
        {
            return Environment.OSVersion.Version.Build >= 22000;
        }

        /// <summary>שורת משימות RTL: הוידג'ט נצמד לימין כפתור "^", וב-LTR לשמאלו, כמו סמל מגש.</summary>
        public static bool IsTaskbarRightToLeft()
        {
            IntPtr trayWnd = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (trayWnd == IntPtr.Zero)
            {
                return false;
            }

            int exStyle = NativeMethods.GetWindowLong(trayWnd, NativeMethods.GWL_EXSTYLE);
            return (exStyle & NativeMethods.WS_EX_LAYOUTRTL) != 0;
        }

        /// <summary>
        /// מחפש רקורסיבית (בכל עץ הבנים, לא רק ברמה אחת) חלון-צאצא לפי שם מחלקה מדוייק.
        /// </summary>
        private static IntPtr FindDescendantByClassName(IntPtr root, string targetClassName)
        {
            IntPtr found = IntPtr.Zero;
            var visited = new HashSet<IntPtr>();

            bool Callback(IntPtr hWnd, IntPtr _)
            {
                if (!visited.Add(hWnd))
                {
                    return true; // הגנה מפני לולאה אינסופית תיאורטית
                }

                var sb = new StringBuilder(256);
                if (NativeMethods.GetClassName(hWnd, sb, sb.Capacity) > 0 &&
                    string.Equals(sb.ToString(), targetClassName, StringComparison.Ordinal))
                {
                    found = hWnd;
                    return false; // עצור את החיפוש - מצאנו
                }

                return true; // המשך לחלון הבא
            }

            NativeMethods.EnumChildWindows(root, Callback, IntPtr.Zero);
            return found;
        }

        /// <summary>מלבן שורת המשימות הראשית, בפיקסלים פיזיים.</summary>
        public static bool TryGetTaskbarRect(out RECT taskbarRect)
        {
            taskbarRect = default;

            IntPtr trayWnd = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (trayWnd == IntPtr.Zero)
            {
                return false;
            }

            return NativeMethods.GetWindowRect(trayWnd, out taskbarRect);
        }

        /// <summary>שורת משימות בצד המסך (Windows 10, ומ-26H2 גם Windows 11).</summary>
        public static bool IsTaskbarVertical() =>
            TryGetTaskbarRect(out RECT rect) && rect.Height > rect.Width;

        /// <summary>
        /// מחזיר את יחס ה-DPI (Scale Factor) של המסך שעליו נמצאת שורת המשימות,
        /// כדי להמיר בין פיקסלים פיזיים ל-DIP (בבסיס 96).
        /// </summary>
        public static double GetTaskbarDpiScale()
        {
            IntPtr trayWnd = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (trayWnd == IntPtr.Zero)
            {
                return 1.0;
            }

            uint dpi = NativeMethods.GetDpiForWindow(trayWnd);
            if (dpi == 0)
            {
                return 1.0;
            }

            return dpi / 96.0;
        }

        /// <summary>אזור העבודה של מסך שורת המשימות, כדי שהוידג'ט לא יברח מעבר לקצה.</summary>
        public static bool TryGetTaskbarMonitorWorkArea(out RECT workArea)
        {
            workArea = default;

            IntPtr trayWnd = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (trayWnd == IntPtr.Zero)
            {
                return false;
            }

            IntPtr monitor = NativeMethods.MonitorFromWindow(trayWnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
            if (monitor == IntPtr.Zero)
            {
                return false;
            }

            var info = new MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<MONITORINFO>() };
            if (!NativeMethods.GetMonitorInfo(monitor, ref info))
            {
                return false;
            }

            workArea = info.rcWork;
            return true;
        }

        /// <summary>גבולות המסך המלאים, כולל שורת המשימות, למיקום חופשי בגרירה.</summary>
        public static bool TryGetTaskbarMonitorFullRect(out RECT monitorRect)
        {
            monitorRect = default;

            IntPtr trayWnd = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (trayWnd == IntPtr.Zero)
            {
                return false;
            }

            IntPtr monitor = NativeMethods.MonitorFromWindow(trayWnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
            if (monitor == IntPtr.Zero)
            {
                return false;
            }

            var info = new MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<MONITORINFO>() };
            if (!NativeMethods.GetMonitorInfo(monitor, ref info))
            {
                return false;
            }

            monitorRect = info.rcMonitor;
            return true;
        }
    }
}
