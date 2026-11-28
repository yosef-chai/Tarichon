using System;
using System.Globalization;
using HebrewTaskbarWidget.Models;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>מקור יחיד ל"עכשיו" ולפורמט השעה בכל התוכנה.
    /// בתאריך ושעה ידניים הזמן ממשיך לזרום מהעוגן, כמו שעון שכוונן ידנית.</summary>
    public static class AppTimeService
    {
        /// <summary>התרבות הנוכחית עם GregorianCalendar נעול: כשבאזור של Windows מוגדר לוח עברי,
        /// ToString מציג אחרת תאריך עברי גם בפורמט מותאם. מחושב בכל קריאה כדי לשקף שינוי הגדרות.</summary>
        public static CultureInfo GregorianDisplayCulture
        {
            get
            {
                var culture = (CultureInfo)CultureInfo.CurrentCulture.Clone();
                culture.DateTimeFormat.Calendar = new GregorianCalendar();
                return culture;
            }
        }

        /// <summary>"עכשיו" האפקטיבי - לפי שעון המחשב, או לפי התאריך/שעה הידניים אם הוגדרו.</summary>
        public static DateTime Now()
        {
            AppSettings settings = SettingsService.Current;

            if (settings.UseManualDateTime && settings.ManualDateTimeBaseTicks > 0 && settings.ManualDateTimeSetAtUtcTicks > 0)
            {
                var basis = new DateTime(settings.ManualDateTimeBaseTicks, DateTimeKind.Unspecified);
                var setAtUtc = new DateTime(settings.ManualDateTimeSetAtUtcTicks, DateTimeKind.Utc);
                TimeSpan elapsedSinceSet = DateTime.UtcNow - setAtUtc;
                return basis + elapsedSinceSet;
            }

            return DateTime.Now;
        }

        /// <summary>"היום" האפקטיבי (ללא רכיב שעה) - לפי אותו מקור כמו <see cref="Now"/>.</summary>
        public static DateTime Today() => Now().Date;

        /// <summary>מפרמט שעה לתצוגה בוידג'ט/שולחן העבודה - מכבד את הגדרות 12/24 שעות והצגת שניות.</summary>
        public static string FormatClockTime(DateTime time)
        {
            return FormatTime(time, includeSeconds: SettingsService.Current.ShowSecondsInTime);
        }

        /// <summary>מפרמט שעה לתצוגה בלוח הזמנים/בהתראות - מכבד 12/24 שעות, אך לעולם ללא שניות (לא רלוונטי לזמנים הלכתיים).</summary>
        public static string FormatZmanTime(DateTime time)
        {
            return FormatTime(time, includeSeconds: false);
        }

        private static string FormatTime(DateTime time, bool includeSeconds)
        {
            bool use12Hour = SettingsService.Current.Use12HourFormat;

            string pattern = use12Hour
                ? (includeSeconds ? "h:mm:ss tt" : "h:mm tt")
                : (includeSeconds ? "HH:mm:ss" : "HH:mm");

            string text = time.ToString(pattern, CultureInfo.InvariantCulture);

            // "1:05 PM" בתוך טקסט עברי מתהפך ל-"PM 1:05"; סימני LRM שומרים על הסדר
            return use12Hour ? $"‎{text}‎" : text;
        }
    }
}
