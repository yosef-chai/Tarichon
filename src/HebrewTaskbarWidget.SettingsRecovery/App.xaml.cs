using System.Threading;
using HebrewTaskbarWidget.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace HebrewTaskbarWidget
{
    /// <summary>רגיל: הוידג'ט, ההתראות ותצוגת שולחן העבודה (מופע אחד).
    /// "--settings": רק פאנל ההגדרות; שמירה מאותתת לוידג'ט הרץ דרך CrossProcessSignal.</summary>
    public partial class App : Application
    {
        private const string MutexName = "HebrewTaskbarWidget_SingleInstance_Mutex_9F2C6C4E";

        private readonly bool _settingsOnly;
        private Mutex? _singleInstanceMutex;
        private MainWindow? _mainWindow;
        private DesktopOverlayWindow? _overlayWindow;
        private bool _shuttingDown;

        /// <summary>חוט ה-UI של האפליקציה. שירותים שרצים ברקע מעבירים אליו עבודה דרכו.</summary>
        public static DispatcherQueue UiQueue { get; private set; } = null!;

        /// <summary>חלון הוידג'ט (null במצב הגדרות בלבד).</summary>
        public static MainWindow? WidgetWindow => (Current as App)?._mainWindow;

        public App(string[] args)
        {
            _settingsOnly = args.Any(a => string.Equals(a, "--settings", StringComparison.OrdinalIgnoreCase));
#if DEBUG
            int selfTest = Array.FindIndex(args, a => a == "--ui-selftest");
            if (selfTest >= 0 && selfTest + 1 < args.Length)
            {
                _selfTestDirectory = args[selfTest + 1];
                int filter = Array.FindIndex(args, a => a == "--filter");
                _selfTestFilter = filter >= 0 && filter + 1 < args.Length ? args[filter + 1] : null;
            }
#endif

            // הוידג'ט חי גם כשאין אף חלון פתוח (למשל אחרי סגירת חלון ההגדרות); יציאה רק דרך Shutdown()
            DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;

            // רשת ביטחון: חריגה באירוע UI לא מפילה את התוכנה, אלא נרשמת ל-errors.log
            UnhandledException += (_, e) =>
            {
                ErrorLog.Write("UI", e.Exception);
                e.Handled = true;
            };
            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                ErrorLog.Write("Task", e.Exception);
                e.SetObserved();
            };
            AppDomain.CurrentDomain.UnhandledException += (_, e) => ErrorLog.Write("Fatal", e.ExceptionObject as Exception);

            InitializeComponent();
        }

        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            UiQueue = DispatcherQueue.GetForCurrentThread();

#if DEBUG
            if (_selfTestDirectory is not null)
            {
                Directory.CreateDirectory(_selfTestDirectory);
                ErrorLog.RedirectTo(_selfTestDirectory);
                _ = RunSelfTestsAsync(_selfTestDirectory, _selfTestFilter);
                return;
            }
#endif

            if (_settingsOnly)
            {
                var settingsWindow = new SettingsWindow();
                settingsWindow.Closed += (_, _) => Shutdown();
                settingsWindow.Activate();
                return;
            }

            _singleInstanceMutex = new Mutex(initiallyOwned: true, name: MutexName, createdNew: out bool isNewInstance);
            if (!isNewInstance)
            {
                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
                _ = ShowAlreadyRunningAndExitAsync();
                return;
            }

            // גם קריסה ועדכון (Environment.Exit) מחזירים את השעון של Windows
            AppDomain.CurrentDomain.ProcessExit += (_, _) => WindowsClockVisibilityService.RestoreNow();
            AppDomain.CurrentDomain.UnhandledException += (_, _) => WindowsClockVisibilityService.RestoreNow();

            _mainWindow = new MainWindow();
            _mainWindow.Show();

            ZmanimNotificationService.Start();

            ApplyOverlaySettings();
            SettingsService.SettingsChanged += (_, _) => UiQueue.TryEnqueue(ApplyOverlaySettings);

            if (SettingsService.Current.CheckForUpdates && UpdateService.IsDailyCheckDue())
            {
                // בדיקה שקטה ברקע; אם נמצא עדכון, לשונית "כללי" בהגדרות מציגה אותו
                _ = UpdateService.CheckForUpdateAsync();
            }
        }

#if DEBUG
        private readonly string? _selfTestDirectory;
        private readonly string? _selfTestFilter;

        private async Task RunSelfTestsAsync(string directory, string? filter)
        {
            int failures;
            try
            {
                failures = await SelfTests.SelfTestRunner.RunAsync(directory, filter);
            }
            catch (Exception ex)
            {
                ErrorLog.Write("SelfTest", ex);
                await File.WriteAllTextAsync(Path.Combine(directory, "results.txt"), "FAIL runner: " + ex);
                failures = 1;
            }

            Environment.ExitCode = failures;
            Exit();
        }
#endif

        private static async Task ShowAlreadyRunningAndExitAsync()
        {
            await AppMessageBoxWindow.ShowAsync(
                "תאריכון כבר פועל.\nניתן למצוא אותו צמוד לשעון בשורת המשימות.",
                "תאריכון",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
        }

        /// <summary>פותח/סוגר את תצוגת שולחן העבודה לפי ההגדרה הנוכחית.</summary>
        private void ApplyOverlaySettings()
        {
            if (_shuttingDown)
            {
                return;
            }

            bool shouldShow = SettingsService.Current.OverlayEnabled;
            if (shouldShow && _overlayWindow is null)
            {
                _overlayWindow = new DesktopOverlayWindow(() => _mainWindow?.OpenSettings(SettingsWindow.DesktopTabIndex));
                _overlayWindow.Closed += (_, _) => _overlayWindow = null;
                _overlayWindow.Show();
            }
            else if (!shouldShow && _overlayWindow is not null)
            {
                _overlayWindow.Close();
                _overlayWindow = null;
            }
        }

        /// <summary>יציאה מסודרת מהתוכנה: עוצר שירותים, סוגר חלונות ומשחרר את נעילת המופע היחיד.</summary>
        public static void Shutdown()
        {
            if (Current is not App app || app._shuttingDown)
            {
                return;
            }

            app._shuttingDown = true;
            try
            {
                ZmanimNotificationService.Stop();
                NotificationSoundService.StopAllPlayback();
                app._overlayWindow?.Close();
                app._mainWindow?.Close();
            }
            catch (Exception ex)
            {
                ErrorLog.Write("Shutdown", ex);
            }
            finally
            {
                if (app._singleInstanceMutex is not null)
                {
                    app._singleInstanceMutex.ReleaseMutex();
                    app._singleInstanceMutex.Dispose();
                }

                app.Exit();
            }
        }
    }
}
