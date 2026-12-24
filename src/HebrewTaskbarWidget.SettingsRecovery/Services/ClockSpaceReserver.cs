using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>
    /// Windows 11: במקום להסתיר את השעון, מרחיבים אותו בתווים בלתי נראים בתבנית השעה הארוכה,
    /// והוידג'ט מוצג מעליו. שורת המשימות משתמשת בתבנית הזו רק כשהשניות מוצגות.
    /// </summary>
    public static class ClockSpaceReserver
    {
        /// <summary>Braille Pattern Blank: נראה כמו רווח ולא נחתך. משמש גם לזיהוי כפתור השעון.</summary>
        public const char Filler = '\u2800';

        private const string IntlKey = @"Control Panel\International";
        private const string AdvancedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        private const string StateKey = @"Software\Tarichon";
        private const string FormatBackup = "OriginalTimeFormat";
        private const string SecondsBackup = "OriginalShowSeconds";
        private const string SecondsValue = "ShowSecondsInSystemClock";
        private const int Missing = 2;
        private const int MaxFillers = 60;

        private static DateTime _nextAdjustUtc;
        private static int _count = 8;

        public static bool IsActive { get; private set; }

        /// <summary>מתאים את מספר התווים לרוחב הנדרש. רוחבים ב-DIP; clockWidth=0 אם עוד לא אותר.</summary>
        public static void Reserve(double widgetWidth, double clockWidth)
        {
            if (WindowsClockVisibilityService.KeyPathOverride is not null)
            {
                return; // בדיקות לא נוגעות בהגדרות האמיתיות
            }

            try
            {
                using RegistryKey intl = Registry.CurrentUser.CreateSubKey(IntlKey, writable: true);
                using RegistryKey advanced = Registry.CurrentUser.CreateSubKey(AdvancedKey, writable: true);
                using RegistryKey state = Registry.CurrentUser.CreateSubKey(StateKey, writable: true);

                string current = intl.GetValue("sTimeFormat") as string ?? "HH:mm:ss";
                string clean = Strip(current);

                // הגיבוי נשמר לפני השינוי, כך שגם אחרי קריסה יש דרך חזרה
                if (state.GetValue(FormatBackup) is null)
                {
                    state.SetValue(FormatBackup, clean);
                }

                if (state.GetValue(SecondsBackup) is null)
                {
                    state.SetValue(SecondsBackup, advanced.GetValue(SecondsValue) as int? ?? Missing, RegistryValueKind.DWord);
                }

                IsActive = true;

                if (advanced.GetValue(SecondsValue) as int? != 1)
                {
                    advanced.SetValue(SecondsValue, 1, RegistryValueKind.DWord);
                    Notify("TraySettings");
                }

                // Explorer מתעדכן באיחור: לא משנים שוב לפני שהספיק להגיב
                if (DateTime.UtcNow < _nextAdjustUtc)
                {
                    return;
                }

                if (clockWidth > 0 && clockWidth < widgetWidth)
                {
                    _count += Math.Max(1, (int)((widgetWidth - clockWidth) / 8));
                }
                else if (clockWidth > widgetWidth + 16)
                {
                    _count--;
                }

                _count = Math.Clamp(_count, 1, MaxFillers);
                string padded = clean + "'" + new string(Filler, _count) + "'";
                if (padded != current)
                {
                    intl.SetValue("sTimeFormat", padded);
                    Notify("intl");
                    _nextAdjustUtc = DateTime.UtcNow.AddSeconds(2);
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Write("ReserveClockSpace", ex);
            }
        }

        public static void Restore()
        {
            IsActive = false;
            if (WindowsClockVisibilityService.KeyPathOverride is not null)
            {
                return;
            }

            try
            {
                using RegistryKey? state = Registry.CurrentUser.OpenSubKey(StateKey, writable: true);
                if (state?.GetValue(FormatBackup) is not string original)
                {
                    return;
                }

                using RegistryKey intl = Registry.CurrentUser.CreateSubKey(IntlKey, writable: true);
                // אם המשתמש שינה את התבנית בעצמו בינתיים, לא דורסים אותה
                if ((intl.GetValue("sTimeFormat") as string)?.IndexOf(Filler) >= 0)
                {
                    intl.SetValue("sTimeFormat", original);
                }

                using RegistryKey advanced = Registry.CurrentUser.CreateSubKey(AdvancedKey, writable: true);
                if (state.GetValue(SecondsBackup) is int seconds)
                {
                    if (seconds == Missing)
                    {
                        advanced.DeleteValue(SecondsValue, throwOnMissingValue: false);
                    }
                    else
                    {
                        advanced.SetValue(SecondsValue, seconds, RegistryValueKind.DWord);
                    }
                }

                state.DeleteValue(FormatBackup, throwOnMissingValue: false);
                state.DeleteValue(SecondsBackup, throwOnMissingValue: false);
                Notify("intl");
                Notify("TraySettings");
            }
            catch (Exception ex)
            {
                ErrorLog.Write("RestoreClockSpace", ex);
            }
        }

        /// <summary>מסיר ריפוד קודם (גם כזה שהודבק ידנית).</summary>
        private static string Strip(string format)
        {
            string clean = format.Replace(Filler.ToString(), string.Empty);
            return clean != format && clean.EndsWith("''", StringComparison.Ordinal) ? clean[..^2] : clean;
        }

        private static void Notify(string area) =>
            SendNotifyMessage(new IntPtr(0xFFFF), 0x001A /* WM_SETTINGCHANGE */, IntPtr.Zero, area);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SendNotifyMessage(IntPtr hWnd, uint msg, IntPtr wParam, string lParam);
    }
}
