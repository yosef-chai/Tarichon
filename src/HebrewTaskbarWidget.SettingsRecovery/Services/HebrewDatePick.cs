using System;
using System.Collections.Generic;

namespace HebrewTaskbarWidget.Services
{
    /// <summary>
    /// בחירת תאריך עברי לפי יום, חודש ושנה. התאריך מותאם לשנה שנבחרה:
    /// אדר ב' בשנה פשוטה הוא אדר, ויום ל' בחודש חסר הוא כ"ט.
    /// </summary>
    public static class HebrewDatePick
    {
        // השנה הראשונה של HebrewCalendar נתמכת רק בחלקה, ולכן מתחילים מהשנה שאחריה
        public static int MinYear => HebrewDateFormatter.Calendar.GetYear(HebrewDateFormatter.Calendar.MinSupportedDateTime) + 1;

        public static int MaxYear => HebrewDateFormatter.Calendar.GetYear(HebrewDateFormatter.Calendar.MaxSupportedDateTime);

        /// <summary>חודשי השנה לפי הסדר מתשרי: 12, או 13 בשנה מעוברת.</summary>
        public static IReadOnlyList<HebrewMonth> Months(int year)
        {
            var months = new List<HebrewMonth>(13);
            for (HebrewMonth? month = HebrewMonth.Tishrei; month is { } m; month = HebrewCalendarMath.NextMonthInYear(year, m))
            {
                months.Add(m);
            }

            return months;
        }

        public static HebrewDate Resolve(int year, HebrewMonth month, int day)
        {
            year = Math.Clamp(year, MinYear, MaxYear);
            if (month == HebrewMonth.AdarII && !HebrewCalendarMath.IsLeapYear(year))
            {
                month = HebrewMonth.Adar;
            }

            return new HebrewDate(year, month, Math.Clamp(day, 1, HebrewCalendarMath.DaysInMonth(year, month)));
        }
    }
}
