using HebrewTaskbarWidget.Interop;
using HebrewTaskbarWidget.Models;
using HebrewTaskbarWidget.Services;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Graphics;
using Color = Windows.UI.Color;

namespace HebrewTaskbarWidget
{
    /// <summary>
    /// הוידג'ט בשורת המשימות: חלון שקוף, בלי מסגרת, תמיד עליון ולא בשורת המשימות, בגודל התוכן,
    /// ליד השעון. כל המיקומים כאן בפיקסלים פיזיים (מסך Win32); גדלי XAML ביחידות לוגיות (DIP).
    /// </summary>
    public sealed partial class MainWindow : Window
    {
        // תדירות בדיקת מיקום השעון מחדש (שורת המשימות עשויה לזוז/להשתנות בגודלה)
        private static readonly TimeSpan PositionPollInterval = TimeSpan.FromMilliseconds(500);

        // תדירות בדיקת שינוי בתוכן (יום/תאריך/פרשה/שעה לועזית) - פעם בשנייה
        private static readonly TimeSpan ContentPollInterval = TimeSpan.FromSeconds(1);

        // תנועה קטנה מזה בין לחיצה לשחרור נחשבת קליק ולא גרירה.
        private const int DragThresholdPhysicalPixels = 4;

        // מצב השעון של Windows עלול להשתנות מבחוץ (Explorer, הגדרות Windows), ולכן נבדק שוב מדי פעם.
        private static readonly TimeSpan ClockVisibilityReassertInterval = TimeSpan.FromSeconds(1.5);

        private readonly DispatcherTimer _positionTimer;
        private readonly DispatcherTimer _contentTimer;
        private readonly DispatcherTimer _clockVisibilityTimer;
        private readonly DispatcherTimer _updatePromptTimer;

        // שומר שהוידג'ט יישאר מעל שורת המשימות - ראו TaskbarZOrderGuard.
        private TaskbarZOrderGuard? _zOrderGuard;

        private readonly IntPtr _hwnd;

        // Subclass לחלון, בשביל הודעת TaskbarCreated. שמירת הפניה ל-delegate: אחרת ה-GC יאסוף אותו.
        private readonly NativeMethods.SubclassProc _subclassProc;
        private readonly uint _taskbarCreatedMessage;

        private bool _loaded;
        private bool _closed;
        private bool _shutdownStarted;
        private double _lastRasterizationScale;

        private string _lastTopLine = string.Empty;
        private string _lastBottomLine = string.Empty;
        private string _lastGregorianTime = string.Empty;
        private string _lastGregorianDate = string.Empty;
        private bool? _lastIsLightTheme;
        private string? _lastCustomColorHex;
        private bool? _lastUseCustomBackground;
        private string? _lastBackgroundColorHex;
        private double? _lastBackgroundOpacity;
        private bool? _lastUseWidgetBorder;
        private string? _lastWidgetBorderColorHex;
        private double? _lastWidgetBorderThickness;
        private Color? _taskbarColor;

        // צבע שורת המשימות נדגם בעלייה, ושוב רק כש-Windows מדווח על שינוי מראה. null = אין צורך לדגום
        private DateTime? _sampleColorAfterUtc = DateTime.MinValue;
        private bool? _lastShowGregorianClock;
        private WidgetAttachSide? _lastGregorianClockSide;
        private bool? _lastShowHolidayPanel;
        private HolidayPanelPosition? _lastHolidayPanelSide;
        private string? _lastHolidayName;

        // כשתפריט ההתחל/חיפוש/Widgets פתוח, מדידות שורת המשימות קופצות ונשארות שגויות עד שנסגר.
        // לכן בזמן הזה לא מעדכנים מיקום בכלל (ראו IsShellOverlayLikelyOpen).
        private static readonly HashSet<string> ShellOverlayProcessNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "StartMenuExperienceHost", // תפריט ההתחל (Windows 10 1809+ ו-Windows 11)
            "SearchHost",              // תיבת/חלונית החיפוש
            "ShellExperienceHost",     // כמה ממסכי-העל הישנים יותר של ה-Shell
            "Widgets",                 // לוח ה-Widgets (Windows 11)
        };

        /// <summary>
        /// true אם החלון הקדמי שייך לאחד מתהליכי מסך-העל של ה-Shell (התחל, חיפוש, Widgets).
        /// </summary>
        private static bool IsShellOverlayLikelyOpen()
        {
            IntPtr foreground = NativeMethods.GetForegroundWindow();
            if (foreground == IntPtr.Zero)
            {
                return false;
            }

            NativeMethods.GetWindowThreadProcessId(foreground, out uint processId);
            if (processId == 0)
            {
                return false;
            }

            string? processName = GetProcessName(processId);
            return processName is not null && ShellOverlayProcessNames.Contains(processName);
        }

        /// <summary>
        /// שם התהליך (בלי ".exe"), או null. בלי Process.GetProcessById, שסורק את
        /// כל התהליכים במערכת בכל קריאה - וזה רץ כל חצי שנייה על תהליכון הממשק.
        /// </summary>
        private static string? GetProcessName(uint processId)
        {
            IntPtr process = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
            if (process == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                var path = new System.Text.StringBuilder(1024);
                uint size = (uint)path.Capacity;
                return NativeMethods.QueryFullProcessImageName(process, 0, path, ref size)
                    ? Path.GetFileNameWithoutExtension(path.ToString())
                    : null;
            }
            finally
            {
                NativeMethods.CloseHandle(process);
            }
        }

        // רשת ביטחון נוספת: קפיצה גדולה ופתאומית מוחלת רק אם חזרה זהה בבדיקה הבאה (מסנן פריימים חולפים).
        // הערכים בפיקסלים פיזיים; הספים ב-DIP ומוכפלים בקנה המידה.
        private int? _lastStableLeft;
        private int? _lastStableTop;
        private int? _pendingSuspiciousLeft;
        private int? _pendingSuspiciousTop;
        private const double SuspiciousPositionJumpThresholdDip = 80.0;
        private const double SuspiciousPositionMatchToleranceDip = 2.0;

        // --- מצב הגרירה החופשית (Ctrl + גרירת עכבר) ---
        // נמדד במיקום הסמן על המסך (GetCursorPos, פיקסלים פיזיים), לא ביחס לחלון שזז תוך כדי.
        private bool _isCtrlDragging;
        private bool _dragMoved;
        private bool _leftButtonDownPending;
        private bool _popupOpenAtPress;
        private NativeMethods.POINT _dragStartScreenPhysical;
        private PointInt32 _dragStartWindowPhysical;

        // חלונית זמני היום (חלק 2) - נוצרת לפי דרישה בלחיצה, ומתבטלת כשנסגרת
        private ZmanimPopup? _zmanimPopup;

        /// <summary>
        /// האם לוח זמנים ממורכז מעל הוידג'ט היה נחתך בקצה המסך (null = לא). מחושב מראש ב-UpdatePosition,
        /// כדי שהלוח לא ייפתח ממורכז ואז יקפוץ. נצרך רק ב-ZmanimPopupAlignment.Auto.
        /// </summary>
        private WidgetAttachSide? _cachedEdgeSnapAlignment;
        private SettingsWindow? _settingsWindow;
        private GlobalClickWatcher? _widgetMenuClickWatcher;

        public MainWindow()
        {
            InitializeComponent();

            _hwnd = WindowHelper.GetHwnd(this);
            WindowHelper.ConfigureFloating(this, transparent: true, topmost: true, noActivate: true);
            WindowHelper.SetAppIcon(this);

            ApplyPlatformAppropriateFont();

            _positionTimer = new DispatcherTimer { Interval = PositionPollInterval };
            _positionTimer.Tick += (_, _) => UpdatePosition();

            // 5 דקות אחרי העלייה בודקים בשקט אם יש עדכון, ואם כן שואלים את המשתמש. פעם אחת בלבד.
            _updatePromptTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };
            _updatePromptTimer.Tick += async (_, _) =>
            {
                _updatePromptTimer.Stop();
                try
                {
                    await PromptForUpdateIfAvailableAsync();
                }
                catch (Exception ex)
                {
                    ErrorLog.Write("UpdatePrompt", ex);
                }
            };
            _updatePromptTimer.Start();

