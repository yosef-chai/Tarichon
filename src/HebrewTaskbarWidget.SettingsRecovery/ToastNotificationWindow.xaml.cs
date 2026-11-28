using System.Runtime.InteropServices;
using HebrewTaskbarWidget.Interop;
using HebrewTaskbarWidget.Models;
using HebrewTaskbarWidget.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.Graphics;

namespace HebrewTaskbarWidget
{
    /// <summary>
    /// התראה צפה על זמן קרוב (או "נסוי" מההגדרות), בסגנון התראה של Windows 11. נעלמת לבד אחרי כמה שניות.
    /// </summary>
    public partial class ToastNotificationWindow : Window
    {
        // אם ההגדרה חסרה או לא תקינה
        private const double DefaultVisibleDurationSeconds = 15.0;

        // מספרים בלשון נקבה ("שעות"), מ-3 ומעלה; לשעה ולשעתיים יש מילים משלהן
        private static readonly string[] FeminineHourWords =
        {
            "שלוש", "ארבע", "חמש", "שש", "שבע", "שמונה", "תשע", "עשר",
            "אחת עשרה", "שתים עשרה", "שלוש עשרה", "ארבע עשרה", "חמש עשרה",
            "שש עשרה", "שבע עשרה", "שמונה עשרה", "תשע עשרה",
        };

        // טיימרי נודניק פעילים: מוחזקים כאן כדי שימשיכו לרוץ גם אחרי שהחלונית נסגרה
        private static readonly HashSet<DispatcherQueueTimer> PendingSnoozes = new();

        private readonly DispatcherTimer _autoCloseTimer;

        // נשמרים כדי שהנודניק יציג התראה מעודכנת גם אחרי שהחלונית נסגרה
        private readonly string _zmanName;
        private readonly bool _isTest;
        private readonly double? _durationSecondsOverride;
        private readonly DateTime? _zmanTime;
        private readonly Action? _onSnoozeReplaySound;

        private double _lastScale;
        private bool _fadingOut;
        private bool _closed;

        public ToastNotificationWindow(string zmanName, double minutesBefore, string timeText, bool isTest, double? durationSecondsOverride = null, DateTime? zmanTime = null, Action? onSnoozeReplaySound = null)
        {
            InitializeComponent();

            WindowHelper.ConfigureFloating(this, transparent: true, topmost: true, noActivate: true);
            WindowHelper.SetAppIcon(this);
            AppMessageBoxWindow.AttachShadow(ShadowHost, ToastBorder, blurRadius: 12, offsetY: 2);

            string icon = Path.Combine(AppContext.BaseDirectory, "Assets", "app_128.png");
            if (File.Exists(icon))
            {
                AppIcon.Source = new BitmapImage(new Uri(icon));
            }

            // בלי הסיומת הטכנית ("(16.1°)"), כמו בלוח הזמנים; בטוח גם לשם שכבר בלעדיה
            zmanName = ZmanimCalendar.GetPopupDisplayName(zmanName);

            _zmanName = zmanName;
            _isTest = isTest;
            _durationSecondsOverride = durationSecondsOverride;
            _zmanTime = zmanTime;
            _onSnoozeReplaySound = onSnoozeReplaySound;

            ToolTipService.SetToolTip(SnoozeButton, $"נודניק - הזכר שוב בעוד {Math.Max(1, SettingsService.Current.SnoozeDurationMinutes)} דקות");

            AppTheme.Attach(this);

            if (isTest)
            {
                TitleText.Text = "(נסוי)";
                TitleText.Visibility = Visibility.Visible;
            }

            ZmanNameRun.Text = zmanName;
            DurationRun.Text = $" {BuildDurationPhrase(minutesBefore)}";
            TimeRun.Text = $"בשעה {timeText}";

            Root.Loaded += Root_Loaded;
            Closed += (_, _) =>
            {
                _closed = true;
                _autoCloseTimer?.Stop();
                if (Root.XamlRoot is { } xamlRoot)
                {
                    xamlRoot.Changed -= XamlRoot_Changed;
                }
            };

            double durationSeconds = durationSecondsOverride ?? SettingsService.Current.NotificationToastDurationSeconds;
            if (durationSeconds <= 0)
            {
                durationSeconds = DefaultVisibleDurationSeconds;
            }

            _autoCloseTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(durationSeconds) };
            _autoCloseTimer.Tick += (_, _) =>
            {
                _autoCloseTimer.Stop();
                BeginFadeOut();
            };
            _autoCloseTimer.Start();
        }

