using System;
using Microsoft.Win32;
using HebrewTaskbarWidget.Interop;
using HebrewTaskbarWidget.Models;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>איך מסתירים את השעון של Windows בגרסה הזו.</summary>
    public enum WindowsClockMode
    {
        /// <summary>לשעון יש חלון משלו (Windows 10, או שורת משימות חלופית): ShowWindow ומדיניות HideClock.</summary>
        Legacy,

        /// <summary>המתג "הצג שעה ותאריך במגש המערכת" של Windows 11. חל מיד, בלי רווח ובלי הפעלה מחדש.</summary>
        Native,

        /// <summary>Windows 11 ישן: אין חלון לשעון ואין מתג.</summary>
        Unsupported,
    }

    /// <summary>מסתיר את השעון של Windows ומחזיר אותו. רק תהליך הוידג'ט מסתיר; בכל כשל השעון נשאר גלוי.</summary>
    public static class WindowsClockVisibilityService
    {
        private const string PolicyKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";
        private const string PolicyValueName = "HideClock";

        private const string DefaultAdvancedKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        private const string ShowClockValueName = "ShowSystrayDateTimeValueName";

        // גם המתקין קורא את הרישום הזה בהסרה (Tarichon-Setup.iss).
        private const string DefaultStateKeyPath = @"Software\Tarichon";
        private const string OriginalValueName = "OriginalShowSystrayDateTime";
        private const int OriginalWasMissing = 2;
        private const string PolicyExplorerStartValueName = "PolicyClearedExplorerStart";

        private static readonly object Gate = new();

        /// <summary>מפתח חלופי לבדיקות, כדי שלא ייגעו בשעון האמיתי של המשתמש.</summary>
        internal static string? KeyPathOverride { get; set; }

        private static string AdvancedKeyPath => KeyPathOverride is { } root ? root + @"\Advanced" : DefaultAdvancedKeyPath;

        private static string StateKeyPath => KeyPathOverride is { } root ? root + @"\State" : DefaultStateKeyPath;

        /// <summary>לא נשמר: בעליית המחשב שורת המשימות עלולה עוד לא להיות קיימת.</summary>
        public static WindowsClockMode GetMode()
        {
            int build = Environment.OSVersion.Version.Build;
            bool hasClockWindow = TaskbarClockLocator.TryLocateClockWindow(out _);
            return ResolveMode(build, build == 22621 ? ReadUpdateBuildRevision() : 0, hasClockWindow);
        }

        /// <summary>המתג נוסף ב-22621.2361 (סוף 2023) וקיים בכל ה-build-ים שאחריו.</summary>
        internal static WindowsClockMode ResolveMode(int build, int revision, bool hasClockWindow)
        {
            if (build < 22000 || hasClockWindow)
            {
                return WindowsClockMode.Legacy;
            }

            return build > 22621 || (build == 22621 && revision >= 2361)
                ? WindowsClockMode.Native
                : WindowsClockMode.Unsupported;
        }

        /// <summary>בטוח לקריאה חוזרת מטיימר: כותב ופונה ל-Explorer רק כשהמצב שונה.</summary>
        public static void Apply(bool hidden)
        {
            WindowsClockMode mode = GetMode();
            if (mode == WindowsClockMode.Legacy && KeyPathOverride is null)
            {
                ApplyLegacyVisibility(hidden);
            }

            if (mode == WindowsClockMode.Native && hidden)
            {
                HideNative();
            }
            else
            {
                RestoreNative();
                if (mode == WindowsClockMode.Native)
                {
                    RestartExplorerIfPolicyStillLoaded();
                }
            }
        }

        /// <summary>
        /// גרסאות קודמות כתבו HideClock גם ב-Windows 11, ושם המתג המובנה מחליף אותו. המדיניות נקראת רק
        /// בעליית Explorer: גם אחרי מחיקתה השעון נשאר מוסתר (והמתג של Windows נעול) עד שהוא עולה מחדש.
        /// לכן נרשם זמן העלייה, וכשמחזירים את השעון באותו Explorer מפעילים אותו מחדש.
        /// </summary>
        public static void ClearLegacyPolicyOnNative()
        {
            if (KeyPathOverride is not null || !IsPolicyValueSet() || GetMode() != WindowsClockMode.Native)
            {
                return;
            }

            SetPolicyValue(false);
            if (IsPolicyValueSet() || TryGetExplorerStartTimeUtc() is not DateTime start)
            {
                return;
            }

            try
            {
                using RegistryKey state = Registry.CurrentUser.CreateSubKey(StateKeyPath, writable: true);
                state.SetValue(PolicyExplorerStartValueName, start.Ticks, RegistryValueKind.QWord);
            }
            catch (Exception ex)
            {
                ErrorLog.Write("HideClockPolicy", ex);
            }
        }

        private static void RestartExplorerIfPolicyStillLoaded()
        {
            if (KeyPathOverride is not null)
            {
                return;
            }

            try
            {
                using RegistryKey? state = Registry.CurrentUser.OpenSubKey(StateKeyPath, writable: true);
                if (state?.GetValue(PolicyExplorerStartValueName) is not long ticks)
                {
                    return;
                }

                state.DeleteValue(PolicyExplorerStartValueName, throwOnMissingValue: false);
                if (TryGetExplorerStartTimeUtc() is DateTime start && IsSameStart(start, new DateTime(ticks, DateTimeKind.Utc)))
                {
                    RestartExplorer();
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Write("HideClockPolicy", ex);
            }
        }

        /// <summary>סבילות של שנייה, כמו ב-NeedsExplorerRestart.</summary>
        internal static bool IsSameStart(DateTime a, DateTime b) => Math.Abs((a - b).TotalSeconds) < 1;

        /// <summary>מחזיר את השעון, לשימוש ביציאה ובקריסה: לא זורק.</summary>
        public static void RestoreNow()
        {
            try
            {
                Apply(false);
                ClockSpaceReserver.Restore();
            }
            catch (Exception ex)
            {
                ErrorLog.Write("RestoreWindowsClock", ex);
            }
        }

        /// <summary>הערך המקורי נרשם לפני ההסתרה, כך שגם נפילה באמצע משאירה דרך חזרה.</summary>
        internal static bool HideNative()
        {
            try
            {
                lock (Gate)
                {
                    using RegistryKey? advanced = Registry.CurrentUser.OpenSubKey(AdvancedKeyPath, writable: true);
                    if (advanced is null)
                    {
                        return false;
                    }

                    using RegistryKey state = Registry.CurrentUser.CreateSubKey(StateKeyPath, writable: true);
                    int? current = ReadShowClock(advanced);
                    if (current == 0 && state.GetValue(OriginalValueName) is int)
                    {
                        return true;
                    }

                    state.SetValue(OriginalValueName, current ?? OriginalWasMissing, RegistryValueKind.DWord);
                    if (current != 0)
                    {
                        advanced.SetValue(ShowClockValueName, 0, RegistryValueKind.DWord);
                    }

                    return true;
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Write("HideWindowsClock", ex);
                return false;
            }
        }

        /// <summary>מחזיר רק מה שהתוכנה שינתה: מי שהסתיר את השעון בעצמו לפני כן יישאר בלעדיו.</summary>
        internal static bool RestoreNative()
        {
            try
            {
                lock (Gate)
                {
                    using RegistryKey? state = Registry.CurrentUser.OpenSubKey(StateKeyPath, writable: true);
                    if (state?.GetValue(OriginalValueName) is not int original)
                    {
                        return true;
                    }

                    using RegistryKey? advanced = Registry.CurrentUser.OpenSubKey(AdvancedKeyPath, writable: true);
                    if (advanced is null)
                    {
                        return false;
                    }

                    // אם השעון כבר גלוי, המשתמש הדליק אותו ב-Windows ואין מה להחזיר.
                    if (ReadShowClock(advanced) == 0)
                    {
                        if (original is 0 or 1)
                        {
                            advanced.SetValue(ShowClockValueName, original, RegistryValueKind.DWord);
                        }
                        else
                        {
                            advanced.DeleteValue(ShowClockValueName, throwOnMissingValue: false);
                        }
                    }

                    state.DeleteValue(OriginalValueName, throwOnMissingValue: false);
                    return true;
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Write("RestoreWindowsClock", ex);
                return false;
            }
        }

        /// <summary>האם התוכנה הסתירה את השעון ומאז הוא הודלק מבחוץ (למשל במסך ההגדרות של Windows).</summary>
        internal static bool IsReenabledExternally()
        {
            try
            {
                lock (Gate)
                {
                    using RegistryKey? state = Registry.CurrentUser.OpenSubKey(StateKeyPath, writable: false);
                    using RegistryKey? advanced = Registry.CurrentUser.OpenSubKey(AdvancedKeyPath, writable: false);
                    return state?.GetValue(OriginalValueName) is int && advanced is not null && ReadShowClock(advanced) != 0;
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Write("ReadWindowsClock", ex);
                return false;
            }
        }

        /// <summary>null = חסר או מסוג לא צפוי, ואז Windows מציג את השעון. כל מספר אחר מ-0 = מוצג.</summary>
        private static int? ReadShowClock(RegistryKey advanced) =>
            advanced.GetValue(ShowClockValueName) is int value ? (value == 0 ? 0 : 1) : null;

        private static int ReadUpdateBuildRevision()
        {
            try
            {
                using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                return key?.GetValue("UBR") is int revision ? revision : 0;
            }
            catch (Exception ex)
            {
                ErrorLog.Write("ReadWindowsRevision", ex);
                return 0;
            }
        }

        // --- Legacy ---

        /// <summary>קורא את ערך המדיניות מה-Registry (לא בהכרח משקף את המצב הנראה בפועל).</summary>
        public static bool IsPolicyValueSet()
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PolicyKeyPath, writable: false);
            return key?.GetValue(PolicyValueName) is int value && value == 1;
        }

        /// <summary>רק ערך המדיניות, בלי אפקט מיידי.</summary>
        public static void SetPolicyValue(bool hidden)
        {
            if (KeyPathOverride is not null)
            {
                return;
            }

            try
            {
                if (hidden)
                {
                    using RegistryKey key = Registry.CurrentUser.CreateSubKey(PolicyKeyPath, writable: true);
                    key.SetValue(PolicyValueName, 1, RegistryValueKind.DWord);
                }
                else if (IsPolicyValueSet())
                {
                    using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PolicyKeyPath, writable: true);
                    key?.DeleteValue(PolicyValueName, throwOnMissingValue: false);
                }
            }
            catch (Exception ex)
            {
                // משתמש רגיל לא תמיד רשאי לכתוב במפתח המדיניות
                ErrorLog.Write("HideClockPolicy", ex);
            }
        }

        private static void ApplyLegacyVisibility(bool hidden)
        {
            if (!TaskbarClockLocator.TryLocateClockWindow(out IntPtr clockWnd))
            {
                return;
            }

            // פונים ל-Explorer רק כשהמצב שונה ובלי להמתין לו, כי ShowWindow רגיל חוסם כשהוא עסוק.
            if (NativeMethods.IsWindowVisible(clockWnd) == !hidden)
            {
                return;
            }

            NativeMethods.ShowWindowAsync(clockWnd, hidden ? NativeMethods.SW_HIDE : NativeMethods.SW_SHOW);
        }

        /// <summary>גורם להבהוב של שולחן העבודה, ולכן רק לבקשה מפורשת ולא אוטומטית.</summary>
        public static void RestartExplorer()
        {
            try
            {
                foreach (System.Diagnostics.Process process in System.Diagnostics.Process.GetProcessesByName("explorer"))
                {
                    process.Kill();
                }

                System.Threading.Thread.Sleep(400);

                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                // Windows בדרך כלל מפעיל את explorer.exe מחדש בעצמו
                ErrorLog.Write("RestartExplorer", ex);
            }
        }

        /// <summary>מדיניות ועוד הפעלה מחדש: רק כך Explorer של Windows 10 לא מקצה רווח לשעון.</summary>
        public static void ApplyFullEffectWithRestart(bool hidden)
        {
            SetPolicyValue(hidden);
            RestartExplorer();
            RecordCurrentExplorerStartTime();
        }

        /// <summary>אם explorer.exe עלה מחדש מאז LastKnownExplorerStartTimeUtc, הוא כבר קרא את HideClock
        /// ואין צורך בהפעלה מחדש נוספת.</summary>
        public static bool NeedsExplorerRestart()
        {
            DateTime? currentStartTimeUtc = TryGetExplorerStartTimeUtc();
            if (currentStartTimeUtc is null)
            {
                // זמן העלייה לא נקרא: מניחים שצריך, כדי לא לפספס
                return true;
            }

            DateTime? lastKnown = SettingsService.Current.LastKnownExplorerStartTimeUtc;

            // סבילות של שנייה, בגלל עיגול בשמירה
            return lastKnown is null || currentStartTimeUtc.Value > lastKnown.Value.AddSeconds(1);
        }

        /// <summary>שומר בהגדרות את זמן העלייה הנוכחי של explorer.exe.</summary>
        public static void RecordCurrentExplorerStartTime()
        {
            DateTime? currentStartTimeUtc = TryGetExplorerStartTimeUtc();
            if (currentStartTimeUtc is null)
            {
                return;
            }

            try
            {
                AppSettings settings = SettingsService.Current;
                if (settings.LastKnownExplorerStartTimeUtc == currentStartTimeUtc)
                {
                    return;
                }

                settings.LastKnownExplorerStartTimeUtc = currentStartTimeUtc;
                SettingsService.Save(settings);
            }
            catch (Exception ex)
            {
                ErrorLog.Write("RecordExplorerStart", ex);
            }
        }

        private static DateTime? TryGetExplorerStartTimeUtc()
        {
            try
            {
                System.Diagnostics.Process[] processes = System.Diagnostics.Process.GetProcessesByName("explorer");
                if (processes.Length == 0)
                {
                    return null;
                }

                try
                {
                    return processes[0].StartTime.ToUniversalTime();
                }
                finally
                {
                    foreach (System.Diagnostics.Process process in processes)
                    {
                        process.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Write("ExplorerStartTime", ex);
                return null;
            }
        }
    }
}