            _contentTimer = new DispatcherTimer { Interval = ContentPollInterval };
            _contentTimer.Tick += (_, _) =>
            {
                UpdateContent();
                ResizeToContent();

                // עם שניות הטיק מיושר לתחילת השנייה, כדי שהתצוגה לא תדלג
                _contentTimer.Interval = SettingsService.Current.ShowSecondsInTime
                    ? TimeSpan.FromMilliseconds(1000 - AppTimeService.Now().Millisecond + 15)
                    : ContentPollInterval;
            };

            _clockVisibilityTimer = new DispatcherTimer { Interval = ClockVisibilityReassertInterval };
            _clockVisibilityTimer.Tick += (_, _) => ReassertClockVisibility();

            // נרשמים להודעת המערכת שנשלחת מחדש בכל פעם ש-explorer.exe מתאתחל
            // (קריסה/הפעלה מחדש), כדי למקם את הוידג'ט מחדש כשזה קורה.
            _taskbarCreatedMessage = NativeMethods.RegisterWindowMessage("TaskbarCreated");
            _subclassProc = WndProc;
            NativeMethods.SetWindowSubclass(_hwnd, _subclassProc, UIntPtr.Zero, UIntPtr.Zero);

            // לחיצות וגרירה: אירועי מצביע של XAML על הרקע שממלא את כל החלון. ב-WinUI הודעות
            // העכבר מגיעות לחלון-בן פנימי של XAML ולא לחלון הראשי, כך ש-WndProc לא רואה אותן.
            WidgetBackground.PointerPressed += WidgetBackground_PointerPressed;
            WidgetBackground.PointerMoved += WidgetBackground_PointerMoved;
            WidgetBackground.PointerReleased += WidgetBackground_PointerReleased;
            WidgetBackground.PointerCaptureLost += (_, _) => EndCtrlDrag();
            WidgetBackground.RightTapped += WidgetBackground_RightTapped;
            WidgetBackground.Holding += (_, _) => _leftButtonDownPending = false;
            WidgetBackground.Loaded += WidgetBackground_Loaded;

            // כשההגדרות משתנות (למשל בפאנל ההגדרות) - נעדכן מיד גופן, צבע,
            // שורות מוצגות, שעון לועזי ומיקום, בלי צורך בהפעלה מחדש.
            SettingsService.SettingsChanged += SettingsService_SettingsChanged;

            // איתותים מתהליך ההגדרות הנפרד (שמירה, יציאה). ה-callbacks רצים ברקע, ולכן עוברים לתהליכון הממשק.
            CrossProcessSignal.StartListening(
                onSettingsChanged: () => RunOnUi(SettingsService.ReloadFromDisk),
                onExitRequested: () => RunOnUi(ShutDownCompletely));