        /// <summary>"בעוד N דקות", ומעל שעה "בעוד שעתיים ו N דקות" וכו' (בלי דקות כשהשעה עגולה).</summary>
        private static string BuildDurationPhrase(double minutesBeforeRaw)
        {
            int totalMinutes = (int)Math.Round(minutesBeforeRaw);
            if (totalMinutes <= 0)
            {
                return "עכשיו";
            }

            int hours = totalMinutes / 60;
            int minutes = totalMinutes % 60;

            if (hours <= 0)
            {
                return $"בעוד {minutes} דקות";
            }

            string hourPhrase = hours switch
            {
                1 => "שעה",
                2 => "שעתיים",
                _ when hours - 3 < FeminineHourWords.Length => $"{FeminineHourWords[hours - 3]} שעות",
                _ => $"{hours} שעות",
            };

            return minutes > 0 ? $"בעוד {hourPhrase} ו {minutes} דקות" : $"בעוד {hourPhrase}";
        }

        /// <summary>יוצר ומציג התראה חדשה (משירות ההתראות ומבדיקות "נסוי" בהגדרות).</summary>
        public static void Show(string zmanName, double minutesBefore, string timeText, bool isTest = false, double? durationSecondsOverride = null, DateTime? zmanTime = null, Action? onSnoozeReplaySound = null)
        {
            var toast = new ToastNotificationWindow(zmanName, minutesBefore, timeText, isTest, durationSecondsOverride, zmanTime, onSnoozeReplaySound);

            // ממקמים לפני ההצגה, ושוב ב-Loaded כשהתוכן נטען במלואו
            toast.PositionToast();
            WindowHelper.ShowWithoutActivating(toast);
        }

        private void Root_Loaded(object sender, RoutedEventArgs e)
        {
            if (Root.XamlRoot is { } xamlRoot)
            {
                _lastScale = xamlRoot.RasterizationScale;
                xamlRoot.Changed -= XamlRoot_Changed;
                xamlRoot.Changed += XamlRoot_Changed;
            }

            PositionToast();
            if (!_fadingOut)
            {
                Fade(to: 1, seconds: 0.25);
            }
        }

        /// <summary>החלון עבר למסך עם קנה מידה אחר: מודדים וממקמים מחדש.</summary>
        private void XamlRoot_Changed(XamlRoot sender, XamlRootChangedEventArgs args)
        {
            if (_closed || sender.RasterizationScale == _lastScale)
            {
                return;
            }

            _lastScale = sender.RasterizationScale;
            PositionToast();
        }

        /// <summary>
        /// ממקמת לפי ההגדרה (מעל הוידג'ט, פינה, מרכז או מותאם) ומהדקת לגבולות המסך, בפיקסלים לפי קנה המידה של מסך היעד.
        /// </summary>
        private void PositionToast()
        {
            if (_closed)
            {
                return;
            }

            Size content = WindowHelper.MeasureContent(this);
            if (content.Width <= 0 || content.Height <= 0)
            {
                return;
            }

            AppSettings settings = SettingsService.Current;

            Placement placement = settings.NotificationToastPositionMode == ToastPositionMode.AboveWidget
                ? ComputeAboveWidgetPosition(content)
                : ComputeFixedScreenPosition(settings.NotificationToastPositionMode, settings, content);

            placement = ClampToMonitorBounds(placement);
            WindowHelper.MoveAndResizeClient(this, new RectInt32(placement.X, placement.Y, placement.Width, placement.Height));
        }

        /// <summary>מיקום וגודל בפיקסלים פיזיים, וקנה המידה שלפיו חושבו.</summary>
        private readonly record struct Placement(int X, int Y, int Width, int Height, double Scale);

        private static Placement Sized(Size content, double scale, double x, double y) =>
            new((int)Math.Round(x), (int)Math.Round(y), (int)Math.Ceiling(content.Width * scale), (int)Math.Ceiling(content.Height * scale), scale);

