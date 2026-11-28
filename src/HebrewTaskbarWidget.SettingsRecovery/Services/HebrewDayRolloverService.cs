using System;
using System.Collections.Generic;
using System.Linq;
using HebrewTaskbarWidget.Models;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>מתי התאריך העברי המוצג מתחלף: בחצות, בשקיעה או בצאת הכוכבים.
    /// משפיע רק על התצוגה, לא על חישוב הזמנים.</summary>
    public static class HebrewDayRolloverService
    {
        /// <summary>התאריך הלועזי שממנו מחשבים את העברי המוצג: מחר, אם כבר עבר זמן המעבר שנבחר.</summary>
        public static DateTime GetEffectiveHebrewDate(DateTime now, AppSettings settings, GeoLocation location)
        {
            DateTime today = now.Date;

            if (settings.HebrewDayChangeMode == HebrewDayChangeMode.Midnight)
            {
                return today;
            }

            IReadOnlyList<ZmanEntry> entries = ZmanimCalendar.Calculate(
                today, location,
                ZmanimOptions.FromSettings(SettingsService.Current));

            string relevantZmanName = settings.HebrewDayChangeMode == HebrewDayChangeMode.AtTzeitHakochavim
                ? ZmanimCalendar.NameTzeitHakochavim
                : ZmanimCalendar.NameShkia;

            ZmanEntry? relevantZman = entries.FirstOrDefault(z => z.Key == relevantZmanName);

            if (relevantZman?.Time is DateTime relevantTime && now >= relevantTime)
            {
                return today.AddDays(1);
            }

            return today;
        }
    }
}
