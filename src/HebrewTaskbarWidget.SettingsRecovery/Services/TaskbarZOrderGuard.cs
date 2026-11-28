using System;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using HebrewTaskbarWidget.Interop;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>שומר את הוידג'ט מעל שורת המשימות: בדיקה אחרי אירועי מערכת וכל 100 מ"ש, והעלאה רק כשצריך.
    /// כשהתחל פתוח רק בעלות של שורת המשימות עוזרת (<see cref="AttachToTaskbar"/>).</summary>
    internal sealed class TaskbarZOrderGuard : IDisposable
    {
        private static readonly TimeSpan IdleInterval = TimeSpan.FromMilliseconds(100);
        private static readonly TimeSpan BurstInterval = TimeSpan.FromMilliseconds(16);
        private static readonly TimeSpan BurstDuration = TimeSpan.FromMilliseconds(1500);

        // החלונות שמעל הוידג'ט הם רק חלונות עליונים אחרים - בדרך כלל מעטים.
        private const int MaxWindowsToWalk = 1024;
        private const int MaxRaisesPerSecond = 20;

        private readonly IntPtr _hwnd;
        private readonly DispatcherQueueTimer _timer;

        // שמירת הפניה ל-delegate: אחרת ה-GC עלול לאסוף אותו בזמן שה-Hook עדיין פעיל.
        private readonly NativeMethods.WinEventDelegate _winEventProc;

        private IntPtr _foregroundHook;
        private IntPtr _reorderHook;
        private IntPtr _explorerHook;
        private IntPtr _desktop;
        private IntPtr _originalOwner;
        private bool _originalOwnerSaved;
        private uint _explorerProcessId;
        private DateTime _burstUntilUtc;
        private DateTime _lastLogUtc;
        private DateTime _raiseWindowStartUtc;
        private int _raisesInWindow;
        private bool _paused;
        private bool _disposed;

        public TaskbarZOrderGuard(IntPtr hwnd, DispatcherQueue dispatcherQueue)
        {
            _hwnd = hwnd;
            _winEventProc = OnWinEvent;
            _timer = dispatcherQueue.CreateTimer();
            _timer.Interval = IdleInterval;
            _timer.IsRepeating = true;
            _timer.Tick += (_, _) => OnTimerTick();
        }

        /// <summary>
        /// בזמן שתפריט ההקשר של הוידג'ט פתוח לא מעלים את הוידג'ט - התפריט
        /// עצמו אינו "עליון", והוידג'ט היה מסתיר אותו.
        /// </summary>
        public bool Paused
        {
            get => _paused;
            set
            {
                _paused = value;
                if (!value)
                {
                    EnsureAboveTaskbar();
                }
            }
        }

        public void Start()
        {
            if (_disposed || _foregroundHook != IntPtr.Zero)
            {
                return;
            }

            _desktop = NativeMethods.GetDesktopWindow();
            _foregroundHook = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_FOREGROUND, NativeMethods.EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero, _winEventProc, 0, 0,
                NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS);

            // מכל התהליכים: גם תפריט ההתחל והחיפוש (תהליכים נפרדים) מעלים את שורת המשימות.
            _reorderHook = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_OBJECT_REORDER, NativeMethods.EVENT_OBJECT_REORDER,
                IntPtr.Zero, _winEventProc, 0, 0, NativeMethods.WINEVENT_OUTOFCONTEXT);

            AttachToTaskbar();
            HookExplorer();
            _timer.Start();
            EnsureAboveTaskbar();
        }

        /// <summary>Explorer עלה מחדש (הודעת TaskbarCreated) - שורת משימות חדשה, תהליך חדש.</summary>
        public void OnTaskbarRecreated()
        {
            AttachToTaskbar();
            HookExplorer();
            BeginBurst();
        }

        /// <summary>בעלות של שורת המשימות מעבירה את הוידג'ט איתה לשכבת ה-Shell כשהתחל פתוח, ולכן קבועה.
        /// תורי הקלט של שני התהליכונים מנותקים מיד, כדי שתקיעה של אחד לא תתקע את השני.</summary>
        private void AttachToTaskbar()
        {
            IntPtr tray = NativeMethods.FindWindow("Shell_TrayWnd", null);
            if (tray == IntPtr.Zero)
            {
                return;
            }

            IntPtr owner = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWLP_HWNDPARENT);
            if (!_originalOwnerSaved)
            {
                _originalOwner = owner;
                _originalOwnerSaved = true;
            }

            if (owner != tray)
            {
                NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWLP_HWNDPARENT, tray);
                PositionDiagnosticsLogger.Log("הוידג'ט הוצמד לשורת המשימות (Owner)");
            }

            DetachInputFrom(tray);
        }

        private void DetachInputFrom(IntPtr window)
        {
            uint otherThread = NativeMethods.GetWindowThreadProcessId(window, out _);
            uint ownThread = NativeMethods.GetWindowThreadProcessId(_hwnd, out _);
            if (otherThread != 0 && otherThread != ownThread)
            {
                // מחזיר false אם לא היו מחוברים - אין נזק בקריאה חוזרת.
                NativeMethods.AttachThreadInput(ownThread, otherThread, false);
            }
        }

        /// <summary>שומר את הוידג'ט מעל שורת המשימות, אבל לא מעל חלון במסך מלא שמכסה אותה.
        /// מחזיר true אם הסדר תוקן.</summary>
        public bool EnsureAboveTaskbar()
        {
            if (_disposed || _paused || !NativeMethods.IsWindowVisible(_hwnd))
            {
                return false;
            }

            IntPtr tray = NativeMethods.FindWindow("Shell_TrayWnd", null);
            bool topmost = IsTopmost(_hwnd);
            bool trayTopmost = tray == IntPtr.Zero || IsTopmost(tray);
            (bool aboveTray, bool trayCovered, bool overFullScreen) = ScanAbove(tray);

            // במסך מלא Explorer מוריד את שורת המשימות מ"עליון", אבל הוידג'ט לא תמיד יורד איתה
            bool tooHigh = overFullScreen || (topmost && !trayTopmost);
            bool tooLow = !aboveTray || (!topmost && trayTopmost);
            if (!tooHigh && !tooLow)
            {
                return false;
            }

            // כל העלאה של הוידג'ט היא בעצמה שינוי סדר שמפעיל אירוע. אם תוכנה אחרת
            // מתעקשת להיות מעליו, זה היה הופך ללולאה - אז לכל היותר 20 בשנייה.
            DateTime now = DateTime.UtcNow;
            if (now - _raiseWindowStartUtc > TimeSpan.FromSeconds(1))
            {
                _raiseWindowStartUtc = now;
                _raisesInWindow = 0;
            }

            if (_raisesInWindow >= MaxRaisesPerSecond)
            {
                return false;
            }

            _raisesInWindow++;

            IntPtr insertAfter = trayTopmost && !trayCovered ? NativeMethods.HWND_TOPMOST : DirectlyAbove(tray, trayTopmost);
            NativeMethods.SetWindowPos(
                _hwnd,
                insertAfter,
                0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOOWNERZORDER);

            if (now - _lastLogUtc > TimeSpan.FromSeconds(1))
            {
                _lastLogUtc = now;
                PositionDiagnosticsLogger.Log(tooHigh
                    ? "חלון במסך מלא מכסה את שורת המשימות - הוידג'ט הורד איתה"
                    : "הוידג'ט ירד מתחת לשורת המשימות - הוחזר מעליה");
            }

            return true;
        }

        private static bool IsTopmost(IntPtr hwnd) =>
            (NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE) & NativeMethods.WS_EX_TOPMOST) != 0;

        /// <summary>המקום שמיד מעל שורת המשימות, מתחת לכל מה שמכסה אותה.</summary>
        private IntPtr DirectlyAbove(IntPtr tray, bool trayTopmost)
        {
            IntPtr previous = NativeMethods.GetWindow(tray, NativeMethods.GW_HWNDPREV);
            if (previous == _hwnd)
            {
                previous = NativeMethods.GetWindow(previous, NativeMethods.GW_HWNDPREV);
            }

            if (!trayTopmost && (previous == IntPtr.Zero || IsTopmost(previous)))
            {
                return NativeMethods.HWND_NOTOPMOST;
            }

            return previous == IntPtr.Zero ? NativeMethods.HWND_TOPMOST : previous;
        }

        /// <summary>סורק מלמטה את החלונות שמעל שורת המשימות: האם הוידג'ט ביניהם, האם חלון במסך מלא
        /// מכסה אותה, והאם הוידג'ט מעל החלון הזה.</summary>
        private (bool AboveTray, bool TrayCovered, bool OverFullScreen) ScanAbove(IntPtr tray)
        {
            if (tray == IntPtr.Zero)
            {
                return (true, false, false);
            }

            var monitor = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            NativeMethods.GetMonitorInfo(NativeMethods.MonitorFromWindow(_hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST), ref monitor);

            bool above = false, covered = false, overFullScreen = false;
            IntPtr window = tray;
            for (int i = 0; i < MaxWindowsToWalk; i++)
            {
                window = NativeMethods.GetWindow(window, NativeMethods.GW_HWNDPREV);
                if (window == IntPtr.Zero)
                {
                    break;
                }

                if (window == _hwnd)
                {
                    above = true;
                    overFullScreen = covered;
                }
                else
                {
                    covered = covered || IsFullScreen(window, monitor.rcMonitor);
                }
            }

            return (above, covered, overFullScreen);
        }

        private static bool IsFullScreen(IntPtr window, RECT monitor) =>
            NativeMethods.IsWindowVisible(window)
            && NativeMethods.GetWindowRect(window, out RECT r)
            && r.Left <= monitor.Left && r.Top <= monitor.Top && r.Right >= monitor.Right && r.Bottom >= monitor.Bottom
            && !(NativeMethods.DwmGetWindowAttribute(window, NativeMethods.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0);

        private void OnWinEvent(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint eventThread, uint eventTime)
        {
            bool relevant = eventType switch
            {
                // רק שינוי סדר של החלונות הראשיים (ילדי שולחן העבודה), לא של רכיבים בתוך חלון.
                NativeMethods.EVENT_OBJECT_REORDER => hwnd == _desktop,
                // מ-Explorer מגיעים גם אירועים של רכיבים בתוך חלונות - רק חלונות שלמים.
                NativeMethods.EVENT_OBJECT_SHOW => idObject == NativeMethods.OBJID_WINDOW && idChild == 0,
                _ => true,
            };

            if (!relevant)
            {
                return;
            }

            EnsureAboveTaskbar();
            BeginBurst();
        }

        private void BeginBurst()
        {
            _burstUntilUtc = DateTime.UtcNow + BurstDuration;
            if (_timer.Interval != BurstInterval)
            {
                SetInterval(BurstInterval);
            }
        }

        // שינוי מרווח של DispatcherQueueTimer פעיל נכנס לתוקף רק בהפעלה מחדש
        private void SetInterval(TimeSpan interval)
        {
            bool running = _timer.IsRunning;
            _timer.Stop();
            _timer.Interval = interval;
            if (running)
            {
                _timer.Start();
            }
        }

        private void OnTimerTick()
        {
            // Explorer עלול לעלות מחדש גם בלי שהודעת TaskbarCreated הגיעה אלינו -
            // הבעלות מתאפסת אז, ומחזירים אותה כאן (בדיקה זולה).
            AttachToTaskbar();
            EnsureAboveTaskbar();

            if (_timer.Interval == BurstInterval && DateTime.UtcNow > _burstUntilUtc)
            {
                SetInterval(IdleInterval);
            }

            if (_timer.Interval == IdleInterval)
            {
                HookExplorer();
            }
        }

        /// <summary>
        /// אירועי הצגת חלונות - רק מהתהליך של Explorer (שורת המשימות, תפריטים
        /// ותצוגות מקדימות שלה), כדי לא לקבל אירועים מכל המערכת.
        /// </summary>
        private void HookExplorer()
        {
            IntPtr tray = NativeMethods.FindWindow("Shell_TrayWnd", null);
            uint processId = 0;
            if (tray != IntPtr.Zero)
            {
                NativeMethods.GetWindowThreadProcessId(tray, out processId);
            }

            if (processId == _explorerProcessId && (_explorerHook != IntPtr.Zero || processId == 0))
            {
                return;
            }

            if (_explorerHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(_explorerHook);
                _explorerHook = IntPtr.Zero;
            }

            _explorerProcessId = processId;
            if (processId != 0)
            {
                _explorerHook = NativeMethods.SetWinEventHook(
                    NativeMethods.EVENT_OBJECT_SHOW, NativeMethods.EVENT_OBJECT_SHOW,
                    IntPtr.Zero, _winEventProc, processId, 0, NativeMethods.WINEVENT_OUTOFCONTEXT);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _timer.Stop();

            if (_originalOwnerSaved)
            {
                IntPtr tray = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWLP_HWNDPARENT);
                NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWLP_HWNDPARENT, _originalOwner);
                if (tray != IntPtr.Zero && tray != _originalOwner)
                {
                    DetachInputFrom(tray);
                }
            }

            if (_foregroundHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(_foregroundHook);
                _foregroundHook = IntPtr.Zero;
            }

            if (_reorderHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(_reorderHook);
                _reorderHook = IntPtr.Zero;
            }

            if (_explorerHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(_explorerHook);
                _explorerHook = IntPtr.Zero;
            }
        }
    }
}
