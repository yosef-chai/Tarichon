using System;
using System.Collections.Generic;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.UI;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>פלטת הצבעים של כל חלונות התוכנה.
    /// המפתחות זהים לאלה שב-Themes/SettingsTheme.xaml.</summary>
    public static class AppTheme
    {
        public const string DefaultDarkBackgroundHex = "#1B1C1F";

        /// <summary>מפתחות שכל פלטה חייבת להגדיר. משמש גם את הבדיקות.</summary>
        public static readonly IReadOnlyList<string> RequiredKeys = new[]
        {
            "WindowBackgroundBrush", "PrimaryForegroundBrush", "SecondaryForegroundBrush",
            "AccentForegroundBrush", "AccentFillBrush", "OnAccentForegroundBrush",
            "ControlBackgroundBrush", "ControlBorderBrush",
            "TabItemBackgroundBrush", "TabItemForegroundBrush", "TabItemSelectedBackgroundBrush", "TabItemSelectedForegroundBrush",
            "CheckBoxBoxBrush", "CheckBoxBorderBrush", "CheckMarkBrush",
            "CardBackgroundBrush", "CardBorderBrush", "CardHoverBrush",
            "SubtleFillBrush", "NavSelectedBrush", "FooterBackgroundBrush", "InfoBarBrush",
            "ScrollThumbBrush", "ScrollThumbHoverBrush", "ScrollTrackBrush",
            "FlyoutBackgroundBrush", "FlyoutBorderBrush", "DangerForegroundBrush",
        };

        /// <summary>מחזירה את הפלטה המלאה (מפתח → צבע hex). במצב כהה הרקע נגזר מ-darkBackgroundHex.</summary>
        public static IReadOnlyDictionary<string, string> GetPalette(bool dark, string? darkBackgroundHex = null)
        {
            if (!dark)
            {
                return new Dictionary<string, string>
                {
                    ["WindowBackgroundBrush"] = "#F3F3F3",
                    ["PrimaryForegroundBrush"] = "#1B1C1F",
                    ["SecondaryForegroundBrush"] = "#5B5D63",
                    ["AccentForegroundBrush"] = "#1A5FB4",
                    ["AccentFillBrush"] = "#1A5FB4",
                    ["OnAccentForegroundBrush"] = "#FFFFFF",
                    ["ControlBackgroundBrush"] = "#FFFFFF",
                    ["ControlBorderBrush"] = "#C6C6C9",
                    ["TabItemBackgroundBrush"] = "#E3E3E6",
                    ["TabItemForegroundBrush"] = "#3A3B40",
                    ["TabItemSelectedBackgroundBrush"] = "#FFFFFF",
                    ["TabItemSelectedForegroundBrush"] = "#1B1C1F",
                    ["CheckBoxBoxBrush"] = "#FFFFFF",
                    ["CheckBoxBorderBrush"] = "#8A8B90",
                    ["CheckMarkBrush"] = "#1A5FB4",
                    ["CardBackgroundBrush"] = "#FBFBFC",
                    ["CardBorderBrush"] = "#E3E3E6",
                    ["CardHoverBrush"] = "#F6F6F8",
                    ["SubtleFillBrush"] = "#E9E9EC",
                    ["NavSelectedBrush"] = "#E2E2E7",
                    ["FooterBackgroundBrush"] = "#EBEBEE",
                    ["InfoBarBrush"] = "#E7F0FB",
                    ["ScrollThumbBrush"] = "#8A8B90",
                    ["ScrollThumbHoverBrush"] = "#5B5D63",
                    ["ScrollTrackBrush"] = "#00000000",
                    ["FlyoutBackgroundBrush"] = "#F9F9FA",
                    ["FlyoutBorderBrush"] = "#D5D5D9",
                    ["DangerForegroundBrush"] = "#B3261E",
                };
            }

            string bg = IsValidColor(darkBackgroundHex) ? darkBackgroundHex! : DefaultDarkBackgroundHex;

            return new Dictionary<string, string>
            {
                ["WindowBackgroundBrush"] = bg,
                ["PrimaryForegroundBrush"] = "#F0F0F0",
                ["SecondaryForegroundBrush"] = "#B0B0B0",
                ["AccentForegroundBrush"] = "#9ECBFF",
                ["AccentFillBrush"] = "#2F6FC2",
                ["OnAccentForegroundBrush"] = "#FFFFFF",
                ["ControlBackgroundBrush"] = Lighten(bg, 0.08),
                ["ControlBorderBrush"] = "#4A4B50",
                ["TabItemBackgroundBrush"] = Lighten(bg, 0.12),
                ["TabItemForegroundBrush"] = "#E6E6E6",
                // תווית נבחרת: רקע בהיר וטקסט כהה, כדי שהניגודיות לא תלויה בצבע הרקע שנבחר.
                ["TabItemSelectedBackgroundBrush"] = "#F0F0F0",
                ["TabItemSelectedForegroundBrush"] = "#1B1C1F",
                ["CheckBoxBoxBrush"] = Lighten(bg, 0.08),
                ["CheckBoxBorderBrush"] = "#8A8B90",
                ["CheckMarkBrush"] = "#9ECBFF",
                ["CardBackgroundBrush"] = Lighten(bg, 0.05),
                ["CardBorderBrush"] = Lighten(bg, 0.13),
                ["CardHoverBrush"] = Lighten(bg, 0.08),
                ["SubtleFillBrush"] = Lighten(bg, 0.10),
                ["NavSelectedBrush"] = Lighten(bg, 0.14),
                ["FooterBackgroundBrush"] = Lighten(bg, 0.03),
                ["InfoBarBrush"] = "#1E3350",
                ["ScrollThumbBrush"] = "#6A6B70",
                ["ScrollThumbHoverBrush"] = "#9A9BA0",
                ["ScrollTrackBrush"] = "#00000000",
                // משטח צף (תפריט, לוח זמנים) בהיר מעט מהרקע, כמו שכבת flyout ב-Windows 11.
                ["FlyoutBackgroundBrush"] = Lighten(bg, 0.06),
                ["FlyoutBorderBrush"] = Lighten(bg, 0.18),
                ["DangerForegroundBrush"] = "#FF9C94",
            };
        }

        private const uint WM_SETTINGCHANGE = 0x001A;
        private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private static readonly List<Window> AttachedWindows = new();
        // מוחזק כל חיי התהליך: אחרת ה-GC אוסף את ה-delegate בזמן שה-subclass פעיל
        private static readonly SubclassProc SettingChangeProc = OnWindowMessage;
        private static bool _lastDark;

        /// <summary>מצב האפליקציות של Windows (הגדרות ← התאמה אישית ← צבעים). בלי ערך: בהיר.</summary>
        public static bool IsDark
        {
            get
            {
                try
                {
                    using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
                    return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
                }
                catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
                {
                    return false;
                }
            }
        }

        /// <summary>נשלח בחוט ה-UI כש-Windows עובר בין בהיר לכהה (לתפריטים ולמשטחים שאינם בתוך חלון).</summary>
        public static event Action? Changed;

        /// <summary>החלון עוקב אחרי מצב Windows מעכשיו ועד שייסגר (WM_SETTINGCHANGE "ImmersiveColorSet",
        /// הדרך הנתמכת באפליקציות שולחן עבודה).</summary>
        public static void Attach(Window window)
        {
            _lastDark = IsDark;
            Apply(window, _lastDark);
            AttachedWindows.Add(window);
            IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
            SetWindowSubclass(hwnd, SettingChangeProc, 0x7A5E, IntPtr.Zero);
            window.Closed += (_, _) =>
            {
                AttachedWindows.Remove(window);
                RemoveWindowSubclass(hwnd, SettingChangeProc, 0x7A5E);
            };
        }

        private static IntPtr OnWindowMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam, UIntPtr id, IntPtr data)
        {
            if (msg == WM_SETTINGCHANGE && lParam != IntPtr.Zero && Marshal.PtrToStringUni(lParam) == "ImmersiveColorSet")
            {
                // כל חלון מקבל את ההודעה; מטפלים פעם אחת, אחרי שההודעה עצמה הסתיימה
                App.UiQueue?.TryEnqueue(RefreshFromSystem);
            }

            return DefSubclassProc(hwnd, msg, wParam, lParam);
        }

        private static void RefreshFromSystem()
        {
            bool dark = IsDark;
            if (dark == _lastDark)
            {
                return;
            }

            _lastDark = dark;
            foreach (Window w in AttachedWindows.ToArray())
            {
                try
                {
                    Apply(w, dark);
                }
                catch (Exception ex)
                {
                    ErrorLog.Write("Theme", ex);
                }
            }

            Changed?.Invoke();
        }

        private delegate IntPtr SubclassProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam, UIntPtr id, IntPtr data);

        [DllImport("comctl32.dll")]
        private static extern bool SetWindowSubclass(IntPtr hwnd, SubclassProc proc, nuint id, IntPtr data);

        [DllImport("comctl32.dll")]
        private static extern bool RemoveWindowSubclass(IntPtr hwnd, SubclassProc proc, nuint id);

        [DllImport("comctl32.dll")]
        private static extern IntPtr DefSubclassProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

        /// <summary>הצבעים ב-ThemeDictionaries, ולכן RequestedTheme מחליף מיד גם את הפלטה וגם את פקדי WinUI.
        /// בניגודיות גבוהה מוחלפים בצבעי המערכת. ישירות רק בבדיקות; חלונות משתמשים ב-Attach.</summary>
        public static void Apply(Window window, bool dark)
        {
            if (window.Content is FrameworkElement root)
            {
                root.RequestedTheme = dark ? ElementTheme.Dark : ElementTheme.Light;
            }

            // כפתורי שורת הכותרת של המערכת (בחלונות שיש להם כזו) בהתאם
            if (AppWindowTitleBar.IsCustomizationSupported())
            {
                AppWindowTitleBar bar = window.AppWindow.TitleBar;
                bar.PreferredTheme = dark ? TitleBarTheme.Dark : TitleBarTheme.Light;
                IReadOnlyDictionary<string, string> p = GetPalette(dark);
                Color bg = ParseColor(p["WindowBackgroundBrush"]);
                Color fg = ParseColor(p["PrimaryForegroundBrush"]);
                Color hover = ParseColor(p["SubtleFillBrush"]);
                bar.BackgroundColor = bg;
                bar.InactiveBackgroundColor = bg;
                bar.ForegroundColor = fg;
                bar.ButtonBackgroundColor = bg;
                bar.ButtonInactiveBackgroundColor = bg;
                bar.ButtonForegroundColor = fg;
                bar.ButtonHoverBackgroundColor = hover;
                bar.ButtonHoverForegroundColor = fg;
                bar.ButtonPressedBackgroundColor = hover;
                bar.ButtonPressedForegroundColor = fg;
                bar.ButtonInactiveForegroundColor = ParseColor(p["SecondaryForegroundBrush"]);
            }
        }

        /// <summary>ממיר "#RRGGBB" או "#AARRGGBB" לצבע. זורק FormatException על קלט לא תקין.</summary>
        public static Color ParseColor(string hex)
        {
            string h = hex.Trim();
            if (h.StartsWith('#'))
            {
                h = h[1..];
            }

            if ((h.Length != 6 && h.Length != 8) || !uint.TryParse(h, System.Globalization.NumberStyles.HexNumber, null, out uint v))
            {
                throw new FormatException($"צבע לא תקין: {hex}");
            }

            return h.Length == 6
                ? Color.FromArgb(0xFF, (byte)(v >> 16), (byte)(v >> 8), (byte)v)
                : Color.FromArgb((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
        }

        /// <summary>מחזיר "#AARRGGBB", כמו ש-Color.ToString החזיר ב-WPF.</summary>
        public static string ToHex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

        /// <summary>מבהיר צבע לכיוון לבן ביחס amount (0-1). צבע לא תקין מוחזר כמו שהוא.</summary>
        public static string Lighten(string hex, double amount)
        {
            if (!IsValidColor(hex))
            {
                return hex;
            }

            Color c = ParseColor(hex);
            byte Adjust(byte channel) => (byte)Math.Clamp(Math.Round(channel + (255 - channel) * amount), 0, 255);
            return ToHex(Color.FromArgb(0xFF, Adjust(c.R), Adjust(c.G), Adjust(c.B)));
        }

        /// <summary>יחס ניגודיות לפי WCAG 2.x בין שני צבעים אטומים (1 עד 21).</summary>
        public static double ContrastRatio(string foregroundHex, string backgroundHex)
        {
            double l1 = RelativeLuminance(ParseColor(foregroundHex));
            double l2 = RelativeLuminance(ParseColor(backgroundHex));
            return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
        }

        private static double RelativeLuminance(Color c)
        {
            static double Channel(byte value)
            {
                double s = value / 255.0;
                return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
            }

            return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        }

        private static bool IsValidColor(string? hex)
        {
            if (string.IsNullOrWhiteSpace(hex))
            {
                return false;
            }

            try
            {
                ParseColor(hex!);
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }
}
