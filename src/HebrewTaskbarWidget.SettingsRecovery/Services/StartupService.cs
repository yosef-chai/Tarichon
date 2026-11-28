using System;
using Microsoft.Win32;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>הפעלה עם Windows דרך מפתח ה-Run של HKCU: בלי הרשאות מנהל, למשתמש הנוכחי בלבד.</summary>
    public static class StartupService
    {
        private const string DefaultRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "HebrewTaskbarWidget";
        private const string MainExecutableName = "HebrewTaskbarWidget.exe";

        /// <summary>מפתח חלופי לבדיקות, כדי שלא ייגעו בהפעלה האוטומטית האמיתית של המשתמש.</summary>
        internal static string? RunKeyPathOverride { get; set; }

        private static string RunKeyPath => RunKeyPathOverride ?? DefaultRunKeyPath;

        /// <summary>נוסף רק להפעלה האוטומטית, כדי לזהות עלייה עם Windows (ראו IsAutoStartLaunch).</summary>
        public const string AutoStartArgument = "--autostart";

        /// <summary>
        /// הוידג'ט הראשי - גם כשההגדרות נפתחות מכלי ההגדרות העצמאי (HebrewTaskbarWidgetSettings.exe),
        /// שיושב באותה תיקייה. אחרת כלי ההגדרות היה רושם את עצמו להפעלה במקום הוידג'ט.
        /// </summary>
        internal static string ExecutablePath
        {
            get
            {
                string main = System.IO.Path.Combine(AppContext.BaseDirectory, MainExecutableName);
                return System.IO.File.Exists(main)
                    ? main
                    : Environment.ProcessPath ?? System.Reflection.Assembly.GetExecutingAssembly().Location;
            }
        }

        public static bool IsEnabled()
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            object? value = key?.GetValue(ValueName);
            return value is string path && path.Contains(ExecutablePath, StringComparison.OrdinalIgnoreCase);
        }

        public static void SetEnabled(bool enabled)
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                                      ?? Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);

            if (key is null)
            {
                return;
            }

            if (enabled)
            {
                // מרכאות בשביל נתיבים עם רווחים.
                key.SetValue(ValueName, $"\"{ExecutablePath}\" {AutoStartArgument}", RegistryValueKind.String);
            }
            else
            {
                if (key.GetValue(ValueName) is not null)
                {
                    key.DeleteValue(ValueName, throwOnMissingValue: false);
                }
            }
        }

        /// <summary>האם התהליך הנוכחי עלה עם דגל ה"הפעלה אוטומטית" (כלומר: כחלק מעליית Windows עצמה, לא הפעלה ידנית).</summary>
        public static bool IsAutoStartLaunch()
        {
            foreach (string arg in Environment.GetCommandLineArgs())
            {
                if (string.Equals(arg, AutoStartArgument, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