        /// <summary>מיקום קבוע במסך הראשי (מרכז, פינות או מותאם), כמו בתצוגת שולחן העבודה.</summary>
        private static Placement ComputeFixedScreenPosition(ToastPositionMode mode, AppSettings settings, Size content)
        {
            RectInt32 workArea = DisplayArea.Primary.WorkArea;
            double scale = GetScaleAt(new PointInt32(workArea.X + workArea.Width / 2, workArea.Y + workArea.Height / 2));
            Placement size = Sized(content, scale, 0, 0);
            double margin = 16.0 * scale;
            double right = workArea.X + workArea.Width;
            double bottom = workArea.Y + workArea.Height;

            (double left, double top) = mode switch
            {
                ToastPositionMode.TopLeft => (workArea.X + margin, workArea.Y + margin),
                ToastPositionMode.TopRight => (right - size.Width - margin, workArea.Y + margin),
                ToastPositionMode.BottomLeft => (workArea.X + margin, bottom - size.Height - margin),
                ToastPositionMode.BottomRight => (right - size.Width - margin, bottom - size.Height - margin),
                // נשמרו ביחידות לוגיות, ביחס לקנה המידה של המסך הראשי
                ToastPositionMode.Custom => (settings.NotificationToastCustomX * scale, settings.NotificationToastCustomY * scale),
                _ => (workArea.X + (workArea.Width - size.Width) / 2.0, workArea.Y + (workArea.Height - size.Height) / 2.0),
            };

            return size with { X = (int)Math.Round(left), Y = (int)Math.Round(top) };
        }

        /// <summary>
        /// מעל הוידג'ט (נמצא לפי כותרת ב-Win32, כי ייתכן שהוא בתהליך אחר); אם הוא כבוי - מעל כפתור "^".
        /// </summary>
        private static Placement ComputeAboveWidgetPosition(Size content)
        {
            const double gap = 6.0;

            if (SettingsService.Current.ShowWidget && TryFindLiveWidgetRect(out RECT widgetRect, out double widgetScale))
            {
                Placement size = Sized(content, widgetScale, 0, 0);
                return size with
                {
                    X = (int)Math.Round(widgetRect.Left + widgetRect.Width / 2.0 - size.Width / 2.0),
                    Y = (int)Math.Round(widgetRect.Top - size.Height - gap * widgetScale),
                };
            }

            if (TaskbarClockLocator.TryLocateChevronButton(out RECT chevronRect))
            {
                // הוידג'ט לא מוצג: מיקום ברירת המחדל שלו, צמוד לכפתור "^"
                double scale = TaskbarScale();
                Placement size = Sized(content, scale, 0, 0);
                return size with
                {
                    X = (int)Math.Round((chevronRect.Left + chevronRect.Right) / 2.0 - size.Width / 2.0),
                    Y = (int)Math.Round(chevronRect.Top - size.Height - gap * scale),
                };
            }

            // גיבוי: שורת המשימות לא נגישה - פינת המסך הראשי
            RectInt32 workArea = DisplayArea.Primary.WorkArea;
            double primaryScale = GetScaleAt(new PointInt32(workArea.X + workArea.Width / 2, workArea.Y + workArea.Height / 2));
            Placement fallback = Sized(content, primaryScale, 0, 0);
            return fallback with
            {
                X = (int)Math.Round(workArea.X + workArea.Width - fallback.Width - 16.0 * primaryScale),
                Y = (int)Math.Round(workArea.Y + workArea.Height - fallback.Height - 16.0 * primaryScale),
            };
        }

        /// <summary>חלון הוידג'ט החי (לפי הכותרת הקבועה "תאריכון") וקנה המידה של המסך שלו.</summary>
        private static bool TryFindLiveWidgetRect(out RECT widgetRect, out double dpiScale)
        {
            IntPtr widgetHwnd = NativeMethods.FindWindow(null, "תאריכון");

            if (widgetHwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(widgetHwnd, out widgetRect))
            {
                widgetRect = default;
                dpiScale = 1.0;
                return false;
            }

            uint dpi = NativeMethods.GetDpiForWindow(widgetHwnd);
            dpiScale = dpi > 0 ? dpi / 96.0 : 1.0;
            return true;
        }

        /// <summary>מהדקת לגבולות המסך של שורת המשימות (או לאזור העבודה הראשי), כדי שההתראה לא תיחתך.</summary>
        private static Placement ClampToMonitorBounds(Placement p)
        {
            int left, top, right, bottom;
            if (TaskbarClockLocator.TryGetTaskbarMonitorFullRect(out RECT monitorRect))
            {
                (left, top, right, bottom) = (monitorRect.Left, monitorRect.Top, monitorRect.Right, monitorRect.Bottom);
            }
            else
            {
                RectInt32 workArea = DisplayArea.Primary.WorkArea;
                (left, top, right, bottom) = (workArea.X, workArea.Y, workArea.X + workArea.Width, workArea.Y + workArea.Height);
            }

            int edgeMargin = (int)Math.Round(8.0 * p.Scale);
            int x = p.X;
            int y = p.Y;

            if (x + p.Width > right - edgeMargin)
            {
                x = right - p.Width - edgeMargin;
            }

            if (x < left + edgeMargin)
            {
                x = left + edgeMargin;
            }

            if (y < top + edgeMargin)
            {
                y = top + edgeMargin;
            }

            if (y + p.Height > bottom - edgeMargin)
            {
                y = bottom - p.Height - edgeMargin;
            }

            return p with { X = x, Y = y };
        }

