using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using HebrewTaskbarWidget.Models;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>ההגדרות כ-JSON ב-AppData, במופע יחיד שכל התוכנה עובדת מולו.
    /// כל שמירה מפעילה את <see cref="SettingsChanged"/>.</summary>
    public static class SettingsService
    {
        private static string SettingsDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "HebrewTaskbarWidget");

        // בבדיקות: לא משדרים לתהליכים אחרים (הוידג'ט האמיתי של המשתמש)
        private static bool _isolated;

        private static string SettingsFilePath => Path.Combine(SettingsDirectory, "settings.json");

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() },
        };

        public static AppSettings Current { get; private set; } = Load();

        /// <summary>מופעל בכל פעם ש-<see cref="Save"/> נקרא בהצלחה, וגם כשההגדרות נטענות מחדש מהדיסק (<see cref="ReloadFromDisk"/>).</summary>
        public static event EventHandler? SettingsChanged;

        private static AppSettings Load()
        {
            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    string json = File.ReadAllText(SettingsFilePath);
                    AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                    if (loaded is not null)
                    {
                        // מיגרציה: AutoRestartExplorerOnLaunch הישן עובר לתפריט, והשדה מתנקה כדי שלא יגבר עליו.
                        if (loaded.AutoRestartExplorerOnLaunch is bool legacyAutoRestart)
                        {
                            loaded.ExplorerAutoLaunchMode = legacyAutoRestart
                                ? ExplorerAutoLaunchMode.Automatic
                                : ExplorerAutoLaunchMode.AskEachTime;
                            loaded.AutoRestartExplorerOnLaunch = null;
                        }

                        // מיגרציה: השם הישן "צאת הכוכבים (8.5°)" ברשימות ובכללים, אחרת הם מפסיקים להתאים בשקט.
                        const string legacyTzeitName = "צאת הכוכבים (8.5°)";
                        if (loaded.VisibleZmanNames is not null)
                        {
                            for (int i = 0; i < loaded.VisibleZmanNames.Count; i++)
                            {
                                if (loaded.VisibleZmanNames[i] == legacyTzeitName)
                                {
                                    loaded.VisibleZmanNames[i] = ZmanimCalendar.NameTzeitHakochavim;
                                }
                            }
                        }

                        foreach (ZmanNotificationRule rule in loaded.ZmanNotificationRules)
                        {
                            if (rule.ZmanName == legacyTzeitName)
                            {
                                rule.ZmanName = ZmanimCalendar.NameTzeitHakochavim;
                            }
                        }

                        MigrateRemovedZmanMethods(loaded);
                        MigrateRabbeinuTam(loaded);
                        return loaded;
                    }
                }
            }
            catch
            {
                // קובץ הגדרות פגום/לא קריא - נופלים חזרה לברירות המחדל בשקט,
                // כדי שהאפליקציה תמשיך לעבוד גם אם קובץ ה-JSON נפגם.
            }

            return new AppSettings();
        }

        /// <summary>"זווית שמש" ו-"72 דקות זמניות" הוסרו: שיטה כללית עוברת לאור החיים,
        /// דריסה מתבטלת ושורה כפולה נמחקת.</summary>
        internal static void MigrateRemovedZmanMethods(AppSettings settings)
        {
            settings.DefaultZmanCalculationMethod = ZmanimMethods.Normalize(settings.DefaultZmanCalculationMethod);

            foreach (ZmanCustomization customization in settings.ZmanCustomizations ?? new())
            {
                if (customization.MethodOverride is ZmanCalculationMethod method && !ZmanimMethods.IsLuach(method))
                {
                    customization.MethodOverride = null;
                }
            }

            settings.ZmanDuplicateRows?.RemoveAll(row => !ZmanimMethods.IsLuach(row.Method));
        }

        /// <summary>רבינו תם קיבל הגדרה משלו: מי שהציג את צאת השבת ממשיך לראות גם אותו.</summary>
        internal static void MigrateRabbeinuTam(AppSettings settings)
        {
            if (!settings.RabbeinuTamSeparate && settings.VisibleZmanNames is { } names
                && names.Contains(ZmanimCalendar.NameTzeitShabbat) && !names.Contains(ZmanimCalendar.NameRabbeinuTam))
            {
                names.Add(ZmanimCalendar.NameRabbeinuTam);
            }

            settings.RabbeinuTamSeparate = true;
        }

        /// <summary>שומר את ההגדרות הנוכחיות לדיסק ומפעיל את אירוע השינוי.</summary>
        public static void Save(AppSettings settings)
        {
            settings.RabbeinuTamSeparate = true;
            Current = settings;

            try
            {
                Directory.CreateDirectory(SettingsDirectory);
                string json = JsonSerializer.Serialize(settings, JsonOptions);
                File.WriteAllText(SettingsFilePath, json);
            }
            catch
            {
                // כשל בשמירה (לדוגמה: הרשאות) - לא קריטי, ההגדרות עדיין בתוקף
                // בזיכרון עבור ריצה נוכחית זו.
            }

            SettingsChanged?.Invoke(null, EventArgs.Empty);

            if (_isolated)
            {
                return;
            }

            // כדי שהוידג'ט הרץ יחיל את השינוי מיד כשהשמירה באה מכלי ההגדרות העצמאי.
            CrossProcessSignal.BroadcastSettingsChanged();
        }

        /// <summary>נקרא כשתהליך אחר שמר הגדרות (ראו <see cref="CrossProcessSignal"/>).</summary>
        public static void ReloadFromDisk()
        {
            Current = Load();
            SettingsChanged?.Invoke(null, EventArgs.Empty);
        }

        /// <summary>מפנה את קובץ ההגדרות לתיקייה אחרת ומתחיל מברירות המחדל. לבדיקות בלבד.</summary>
        internal static void IsolateForTests(string directory)
        {
            SettingsDirectory = directory;
            _isolated = true;
            Current = Load();
        }

        public static Models.GeoLocation BuildLocation() => new()
        {
            Name = Current.LocationName,
            LatitudeDegrees = Current.Latitude,
            LongitudeDegrees = Current.Longitude,
            ElevationMeters = Current.ElevationMeters,
            TimeZoneId = Current.TimeZoneId,
        };
    }
}
