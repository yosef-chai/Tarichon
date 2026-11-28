using System.Reflection;
using Microsoft.UI.Xaml;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>"אודות" ו"מה חדש", משותפים לוידג'ט, לתצוגת שולחן העבודה ולהגדרות.</summary>
    public static class AboutDialogHelper
    {
        public static Task ShowAsync(Window? owner)
        {
            string version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.9.0";

            return AppMessageBoxWindow.ShowAsync(
                $"תאריכון - וידג'ט תאריך עברי לשורת המשימות\nגרסה {version}\n" +
                "פותח ע\"י ישראל אמיתי ו-א.מ.\n\n" +
                "מציג את התאריך העברי, היום בשבוע ופרשת השבוע, צמוד לשעון המערכת.\n\n" +
                "נתוני פרשת השבוע: Hebcal.com (רישיון CC BY 4.0)\n" +
                "חישוב זמנים (KosherJava): Yitzchok/Zmanim, מאת אליהו הרשפלד (רישיון LGPL 2.1)\n\n" +
                $"מקור התוכנה: {UpdateService.RepositoryUrl}",
                "אודות",
                MessageBoxButton.OK,
                MessageBoxImage.Information,
                owner);
        }

        /// <summary>"מה חדש בגרסה" של העדכון הזמין; לא מציג כלום אם אין עדכון או הערות שחרור.</summary>
        public static Task ShowWhatsNewAsync(Window? owner)
        {
            UpdateInfo? available = UpdateService.AvailableUpdate;
            if (available is null || string.IsNullOrWhiteSpace(available.ReleaseNotes))
            {
                return Task.CompletedTask;
            }

            return AppMessageBoxWindow.ShowAsync(
                available.ReleaseNotes,
                $"מה חדש בגרסה {available.Version}",
                MessageBoxButton.OK,
                MessageBoxImage.Information,
                owner,
                largeScrollable: true);
        }
    }
}