        private static double TaskbarScale()
        {
            double scale = TaskbarClockLocator.GetTaskbarDpiScale();
            return scale > 0 ? scale : 1.0;
        }

        /// <summary>קנה המידה (פיקסלים ליחידת XAML) של המסך שמכיל את הנקודה.</summary>
        private static double GetScaleAt(PointInt32 point)
        {
            const uint MonitorDefaultToNearest = 2;
            const int MdtEffectiveDpi = 0;
            IntPtr monitor = MonitorFromPoint(point, MonitorDefaultToNearest);
            if (monitor != IntPtr.Zero && GetDpiForMonitor(monitor, MdtEffectiveDpi, out uint dpiX, out _) == 0 && dpiX > 0)
            {
                return dpiX / 96.0;
            }

            return 1.0;
        }

        private void Fade(double to, double seconds, Action? completed = null)
        {
            var animation = new DoubleAnimation { To = to, Duration = new Duration(TimeSpan.FromSeconds(seconds)) };
            Storyboard.SetTarget(animation, Root);
            Storyboard.SetTargetProperty(animation, "Opacity");

            var storyboard = new Storyboard();
            storyboard.Children.Add(animation);
            if (completed is not null)
            {
                storyboard.Completed += (_, _) => completed();
            }

            storyboard.Begin();
        }

        private void BeginFadeOut()
        {
            if (_fadingOut || _closed)
            {
                return;
            }

            _fadingOut = true;
            _autoCloseTimer.Stop();
            Fade(to: 0, seconds: 0.4, completed: () =>
            {
                if (!_closed)
                {
                    Close();
                }
            });
        }

        private void Border_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (e.GetCurrentPoint(ToastBorder).Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonReleased)
            {
                BeginFadeOut();
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            NotificationSoundService.StopAllPlayback();
            BeginFadeOut();
        }

        /// <summary>
        /// סוגר ומציג שוב בעוד N דקות עם זמן מעודכן. הטיימר לא תלוי בחלונית, ולכן ממשיך גם אחרי שנסגרה.
        /// </summary>
        private void SnoozeButton_Click(object sender, RoutedEventArgs e)
        {
            NotificationSoundService.StopAllPlayback();

            string zmanName = _zmanName;
            bool isTest = _isTest;
            double? durationOverride = _durationSecondsOverride;
            DateTime? targetTime = _zmanTime;
            Action? replaySound = _onSnoozeReplaySound;

            int snoozeMinutes = Math.Max(1, SettingsService.Current.SnoozeDurationMinutes);

            DispatcherQueueTimer snoozeTimer = DispatcherQueue.CreateTimer();
            snoozeTimer.Interval = TimeSpan.FromMinutes(snoozeMinutes);
            snoozeTimer.IsRepeating = false;
            snoozeTimer.Tick += (_, _) =>
            {
                snoozeTimer.Stop();
                PendingSnoozes.Remove(snoozeTimer);

                double updatedMinutesBefore;
                string updatedTimeText;

                if (targetTime is DateTime actualTime)
                {
                    updatedMinutesBefore = Math.Max(0, (actualTime - DateTime.Now).TotalMinutes);
                    updatedTimeText = AppTimeService.FormatZmanTime(actualTime);
                }
                else
                {
                    // אין זמן ידוע (למשל "נסוי"): אותה הודעה שוב
                    updatedMinutesBefore = snoozeMinutes;
                    updatedTimeText = AppTimeService.FormatZmanTime(DateTime.Now.AddMinutes(snoozeMinutes));
                }

                try
                {
                    Show(zmanName, updatedMinutesBefore, updatedTimeText, isTest, durationOverride, targetTime, replaySound);

                    // נודניק חוזר גם על הצליל או ההקראה המקוריים
                    replaySound?.Invoke();
                }
                catch (Exception ex)
                {
                    ErrorLog.Write("Snooze", ex);
                }
            };
            PendingSnoozes.Add(snoozeTimer);
            snoozeTimer.Start();

            BeginFadeOut();
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(PointInt32 point, uint flags);

        [LibraryImport("shcore.dll")]
        private static partial int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);
    }
}