            // הטקסט של הוידג'ט צבוע במפורש לפי שורת המשימות, כך שהערכה משפיעה רק על התפריט
            AppTheme.Attach(this);
            AppTheme.Changed += ApplyContextMenuTheme;
            Closed += MainWindow_Closed;
        }

        /// <summary>מציג את הוידג'ט בלי להפעיל אותו. הגודל והמיקום נקבעים מיד כשהתוכן נטען.</summary>
        public void Show()
        {
            // גודל זעיר עד המדידה הראשונה, כדי שלא יופיע לרגע חלון ריק בגודל ברירת המחדל
            AppWindow.ResizeClient(new SizeInt32(1, 1));
            WindowHelper.ShowWithoutActivating(this);
        }

        /// <summary>מריץ על תהליכון הממשק: מיד אם כבר עליו, אחרת בתור. אחרי סגירת החלון לא מריץ.</summary>
        private void RunOnUi(DispatcherQueueHandler action)
        {
            if (_closed)
            {
                return;
            }

            if (DispatcherQueue.HasThreadAccess)
            {
                action();
                return;
            }

            // false = התור כבר נסגר (התוכנה בדרך החוצה), ואין מה לעדכן
            _ = DispatcherQueue.TryEnqueue(() =>
            {
                if (!_closed)
                {
                    action();
                }
            });
        }

        private void SettingsService_SettingsChanged(object? sender, EventArgs e) => RunOnUi(() =>
        {
            ApplyPlatformAppropriateFont();
            ApplyLineVisibilityAndOrder();
            _lastIsLightTheme = null;
            _lastUseCustomBackground = null;
            _lastShowGregorianClock = null;
            _lastShowHolidayPanel = null;
            UpdateContent();
            ApplyBackground();
            ResizeToContent();
            UpdatePosition();
            ApplyClockVisibility();
        });

        /// <summary>השעון של Windows מוסתר רק כשהוידג'ט באמת מחליף אותו. בשורת משימות אנכית הוידג'ט לא מתאים.</summary>
        private void ApplyClockVisibility()
        {
            // אין שורת משימות (Explorer עולה מחדש): הטיימר ינסה שוב
            if (_closed || _shutdownStarted || !_loaded || !TaskbarClockLocator.TryGetTaskbarRect(out _))
            {
                return;
            }

            AppSettings settings = SettingsService.Current;
            bool replace = settings.HideWindowsClock && settings.ShowWidget &&
                _lastStableLeft.HasValue && !TaskbarClockLocator.IsTaskbarVertical();
            AlignGregorianClock(replace);

            if (WindowsClockVisibilityService.GetMode() != WindowsClockMode.Native)
            {
                WindowsClockVisibilityService.Apply(replace);
                return;
            }

            // Windows 11: השעון נשאר (מורחב) והוידג'ט מוצג מעליו
            WindowsClockVisibilityService.Apply(false);
            if (replace)
            {
                double scale = GetTaskbarDpiScale();
                double clockWidth = TaskbarClockLocator.TryLocateClockButton(out RECT clock) ? clock.Width / scale : 0;
                ClockSpaceReserver.Reserve(AppWindow.Size.Width / scale, clockWidth);
                UpdatePosition();
            }
            else
            {
                ClockSpaceReserver.Restore();
            }

            ApplyBackground();
        }

        /// <summary>
        /// כשמחליפים את השעון, השעה והתאריך מיושרים לקצה המסך כמו בשעון של Windows:
        /// לשמאל כששורת המשימות מימין לשמאל, ולימין אחרת.
        /// </summary>
        private void AlignGregorianClock(bool replace)
        {
            HorizontalAlignment alignment = HorizontalAlignment.Center;
            if (replace && TaskbarClockLocator.TryGetTaskbarRect(out RECT taskbar))
            {
                bool onScreenLeft = AppWindow.Position.X + (AppWindow.Size.Width / 2) < taskbar.Left + (taskbar.Width / 2);

                // הפריסה מימין לשמאל: Right הוא צד שמאל של המסך
                alignment = onScreenLeft ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            }

            GregorianTimeText.HorizontalAlignment = alignment;
            GregorianDateText.HorizontalAlignment = alignment;
        }

        /// <summary>מי שהדליק את השעון בהגדרות Windows רוצה אותו: ההחלפה נכבית במקום להסתיר שוב.</summary>
        private void ReassertClockVisibility()
        {
            AppSettings settings = SettingsService.Current;
            if (!_closed && !_shutdownStarted && settings.HideWindowsClock && WindowsClockVisibilityService.IsReenabledExternally())
            {
                settings.HideWindowsClock = false;
                SettingsService.Save(settings);
                return;
            }

            ApplyClockVisibility();
        }

        /// <summary>
        /// פעם אחת, 5 דקות אחרי העלייה: אם יש גרסה חדשה שואלים אם לעדכן, ואם כן מורידים ומתקינים
        /// בדיוק כמו כפתור "עדכן" בהגדרות (בלי פס התקדמות).
        /// </summary>
        internal async Task PromptForUpdateIfAvailableAsync()
        {
            if (!SettingsService.Current.CheckForUpdates)
            {
                return;
            }

            UpdateInfo? info = await UpdateService.CheckForUpdateAsync();
            if (info is null || _closed)
            {
                return;
            }

            // "מה חדש" מציג את פרטי הגרסה וחוזר לאותה שאלה, כדי שאפשר יהיה לעדכן גם אחרי הקריאה.
            MessageBoxResult result;
            while (true)
            {
                result = await AppMessageBoxWindow.ShowAsync(
                    $"נמצאה גרסה חדשה של תאריכון: {info.Version}. האם לעדכן עכשיו?",
                    "עדכון תוכנה זמין",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information,
                    this,
                    extraButtonText: "מה חדש");

                if (result != MessageBoxResult.Cancel || _closed)
                {
                    break;
                }

                await AboutDialogHelper.ShowWhatsNewAsync(this);
            }

            if (result != MessageBoxResult.Yes || _closed)
            {
                return;
            }

            string? downloadedPath = await UpdateService.DownloadUpdateAsync(info.DownloadUrl, new Progress<double>(), CancellationToken.None);
            if (downloadedPath is not null)
            {
                UpdateService.ApplyUpdateAndRestart(downloadedPath);
            }
        }

        /// <summary>ערכת נושא, צבע מבטא, שקיפות או טפט.</summary>
        private static bool ChangesTaskbarColor(uint msg, IntPtr wParam, IntPtr lParam)
        {
            const uint WmSettingChange = 0x001A;
            const uint WmDwmColorizationColorChanged = 0x0320;
            const int SpiSetDeskWallpaper = 0x0014;

            return msg == WmDwmColorizationColorChanged
                || (msg == WmSettingChange
                    && (wParam == SpiSetDeskWallpaper
                        || System.Runtime.InteropServices.Marshal.PtrToStringUni(lParam) == "ImmersiveColorSet"));
        }

        // שורת המשימות נצבעת מחדש באנימציה, ולכן ממתינים מעט לפני הדגימה
        private void ScheduleColorSample() => _sampleColorAfterUtc = DateTime.UtcNow.AddSeconds(2);

        private IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam, UIntPtr id, UIntPtr refData)
        {
            if (_taskbarCreatedMessage != 0 && msg == _taskbarCreatedMessage && !_closed)
            {
                UpdatePosition();
                _zOrderGuard?.OnTaskbarRecreated();
                ScheduleColorSample();
                ApplyClockVisibility();
            }

            if (ChangesTaskbarColor(msg, wParam, lParam))
            {
                ScheduleColorSample();
            }

            // כיבוי או יציאה מהחשבון: התהליך נהרג בלי יציאה מסודרת
            if (msg == NativeMethods.WM_ENDSESSION && wParam != IntPtr.Zero)
            {
                _clockVisibilityTimer.Stop();
                WindowsClockVisibilityService.RestoreNow();
            }

            return NativeMethods.DefSubclassProc(hwnd, msg, wParam, lParam);
        }

        private void WidgetBackground_Loaded(object sender, RoutedEventArgs e)
        {
            if (_loaded || _closed)
            {
                return;
            }

            _loaded = true;

            // מעבר למסך עם DPI אחר / שינוי קנה מידה: מודדים מחדש ומתאימים את גודל החלון
            if (WidgetBackground.XamlRoot is { } xamlRoot)
            {
                _lastRasterizationScale = xamlRoot.RasterizationScale;
                xamlRoot.Changed += XamlRoot_Changed;
            }

            ApplyLineVisibilityAndOrder();
            UpdateContent();
            ApplyBackground();
            ResizeToContent();
            UpdatePosition();

            _positionTimer.Start();
            _contentTimer.Start();
            _clockVisibilityTimer.Start();

            _zOrderGuard ??= new TaskbarZOrderGuard(_hwnd, DispatcherQueue);
            _zOrderGuard.Start();

            WindowsClockVisibilityService.ClearLegacyPolicyOnNative();

            // מיד, בלי להמתין לטיק הראשון של הטיימר
            ApplyClockVisibility();

            _ = ConfirmExplorerRestartOnStartupAsync();
        }

        private void XamlRoot_Changed(XamlRoot sender, XamlRootChangedEventArgs args)
        {
            if (_closed || sender.RasterizationScale == _lastRasterizationScale)
            {
                return;
            }

            _lastRasterizationScale = sender.RasterizationScale;
            ResizeToContent();
            UpdatePosition();
        }

        /// <summary>
        /// הסתרה + צמצום הרווח דורשים הפעלה מחדש של Explorer גם בעלייה (אוטומטית או באישור, לפי ההגדרה).
        /// לא בעלייה עם Windows, ולא אם Explorer כבר עלה מחדש מאז הפעם הקודמת.
        /// </summary>
        private async Task ConfirmExplorerRestartOnStartupAsync()
        {
            try
            {
                AppSettings settings = SettingsService.Current;
                if (!settings.HideWindowsClock || !settings.HideWindowsClockReduceGap ||
                    WindowsClockVisibilityService.GetMode() != WindowsClockMode.Legacy ||
                    StartupService.IsAutoStartLaunch() || !WindowsClockVisibilityService.NeedsExplorerRestart())
                {
                    return;
                }

                switch (settings.ExplorerAutoLaunchMode)
                {
                    case ExplorerAutoLaunchMode.Automatic:
                        WindowsClockVisibilityService.ApplyFullEffectWithRestart(true);
                        break;

                    case ExplorerAutoLaunchMode.Never:
                        // לא מפעילים ולא שואלים; אפשר להפעיל ידנית מכפתור "הפעל" בהגדרות.
                        break;

                    case ExplorerAutoLaunchMode.AskEachTime:
                    default:
                        MessageBoxResult confirm = await AppMessageBoxWindow.ShowAsync(
                            "כדי לצמצם גם את הרווח הריק שנשאר אחרי הסתרת התאריך/שעה המקורית, יש להפעיל מחדש את Explorer (שולחן העבודה ושורת המשימות ייעלמו וייטענו מחדש לרגע). להמשיך?",
                            "אישור הפעלה מחדש של Explorer",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Question,
                            this);

                        if (confirm == MessageBoxResult.Yes && !_closed)
                        {
                            WindowsClockVisibilityService.ApplyFullEffectWithRestart(true);
                        }
                        break;
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Write("ExplorerRestartPrompt", ex);
            }
        }

        /// <summary>מודד את התוכן ומתאים אליו את גודל החלון (כמו SizeToContent ב-WPF), ואז ממקם מחדש.</summary>
        private void ResizeToContent()
        {
            if (_closed)
            {
                return;
            }

            Size desired = WindowHelper.MeasureContent(this);
            if (desired.Width <= 0 || desired.Height <= 0)
            {
                return;
            }

            double scale = WindowHelper.GetScale(this);
            int width = Math.Max(1, (int)Math.Ceiling(desired.Width * scale));
            int height = Math.Max(1, (int)Math.Ceiling(desired.Height * scale));
            SizeInt32 current = AppWindow.ClientSize;
            if (current.Width == width && current.Height == height)
            {
                return;
            }

            WindowHelper.ResizeClientDip(this, desired.Width, desired.Height);

            // כל שינוי בגודל בפועל (למשל אחרי שינוי גופן/טקסט) מחייב חישוב מיקום מחדש
            UpdatePosition();
        }

        private static bool IsOnlyCtrlDown() =>
            NativeMethods.GetKeyState(NativeMethods.VK_CONTROL) < 0 &&
            NativeMethods.GetKeyState(NativeMethods.VK_SHIFT) >= 0 &&
            NativeMethods.GetKeyState(NativeMethods.VK_MENU) >= 0;

        private void WidgetBackground_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            PointerPointProperties props = e.GetCurrentPoint(WidgetBackground).Properties;

            if (props.IsRightButtonPressed)
            {
                // לחיצה ימנית מבטלת קליק/גרירה שמאלית שבאמצע. התפריט נפתח בשחרור (RightTapped).
                EndCtrlDrag();
                _leftButtonDownPending = false;
                return;
            }

            if (!props.IsLeftButtonPressed)
            {
                return;
            }

            e.Handled = true;

            if (IsOnlyCtrlDown() && !SettingsService.Current.LockWidgetPosition)
            {
                _isCtrlDragging = true;
                _dragMoved = false;
                _leftButtonDownPending = false;
                NativeMethods.GetCursorPos(out _dragStartScreenPhysical);
                _dragStartWindowPhysical = AppWindow.Position;
                WidgetBackground.CapturePointer(e.Pointer);
            }
            else
            {
                _leftButtonDownPending = true;
                _popupOpenAtPress = IsZmanimPopupOpen;
            }
        }

        private void WidgetBackground_PointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (!_isCtrlDragging)
            {
                return;
            }

            NativeMethods.GetCursorPos(out NativeMethods.POINT current);
            int deltaX = current.X - _dragStartScreenPhysical.X;
            int deltaY = current.Y - _dragStartScreenPhysical.Y;

            if (!_dragMoved && (Math.Abs(deltaX) > DragThresholdPhysicalPixels || Math.Abs(deltaY) > DragThresholdPhysicalPixels))
            {
                _dragMoved = true;
            }

            if (_dragMoved)
            {
                MoveWindowPhysical(_dragStartWindowPhysical.X + deltaX, _dragStartWindowPhysical.Y + deltaY);
            }
        }

        private void WidgetBackground_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (e.GetCurrentPoint(WidgetBackground).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonReleased)
            {
                return;
            }

            e.Handled = true;

            if (_isCtrlDragging)
            {
                EndCtrlDrag();
                WidgetBackground.ReleasePointerCapture(e.Pointer);
                return;
            }

            if (_leftButtonDownPending)
            {
                _leftButtonDownPending = false;
                ToggleZmanimPopup(_popupOpenAtPress);
            }
        }

        /// <summary>
        /// מסיים גרירת Ctrl. אם הוידג'ט זז, נשמר כ"מיקום חופשי" (ב-DIP של שורת המשימות)
        /// ומכאן לא מחושב עוד ביחס לשעון.
        /// </summary>
        private void EndCtrlDrag()
        {
            if (!_isCtrlDragging)
            {
                return;
            }

            _isCtrlDragging = false;

            if (_dragMoved)
            {
                double dpiScale = GetTaskbarDpiScale();
                PointInt32 position = AppWindow.Position;
                AppSettings settings = SettingsService.Current;
                settings.PositionMode = WidgetPositionMode.FreeDrag;
                settings.FreeDragLeft = position.X / dpiScale;
                settings.FreeDragTop = position.Y / dpiScale;
                SettingsService.Save(settings);
            }

            _dragMoved = false;
        }

        /// <summary>
        /// לחיצה ימנית על השעון הלועזי מועברת לשעון של Windows (התפריט/החלונית שלו נפתחים);
        /// בכל מקום אחר נפתח תפריט ההקשר שלנו.
        /// </summary>
        private void WidgetBackground_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            e.Handled = true;
            _isCtrlDragging = false;
            _leftButtonDownPending = false;

            Point point = e.GetPosition(WidgetBackground);

            if (TryGetGregorianClockForwardTarget(point, out IntPtr clockWnd, out RECT clockScreenRect))
            {
                ForwardRightClickToWindowsClock(clockWnd, clockScreenRect);
                return;
            }

            ApplyContextMenuTheme();
            WidgetContextMenu.ShowAt(WidgetBackground, new FlyoutShowOptions { Position = point });
        }

        /// <summary>צובע את תפריט ההקשר לפי מצב בהיר/כהה של Windows.</summary>
        private void ApplyContextMenuTheme()
        {
            WidgetContextMenu.MenuFlyoutPresenterStyle = BuildMenuPresenterStyle(AppTheme.IsDark);
        }

        /// <summary>
        /// סגנון למארז התפריט: בהיר/כהה ומימין לשמאל. תפריט שמצויר מחוץ לחלון לא תמיד יורש
        /// את ערכת החלון, ולכן היא נקבעת על המארז עצמו.
        /// </summary>
        internal static Style BuildMenuPresenterStyle(bool dark)
        {
            var style = new Style(typeof(MenuFlyoutPresenter));
            style.Setters.Add(new Setter(FrameworkElement.RequestedThemeProperty, dark ? ElementTheme.Dark : ElementTheme.Light));
            style.Setters.Add(new Setter(FrameworkElement.FlowDirectionProperty, FlowDirection.RightToLeft));
            return style;
        }

        /// <summary>
        /// כל החלונות העליונים של תהליכון הממשק (כולל חלון ה-Popup של התפריט): לחיצה בהם אינה
        /// "לחיצה בחוץ" שסוגרת את התפריט.
        /// </summary>
        internal static IntPtr[] GetUiThreadWindows()
        {
            var handles = new List<IntPtr>();
            NativeMethods.EnumThreadWindows(NativeMethods.GetCurrentThreadId(), (hwnd, _) =>
            {
                handles.Add(hwnd);
                return true;
            }, IntPtr.Zero);
            return handles.ToArray();
        }

        /// <summary>
        /// אם הנקודה (יחסית ל-WidgetBackground) על השעון הלועזי, מחזירה את חלון השעון של Windows
        /// ואת המלבן שלו (פיקסלים פיזיים).
        /// </summary>
        private bool TryGetGregorianClockForwardTarget(Point point, out IntPtr clockWnd, out RECT clockScreenRect)
        {
            clockWnd = IntPtr.Zero;
            clockScreenRect = default;

            if (GregorianClockPanel.Visibility != Visibility.Visible)
            {
                return false;
            }

            // לחיצה על החלק העברי לעולם לא מועברת ל-Windows, גם אם יש חפיפה בין הגבולות.
            if (IsPointOverElement(point, WidgetLinesPanel))
            {
                return false;
            }

            if (!IsPointOverElement(point, GregorianClockPanel))
            {
                return false;
            }

            if (!TaskbarClockLocator.TryLocateClockWindow(out IntPtr foundClockWnd) || foundClockWnd == IntPtr.Zero)
            {
                return false;
            }

            if (!NativeMethods.GetWindowRect(foundClockWnd, out RECT rect))
            {
                return false;
            }

            // כשההסתרה + צמצום הרווח פעילים, למלבן השעון אין שטח, ולחיצה שם הייתה פוגעת בסמל אחר במגש.
            // במקרה כזה נופלים לתפריט שלנו.
            if (rect.Width <= 1 || rect.Height <= 1)
            {
                return false;
            }

            clockWnd = foundClockWnd;
            clockScreenRect = rect;
            return true;
        }

        /// <summary>
        /// האם הנקודה (יחסית ל-WidgetBackground) בתוך גבולות האלמנט. שתיהן באותו מרחב XAML, כך
        /// שהמיראור של FlowDirection="RightToLeft" מטופל ע"י XAML עצמו ואין צורך לתקן אותו ידנית.
        /// </summary>
        private bool IsPointOverElement(Point point, FrameworkElement targetElement)
        {
            if (targetElement.ActualWidth <= 0 || targetElement.ActualHeight <= 0)
            {
                return false;
            }

            try
            {
                Rect bounds = targetElement.TransformToVisual(WidgetBackground)
                    .TransformBounds(new Rect(0, 0, targetElement.ActualWidth, targetElement.ActualHeight));
                return bounds.Contains(point);
            }
            catch (ArgumentException)
            {
                return false; // עדיין לא בעץ הויזואלי
            }
        }

        /// <summary>
        /// לחיצה ימנית אמיתית (SendInput) במרכז השעון של Windows, והחזרת הסמן למקומו. שעון מוסתר מוצג
        /// לרגע, וטיימר ההסתרה מסתיר אותו שוב.
        /// </summary>
        private static void ForwardRightClickToWindowsClock(IntPtr clockWnd, RECT clockScreenRect)
        {
            if (!NativeMethods.IsWindowVisible(clockWnd))
            {
                NativeMethods.ShowWindowAsync(clockWnd, NativeMethods.SW_SHOW);
            }

            NativeMethods.GetCursorPos(out NativeMethods.POINT originalCursor);

            int targetX = clockScreenRect.Left + clockScreenRect.Width / 2;
            int targetY = clockScreenRect.Top + clockScreenRect.Height / 2;
            NativeMethods.SetCursorPos(targetX, targetY);

            var inputs = new NativeMethods.INPUT[2];
            inputs[0] = new NativeMethods.INPUT { type = NativeMethods.INPUT_MOUSE, mi = new NativeMethods.MOUSEINPUT { dwFlags = NativeMethods.MOUSEEVENTF_RIGHTDOWN } };
            inputs[1] = new NativeMethods.INPUT { type = NativeMethods.INPUT_MOUSE, mi = new NativeMethods.MOUSEINPUT { dwFlags = NativeMethods.MOUSEEVENTF_RIGHTUP } };
            NativeMethods.SendInput(2, inputs, System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.INPUT>());

            // מחזירים את הסמן למקומו המקורי - מבחינת המשתמש הלחיצה הייתה על
            // הוידג'ט שלנו, לא על השעון האמיתי (שנמצא במיקום אחר על המסך).
            NativeMethods.SetCursorPos(originalCursor.X, originalCursor.Y);
        }

        private void SetZOrderGuardPaused(bool paused)
        {
            if (_zOrderGuard is not null)
            {
                _zOrderGuard.Paused = paused;
            }
        }

        /// <summary>
        /// בוחר גופן וגודל שמדמים במדוייק את תצוגת השעון/תאריך המקורית של Windows:
        /// "Segoe UI Variable" ב-Windows 11, ו-"Segoe UI" ב-Windows 10.
        /// </summary>
        private void ApplyPlatformAppropriateFont()
        {
            AppSettings settings = SettingsService.Current;

            FontFamily fontFamily;
            double fontSize;

            if (settings.UseCustomFont && !string.IsNullOrWhiteSpace(settings.FontFamilyName) && settings.FontSize > 0)
            {
                fontFamily = new FontFamily(settings.FontFamilyName);
                fontSize = settings.FontSize;
            }
            else
            {
                bool isWindows11OrNewer = Environment.OSVersion.Version.Build >= 22000;
                fontFamily = isWindows11OrNewer
                    ? new FontFamily("Segoe UI Variable Text, Segoe UI")
                    : new FontFamily("Segoe UI");
                fontSize = 12.0;
            }

            TopLineText.FontFamily = fontFamily;
            TopLineText.FontSize = fontSize;
            BottomLineText.FontFamily = fontFamily;
            BottomLineText.FontSize = fontSize;
            GregorianTimeText.FontFamily = fontFamily;
            GregorianTimeText.FontSize = fontSize;
            GregorianDateText.FontFamily = fontFamily;
            GregorianDateText.FontSize = fontSize;
        }

        /// <summary>
        /// מיישם את הגדרות הצגה/הסתרה וסדר של שתי השורות העבריות, וכן את
        /// הצגת/מיקום השעון הלועזי המשולב (לצד ימין/שמאל של השורות העבריות).
        /// </summary>
        private void ApplyLineVisibilityAndOrder()
        {
            AppSettings settings = SettingsService.Current;

            TopLineText.Visibility = settings.ShowTopLine ? Visibility.Visible : Visibility.Collapsed;
            BottomLineText.Visibility = settings.ShowBottomLine ? Visibility.Visible : Visibility.Collapsed;

            int topIndex = WidgetLinesPanel.Children.IndexOf(TopLineText);
            int bottomIndex = WidgetLinesPanel.Children.IndexOf(BottomLineText);
            if (topIndex >= 0 && bottomIndex >= 0)
            {
                bool currentlySwapped = topIndex > bottomIndex;
                if (currentlySwapped != settings.SwapLineOrder)
                {
                    WidgetLinesPanel.Children.Remove(TopLineText);
                    WidgetLinesPanel.Children.Remove(BottomLineText);

                    if (settings.SwapLineOrder)
                    {
                        WidgetLinesPanel.Children.Add(BottomLineText);
                        WidgetLinesPanel.Children.Add(TopLineText);
                    }
                    else
                    {
                        WidgetLinesPanel.Children.Add(TopLineText);
                        WidgetLinesPanel.Children.Add(BottomLineText);
                    }
                }
            }

            bool showGregorian = settings.ShowGregorianClock;
            GregorianClockPanel.Visibility = showGregorian ? Visibility.Visible : Visibility.Collapsed;

            // המפריד תופס מקום כל עוד השעון מוצג, כדי שהרווח לא ישתנה; בלי קו הוא רק שקוף.
            ClockSeparator.Visibility = showGregorian ? Visibility.Visible : Visibility.Collapsed;
            ClockSeparator.Background = SeparatorBrush(settings.ShowGregorianSeparator);

            // משבצת "חג ומועד" נכללת בסדר כשהיא מופעלת, גם בלי חג היום (UpdateContent קובע אם מוצגת).
            bool showHolidaySlot = settings.ShowHolidayPanel;

            if (_lastShowGregorianClock != showGregorian || _lastGregorianClockSide != settings.GregorianClockSide ||
                _lastShowHolidayPanel != showHolidaySlot || _lastHolidayPanelSide != settings.HolidayPanelSide)
            {
                // בחלון RTL הילד הראשון מוצג מימין: שעון בצד שמאל = הילד האחרון, ולהיפך.
                RootLayoutPanel.Children.Clear();

                var order = new List<UIElement>();

                if (showHolidaySlot && settings.HolidayPanelSide == HolidayPanelPosition.BetweenHebrewAndGregorian)
                {
                    // רצף מפורש עם מפריד אחד לכל זוג שכנים, כדי שלא יהיה כפל מפרידים בצד אחד.
                    if (settings.GregorianClockSide == WidgetAttachSide.Right)
                    {
                        order.Add(GregorianClockPanel);
                        order.Add(ClockSeparator);
                        order.Add(HolidayPanel);
                        order.Add(HolidaySeparator);
                        order.Add(WidgetLinesPanel);
                    }
                    else
                    {
                        order.Add(WidgetLinesPanel);
                        order.Add(HolidaySeparator);
                        order.Add(HolidayPanel);
                        order.Add(ClockSeparator);
                        order.Add(GregorianClockPanel);
                    }
                }
                else
                {
                    // "ימין"/"שמאל" ממקמים את חלק "חג ומועד" בקצה ה**כולל**
                    // של הוידג'ט (לפני/אחרי כל השאר, לא בין העברי ללועזי).
                    if (showHolidaySlot && settings.HolidayPanelSide == HolidayPanelPosition.FarRight)
                    {
                        order.Add(HolidayPanel);
                        order.Add(HolidaySeparator);
                    }

                    if (settings.GregorianClockSide == WidgetAttachSide.Right)
                    {
                        order.Add(GregorianClockPanel);
                        order.Add(ClockSeparator);
                        order.Add(WidgetLinesPanel);
                    }
                    else
                    {
                        order.Add(WidgetLinesPanel);
                        order.Add(ClockSeparator);
                        order.Add(GregorianClockPanel);
                    }

                    if (showHolidaySlot && settings.HolidayPanelSide == HolidayPanelPosition.FarLeft)
                    {
                        order.Add(HolidaySeparator);
                        order.Add(HolidayPanel);
                    }
                }

                foreach (UIElement child in order)
                {
                    RootLayoutPanel.Children.Add(child);
                }

                _lastShowGregorianClock = showGregorian;
                _lastGregorianClockSide = settings.GregorianClockSide;
                _lastShowHolidayPanel = showHolidaySlot;
                _lastHolidayPanelSide = settings.HolidayPanelSide;
            }
        }

        private static Brush SeparatorBrush(bool visible) =>
            new SolidColorBrush(visible ? ColorHelper.FromArgb(0x55, 0xFF, 0xFF, 0xFF) : Colors.Transparent);

        /// <summary>
        /// רקע ומסגרת הוידג'ט: שקוף כברירת מחדל, או צבע ושקיפות מההגדרות.
        /// </summary>
        private void ApplyBackground()
        {
            AppSettings settings = SettingsService.Current;

            // מעל השעון של Windows הרקע חייב להיות אטום, אחרת הטקסט שמתחת ייראה
            if (ClockSpaceReserver.IsActive)
            {
                Color cover;
                if (settings.UseCustomBackgroundColor && TryParseColor(settings.WidgetBackgroundColorHex, out Color custom))
                {
                    cover = ColorHelper.FromArgb(255, custom.R, custom.G, custom.B);
                }
                else
                {
                    // הצבע האמיתי של שורת המשימות; אם אי אפשר לדגום (חלון מכסה אותה) ננסה בסבב הבא
                    if (_sampleColorAfterUtc <= DateTime.UtcNow &&
                        TaskbarClockLocator.TryLocateClockButton(out RECT nativeClock) &&
                        TaskbarColorSampler.TrySample(nativeClock, out Color sampled))
                    {
                        _taskbarColor = sampled;
                        _sampleColorAfterUtc = null;
                    }

                    cover = _taskbarColor ?? (TaskbarThemeService.IsTaskbarLightTheme()
                        ? ColorHelper.FromArgb(255, 0xEE, 0xEE, 0xEE)
                        : ColorHelper.FromArgb(255, 0x1C, 0x1C, 0x1C));
                }

                if (WidgetBackground.Background is not SolidColorBrush brush || brush.Color != cover)
                {
                    WidgetBackground.Background = new SolidColorBrush(cover);
                }

                _lastUseCustomBackground = null; // לצייר מחדש את הרקע הרגיל כשיוצאים מהמצב
                return;
            }

            _sampleColorAfterUtc = DateTime.MinValue; // בפעם הבאה שמחליפים את השעון דוגמים מחדש

            if (_lastUseCustomBackground == settings.UseCustomBackgroundColor &&
                _lastBackgroundColorHex == settings.WidgetBackgroundColorHex &&
                _lastBackgroundOpacity == settings.WidgetBackgroundOpacity &&
                _lastUseWidgetBorder == settings.UseWidgetBorder &&
                _lastWidgetBorderColorHex == settings.WidgetBorderColorHex &&
                _lastWidgetBorderThickness == settings.WidgetBorderThickness)
            {
                return;
            }

            if (settings.UseWidgetBorder && TryParseColor(settings.WidgetBorderColorHex, out Color borderColor))
            {
                WidgetBackground.BorderBrush = new SolidColorBrush(borderColor);
                WidgetBackground.BorderThickness = new Thickness(Math.Max(0, settings.WidgetBorderThickness));
            }
            else
            {
                WidgetBackground.BorderBrush = null;
                WidgetBackground.BorderThickness = new Thickness(0);
            }

            _lastUseWidgetBorder = settings.UseWidgetBorder;
            _lastWidgetBorderColorHex = settings.WidgetBorderColorHex;
            _lastWidgetBorderThickness = settings.WidgetBorderThickness;

            if (settings.UseCustomBackgroundColor && TryParseColor(settings.WidgetBackgroundColorHex, out Color color))
            {
                byte alpha = (byte)Math.Clamp(settings.WidgetBackgroundOpacity * 255.0, 0, 255);
                WidgetBackground.Background = new SolidColorBrush(ColorHelper.FromArgb(alpha, color.R, color.G, color.B));
            }
            else
            {
                // Alpha=1 ולא 0: בלתי נראה, אבל כל שטח הוידג'ט קולט לחיצות ולא רק פיקסלי הטקסט.
                WidgetBackground.Background = new SolidColorBrush(ColorHelper.FromArgb(1, 0, 0, 0));
            }

            _lastUseCustomBackground = settings.UseCustomBackgroundColor;
            _lastBackgroundColorHex = settings.WidgetBackgroundColorHex;
            _lastBackgroundOpacity = settings.WidgetBackgroundOpacity;
        }

        /// <summary>
        /// מעדכן את שורות הטקסט (עברי + לועזי) ואת צבען, רק כאשר יש שינוי
        /// בפועל - כדי להימנע מעדכוני פריסה מיותרים.
        /// </summary>
        private void UpdateContent()
        {
            AppSettings settings = SettingsService.Current;

            // "הצג את הוידג'ט" מסתיר רק את החלון; הטיימרים וההתראות ממשיכים לרוץ.
            SetWidgetVisible(settings.ShowWidget);

            DateTime now = AppTimeService.Now();
            DateTime hebrewDisplayDate = HebrewDayRolloverService.GetEffectiveHebrewDate(now, settings, SettingsService.BuildLocation());
            HebrewDateDisplay display = HebrewDateFormatter.Format(hebrewDisplayDate);

            if (display.TopLine != _lastTopLine)
            {
                TopLineText.Text = display.TopLine;
                _lastTopLine = display.TopLine;
            }

            if (display.BottomLine != _lastBottomLine)
            {
                BottomLineText.Text = display.BottomLine;
                _lastBottomLine = display.BottomLine;
            }

            // "חג ומועד" מוצג רק אם הופעל וגם יש חג ביום העברי המוצג (כולל מעבר יום בשקיעה).
            string? holidayName = HolidayCalendar.GetDisplayText(hebrewDisplayDate, HolidayDisplayContext.Widget);
            bool showHolidayContent = settings.ShowHolidayPanel && !string.IsNullOrEmpty(holidayName);

            if (holidayName != _lastHolidayName)
            {
                HolidayPanelText.Text = holidayName ?? string.Empty;
                _lastHolidayName = holidayName;
            }

            HolidayPanel.Visibility = showHolidayContent ? Visibility.Visible : Visibility.Collapsed;
            HolidaySeparator.Visibility = showHolidayContent ? Visibility.Visible : Visibility.Collapsed;
            HolidaySeparator.Background = SeparatorBrush(settings.ShowHolidaySeparator);

            // פורמט התאריך הלועזי לפי ההגדרות, בלוח הלועזי תמיד (GregorianDisplayCulture).
            string gregorianTime = AppTimeService.FormatClockTime(now);
            string gregorianDate = FormatGregorianDate(now, settings.GregorianDateFormat);

            if (gregorianTime != _lastGregorianTime)
            {
                GregorianTimeText.Text = gregorianTime;
                _lastGregorianTime = gregorianTime;
            }

            if (gregorianDate != _lastGregorianDate)
            {
                GregorianDateText.Text = gregorianDate;
                _lastGregorianDate = gregorianDate;
            }

            if (settings.UseCustomTextColor)
            {
                if (_lastCustomColorHex != settings.CustomTextColorHex)
                {
                    Brush customBrush = new SolidColorBrush(
                        TryParseColor(settings.CustomTextColorHex, out Color customColor) ? customColor : Colors.White);

                    SetAllTextColors(customBrush);
                    _lastCustomColorHex = settings.CustomTextColorHex;
                    _lastIsLightTheme = null;
                }

                return;
            }

            _lastCustomColorHex = null;

            bool isLightTheme = TaskbarThemeService.IsTaskbarLightTheme();
            if (_lastIsLightTheme != isLightTheme)
            {
                SetAllTextColors(new SolidColorBrush(isLightTheme ? Colors.Black : Colors.White));
                _lastIsLightTheme = isLightTheme;
            }
        }

        /// <summary>פורמט תאריך שגוי בהגדרות (נערך ידנית) לא מפיל את הוידג'ט - נופלים לברירת המחדל.</summary>
        private static string FormatGregorianDate(DateTime now, string format)
        {
            try
            {
                return now.ToString(format, AppTimeService.GregorianDisplayCulture);
            }
            catch (FormatException)
            {
                return now.ToString("dd/MM/yyyy", AppTimeService.GregorianDisplayCulture);
            }
        }

        /// <summary>מציג/מסתיר את חלון הוידג'ט, רק כשהמצב באמת משתנה.</summary>
        private void SetWidgetVisible(bool visible)
        {
            if (AppWindow.IsVisible == visible)
            {
                return;
            }

            if (visible)
            {
                WindowHelper.ShowWithoutActivating(this);
                _zOrderGuard?.EnsureAboveTaskbar();
            }
            else
            {
                AppWindow.Hide();
            }
        }

        private void SetAllTextColors(Brush brush)
        {
            TopLineText.Foreground = brush;
            BottomLineText.Foreground = brush;
            GregorianTimeText.Foreground = brush;
            GregorianDateText.Foreground = brush;
            HolidayPanelText.Foreground = brush;
        }

        private static bool TryParseColor(string hex, out Color color)
        {
            try
            {
                color = AppTheme.ParseColor(hex);
                return true;
            }
            catch (Exception ex) when (ex is FormatException or ArgumentException or NullReferenceException)
            {
                color = Colors.White;
                return false;
            }
        }

        private static double GetTaskbarDpiScale()
        {
            double dpiScale = TaskbarClockLocator.GetTaskbarDpiScale();
            return dpiScale > 0 ? dpiScale : 1.0;
        }

        private void MoveWindowPhysical(int left, int top) =>
            NativeMethods.SetWindowPos(_hwnd, IntPtr.Zero, left, top, 0, 0,
                NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);

        /// <summary>
        /// ממקם את הוידג'ט לפי מצב המיקום: ליד כפתור "^" או השעון, מרחק קבוע מקצה שורת המשימות, או מיקום
        /// חופשי. החישוב בפיקסלים פיזיים; ערכים שמורים ב-DIP של שורת המשימות.
        /// </summary>
        internal void UpdatePosition()
        {
            if (_closed)
            {
                return;
            }

            AppSettings settings = SettingsService.Current;

            // מסך-על של ה-Shell פתוח: נשארים במקום היציב האחרון.
            if (settings.PositionMode != WidgetPositionMode.FreeDrag &&
                _lastStableLeft.HasValue && _lastStableTop.HasValue &&
                IsShellOverlayLikelyOpen())
            {
                PositionDiagnosticsLogger.Log("מסך-על Shell זוהה כפתוח - מדלגים על עדכון מיקום, נשארים ב-" +
                    $"({_lastStableLeft.Value}, {_lastStableTop.Value}) px");
                return;
            }

            // בזמן גרירה פעילה לא "מתקנים" את המיקום - אחרת הגרירה תילחם בעדכון האוטומטי
            if (_isCtrlDragging)
            {
                return;
            }

            double dpiScale = GetTaskbarDpiScale();

            SizeInt32 size = AppWindow.Size;
            double widgetWidth = size.Width;
            double widgetHeight = size.Height;

            double newLeft;
            double newTop;

            if (ClockSpaceReserver.IsActive && TaskbarClockLocator.TryLocateClockButton(out RECT nativeClock))
            {
                // ממורכז מעל השעון המורחב של Windows, בלי קשר למצב המיקום
                newLeft = nativeClock.Left + (nativeClock.Width - widgetWidth) / 2.0;
                newTop = nativeClock.Top + (nativeClock.Height - widgetHeight) / 2.0;
            }
            else if (settings.PositionMode == WidgetPositionMode.FreeDrag && settings.FreeDragLeft.HasValue && settings.FreeDragTop.HasValue)
            {
                newLeft = settings.FreeDragLeft.Value * dpiScale;
                newTop = settings.FreeDragTop.Value * dpiScale;
            }
            else if (settings.PositionMode == WidgetPositionMode.CustomEdgeOffset)
            {
                if (!TaskbarClockLocator.TryGetTaskbarRect(out RECT taskbarRect))
                {
                    return; // שורת המשימות לא נמצאה כרגע
                }

                double offset = settings.CustomOffsetPixels * dpiScale;
                newLeft = settings.CustomOffsetSide == WidgetAttachSide.Left
                    ? taskbarRect.Left + offset
                    : taskbarRect.Right - offset - widgetWidth;

                // בתוך גובה שורת המשימות, ממורכז אנכית.
                newTop = taskbarRect.Top + (taskbarRect.Height - widgetHeight) / 2.0;
            }
            else
            {
                // צמוד לכפתור "^" במגש: לצד הימני שלו ב-RTL ולשמאלי ב-LTR, כמו סמל מגש חדש.
                // הכפתור זז כשמוסיפים סמלים, והוידג'ט זז איתו בבדיקה הבאה.
                bool isRtl = TaskbarClockLocator.IsTaskbarRightToLeft();

                if (TaskbarClockLocator.TryLocateChevronButton(out RECT chevronRect))
                {
                    newLeft = isRtl ? chevronRect.Right : chevronRect.Left - widgetWidth;
                    newTop = chevronRect.Top + (chevronRect.Height - widgetHeight) / 2.0;
                }
                else if (TaskbarClockLocator.TryLocateClock(out RECT clockRect))
                {
                    // אין כפתור "^": נצמדים לצד הפנימי של השעון.
                    newLeft = isRtl ? clockRect.Right : clockRect.Left - widgetWidth;
                    newTop = clockRect.Top + (clockRect.Height - widgetHeight) / 2.0;
                }
                else
                {
                    return; // שורת המשימות לא נמצאה כרגע (למשל בזמן הפעלה מחדש של explorer)
                }
            }

            // הידוק לגבולות המסך המלאים (לא אזור העבודה), כדי שאפשר יהיה למקם גם בתוך שורת המשימות.
            if (TaskbarClockLocator.TryGetTaskbarMonitorFullRect(out RECT monitorRect))
            {
                if (newLeft + widgetWidth > monitorRect.Right)
                {
                    newLeft = monitorRect.Right - widgetWidth;
                }

                if (newLeft < monitorRect.Left)
                {
                    newLeft = monitorRect.Left;
                }

                if (newTop + widgetHeight > monitorRect.Bottom)
                {
                    newTop = monitorRect.Bottom - widgetHeight;
                }

                if (newTop < monitorRect.Top)
                {
                    newTop = monitorRect.Top;
                }

                // זוכרים מראש אם לוח זמנים ממורכז מעל הוידג'ט (ברוחב משוער) היה חורג מהמסך,
                // כדי שבפתיחה הוא ייפתח מיושר לקצה ולא יקפוץ.
                const double estimatedPopupWidthDip = 300.0;
                double halfPopupWidth = estimatedPopupWidthDip * dpiScale / 2.0;
                double widgetCenterX = newLeft + (widgetWidth / 2.0);

                if (widgetCenterX + halfPopupWidth > monitorRect.Right)
                {
                    _cachedEdgeSnapAlignment = WidgetAttachSide.Right;
                }
                else if (widgetCenterX - halfPopupWidth < monitorRect.Left)
                {
                    _cachedEdgeSnapAlignment = WidgetAttachSide.Left;
                }
                else
                {
                    _cachedEdgeSnapAlignment = null;
                }
            }

            int left = (int)Math.Round(newLeft);
            int top = (int)Math.Round(newTop);

            // קפיצה גדולה מוחלת רק אם חזרה זהה בבדיקה הבאה.
            if (_lastStableLeft.HasValue && _lastStableTop.HasValue)
            {
                int jump = Math.Max(Math.Abs(left - _lastStableLeft.Value), Math.Abs(top - _lastStableTop.Value));

                if (jump > SuspiciousPositionJumpThresholdDip * dpiScale)
                {
                    double tolerance = SuspiciousPositionMatchToleranceDip * dpiScale;
                    bool matchesPreviousPending =
                        _pendingSuspiciousLeft.HasValue && _pendingSuspiciousTop.HasValue &&
                        Math.Abs(left - _pendingSuspiciousLeft.Value) < tolerance &&
                        Math.Abs(top - _pendingSuspiciousTop.Value) < tolerance;

                    if (!matchesPreviousPending)
                    {
                        // קפיצה חשודה חדשה - עדיין לא ראינו אותה פעמיים ברציפות.
                        // לא מיישמים הפעם; הוידג'ט נשאר במקומו האחרון היציב.
                        PositionDiagnosticsLogger.Log(
                            $"קפיצה חשודה ({jump} px): מ-({_lastStableLeft.Value},{_lastStableTop.Value}) " +
                            $"ל-({left},{top}), מצב={settings.PositionMode} - ממתין לאישור בבדיקה הבאה");
                        _pendingSuspiciousLeft = left;
                        _pendingSuspiciousTop = top;
                        return;
                    }

                    // אותה קפיצה בדיוק נראתה גם בבדיקה הקודמת - כנראה שינוי
                    // אמיתי (לא רק פריים חולף), ממשיכים ליישם אותה כרגיל.
                    PositionDiagnosticsLogger.Log(
                        $"קפיצה חשודה ({jump} px) אושרה (נראתה פעמיים ברציפות) - מוחלת: ({left},{top})");
                }

                _pendingSuspiciousLeft = null;
                _pendingSuspiciousTop = null;
            }

            _lastStableLeft = left;
            _lastStableTop = top;

            PointInt32 current = AppWindow.Position;
            if (current.X != left || current.Y != top)
            {
                PositionDiagnosticsLogger.Log($"מיקום הוחל: ({left},{top}) px, מצב={settings.PositionMode}");
                MoveWindowPhysical(left, top);
            }
        }

        private void ZmanimMenuItem_Click(object sender, RoutedEventArgs e)
        {
            ToggleZmanimPopup(IsZmanimPopupOpen);
        }

        private bool IsZmanimPopupOpen => _zmanimPopup is { IsOpen: true };

        /// <summary>
        /// סוגר את התפריט בלחיצה בכל מקום במסך (GlobalClickWatcher), ועוצר את העלאת הוידג'ט
        /// כדי שלא יסתיר את התפריט.
        /// </summary>
        private void WidgetContextMenu_Opened(object? sender, object e)
        {
            SetZOrderGuardPaused(true);

            _widgetMenuClickWatcher?.Dispose();
            _widgetMenuClickWatcher = new GlobalClickWatcher(
                onClickOutside: () => DispatcherQueue.TryEnqueue(() => WidgetContextMenu.Hide()),
                getProtectedRootHandles: GetUiThreadWindows);
        }

        private void WidgetContextMenu_Closed(object? sender, object e)
        {
            _widgetMenuClickWatcher?.Dispose();
            _widgetMenuClickWatcher = null;
            SetZOrderGuardPaused(false);
        }

        private void SettingsMenuItem_Click(object sender, RoutedEventArgs e)
        {
            OpenSettings(SettingsWindow.WidgetTabIndex);
        }

        private void NotificationsMenuItem_Click(object sender, RoutedEventArgs e)
        {
            OpenSettings(SettingsWindow.NotificationsTabIndex);
        }

        /// <summary>
        /// פותח את ההגדרות או מביא אותן לקדמה. forceTabIndex עובר ללשונית גם אם החלון כבר פתוח;
        /// בלעדיו הלשונית הנוכחית נשמרת.
        /// </summary>
        public void OpenSettings(int? forceTabIndex = null)
        {
            if (_closed)
            {
                return;
            }

            if (_settingsWindow is not null)
            {
                if (forceTabIndex.HasValue)
                {
                    _settingsWindow.SelectTab(forceTabIndex.Value);
                }

                _settingsWindow.Activate();
                return;
            }

            var settingsWindow = new SettingsWindow(forceTabIndex ?? 0);
            settingsWindow.Closed += (_, _) =>
            {
                if (ReferenceEquals(_settingsWindow, settingsWindow))
                {
                    _settingsWindow = null;
                }
            };
            _settingsWindow = settingsWindow;
            settingsWindow.Activate();
        }

        /// <summary>
        /// פותח או סוגר את חלונית זמני היום. wasOpen נקבע ברגע הלחיצה: עד השחרור הלוח כבר עלול
        /// להתחיל להיסגר מאיבוד פוקוס, ולחיצה שנועדה לסגור הייתה פותחת אותו מחדש.
        /// </summary>
        private void ToggleZmanimPopup(bool wasOpen)
        {
            if (wasOpen)
            {
                _zmanimPopup?.CloseOnce();
                return;
            }

            if (_zmanimPopup is not null)
            {
                _zmanimPopup.Reopen();
                return;
            }

            // הוידג'ט "מוגן" בחלונית: לחיצה עליו כשהיא פתוחה מגיעה לכאן וסוגרת אותה, ולא נחשבת לחיצה בחוץ.
            var popup = new ZmanimPopup(_hwnd);
            popup.Closed += (_, _) =>
            {
                if (ReferenceEquals(_zmanimPopup, popup))
                {
                    _zmanimPopup = null;
                }
            };
            _zmanimPopup = popup;

            // ממקמים לפני ההצגה (בפיקסלים פיזיים), כדי שהחלון לא יופיע לרגע במקום אחר ואז יקפוץ
            PointInt32 position = AppWindow.Position;
            popup.PositionAboveWidget(position.X, position.Y, AppWindow.Size.Width, _cachedEdgeSnapAlignment);
            popup.Show();
        }

        private async void AboutMenuItem_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await AboutDialogHelper.ShowAsync(this);
            }
            catch (Exception ex)
            {
                ErrorLog.Write("About", ex);
            }
        }

        private void ExitMenuItem_Click(object sender, RoutedEventArgs e)
        {
            ShutDownCompletely();
        }

        /// <summary>
        /// יציאה מלאה מהתוכנה: מ"יציאה" בתפריט או מבקשת יציאה מתהליך ההגדרות.
        /// </summary>
        private async void ShutDownCompletely()
        {
            if (_shutdownStarted)
            {
                return;
            }

            _shutdownStarted = true;

            try
            {
                StopTimersAndGuard();

                // השעון של Windows חוזר עם היציאה
                WindowsClockVisibilityService.RestoreNow();

                // עם צמצום הרווח (Windows 10) צריך גם הפעלה מחדש של Explorer כדי להחזיר את המצב לקדמותו,
                // לפי ExplorerAutoLaunchMode (אוטומטי, לעולם לא, או לשאול).
                if (SettingsService.Current.HideWindowsClock && SettingsService.Current.HideWindowsClockReduceGap &&
                    WindowsClockVisibilityService.GetMode() == WindowsClockMode.Legacy)
                {
                    switch (SettingsService.Current.ExplorerAutoLaunchMode)
                    {
                        case ExplorerAutoLaunchMode.Automatic:
                            WindowsClockVisibilityService.ApplyFullEffectWithRestart(false);
                            break;

                        case ExplorerAutoLaunchMode.Never:
                            // לא מפעילים ולא שואלים - בדיוק כמו בעלייה.
                            break;

                        case ExplorerAutoLaunchMode.AskEachTime:
                        default:
                            MessageBoxResult restoreConfirm = await AppMessageBoxWindow.ShowAsync(
                                "התוכנה מוגדרת גם לצמצם את הרווח הריק שנשאר במקום התאריך/שעה המקורית - כדי להחזיר את זה לגמרי לקדמותו צריך להפעיל מחדש את Explorer (שולחן העבודה ושורת המשימות ייעלמו וייטענו מחדש לרגע). להחזיר עכשיו?",
                                "החזרת התצוגה המקורית",
                                MessageBoxButton.YesNo,
                                MessageBoxImage.Question,
                                this);

                            if (restoreConfirm == MessageBoxResult.Yes)
                            {
                                WindowsClockVisibilityService.ApplyFullEffectWithRestart(false);
                            }
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Write("ShutDown", ex);
            }
            finally
            {
                App.Shutdown();
            }
        }

        private void StopTimersAndGuard()
        {
            _positionTimer.Stop();
            _contentTimer.Stop();
            _clockVisibilityTimer.Stop();
            _updatePromptTimer.Stop();
            _zOrderGuard?.Dispose();
            _zOrderGuard = null;
        }

        private void MainWindow_Closed(object sender, WindowEventArgs args)
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            StopTimersAndGuard();
            SettingsService.SettingsChanged -= SettingsService_SettingsChanged;
            AppTheme.Changed -= ApplyContextMenuTheme;
            _widgetMenuClickWatcher?.Dispose();
            _widgetMenuClickWatcher = null;
            NativeMethods.RemoveWindowSubclass(_hwnd, _subclassProc, UIntPtr.Zero);

            if (WidgetBackground.XamlRoot is { } xamlRoot)
            {
                xamlRoot.Changed -= XamlRoot_Changed;
            }
        }
    }
}
