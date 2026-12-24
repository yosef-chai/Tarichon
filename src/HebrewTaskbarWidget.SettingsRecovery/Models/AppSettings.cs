using System;
using System.Collections.Generic;
using System.Linq;

namespace HebrewTaskbarWidget.Models
{
    /// <summary>צד ההצמדה של הוידג'ט ביחס לתצוגת התאריך/שעה המקורית של Windows, וכן צד המרחק המותאם אישית מקצה שורת המשימות.</summary>
    public enum WidgetAttachSide
    {
        /// <summary>ברירת המחדל: הוידג'ט מוצמד מימין לתצוגת התאריך/שעה המקורית (או ממוקם ביחס לקצה הימני, במצב מרחק מותאם אישית).</summary>
        Right,
        Left,
    }

    /// <summary>
    /// היכן ממקמים את הוידג'ט ביחס לשורת המשימות/מגש המערכת.
    /// </summary>
    public enum WidgetPositionMode
    {
        /// <summary>ברירת המחדל: צמוד לכפתור "^" במגש וזז איתו, כי המיקום נבדק כל חצי שנייה.</summary>
        ChevronAttached,

        /// <summary>מרחק קבוע (בפיקסלים) מקצה שורת המשימות (ימין/שמאל), בתוך גובה שורת המשימות עצמה - ללא תלות במיקום הכפתור/השעון.</summary>
        CustomEdgeOffset,

        /// <summary>מיקום חופשי לגמרי, שנקבע ע"י המשתמש בגרירה (Ctrl + גרירת עכבר). נשמר כקואורדינטות מסך מוחלטות.</summary>
        FreeDrag,
    }

    /// <summary>מיקום חלק "חג ומועד" בתוך הוידג'ט.</summary>
    public enum HolidayPanelPosition
    {
        /// <summary>בצד הימני ביותר של הוידג'ט.</summary>
        FarRight,

        /// <summary>בצד השמאלי ביותר של הוידג'ט.</summary>
        FarLeft,

        /// <summary>בין התאריך העברי ללועזי (אם השעון הלועזי אינו מוצג, מתנהג כמו הצמדה לתאריך העברי מהצד שבו היה אמור להיות הלועזי).</summary>
        BetweenHebrewAndGregorian,
    }

    /// <summary>מיקום תצוגת המידע החופשית מעל שולחן העבודה (חלק 3).</summary>
    public enum OverlayPosition
    {
        Center,
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight,
        Custom,
    }

    /// <summary>מיקום ההודעה הצפה. AboveWidget עוקב אחרי מיקום הוידג'ט בפועל;
    /// השאר קבועים ביחס למסך, כמו OverlayPosition.</summary>
    public enum ToastPositionMode
    {
        AboveWidget,
        Center,
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight,
        Custom,
    }

    /// <summary>מתי "היום" מבחינת התאריך העברי המוצג מתקדם ליום הבא (ראו Services/HebrewDayRolloverService).</summary>
    public enum HebrewDayChangeMode
    {
        /// <summary>ברירת המחדל: בחצות הלילה (00:00), כמו התאריך הלועזי הרגיל.</summary>
        Midnight,

        /// <summary>עם שקיעת החמה של אותו יום.</summary>
        AtSunset,

        /// <summary>עם צאת הכוכבים של אותו יום (ברירת המחדל המבוססת-מעלות, או הערך שהוגדר בהגדרות - ראו AppSettings.TzeitHakochavimMinutesAfterSunset).</summary>
        AtTzeitHakochavim,
    }

    /// <summary>תצוגת לוח השנה בלוח הזמנים. Both: רשת לועזית ומתחת לכל יום היום העברי.</summary>
    public enum CalendarDisplayMode
    {
        Both,
        Hebrew,
        Gregorian,
    }

    /// <summary>איך לוח הזמנים (ZmanimPopup) ממוקם אופקית ביחס לוידג'ט כשהוא נפתח.</summary>
    public enum ZmanimPopupAlignment
    {
        /// <summary>ממורכז מעל הוידג'ט, ומיושר לקצה כשהוידג'ט צמוד לקצה מסך.</summary>
        Auto,

        /// <summary>ממורכז מעל הוידג'ט - תמיד, ללא תלות במיקום הוידג'ט.</summary>
        Center,

        /// <summary>קצה ימין של הלוח מיושר בקו אחד עם קצה ימין של הוידג'ט.</summary>
        RightEdge,

        /// <summary>קצה שמאל של הלוח מיושר בקו אחד עם קצה שמאל של הוידג'ט.</summary>
        LeftEdge,
    }

    /// <summary>גופן, גודל וצבע לפריט בודד בתצוגת שולחן העבודה.
    /// כש-UseCustomStyle כבוי, הפריט משתמש בהגדרות המשותפות של התצוגה.</summary>
    public sealed class OverlayItemStyle
    {
        public bool UseCustomStyle { get; set; } = false;
        public string FontFamilyName { get; set; } = "Segoe UI";
        public double FontSize { get; set; } = 26.0;
        public string ColorHex { get; set; } = "#FFFFFF";
    }

    /// <summary>הפעלה מחדש של Explorer בעליית התוכנה, כשההסתרה וצמצום הרווח פעילים.
    /// בכל המצבים לא מפעילים מחדש אם NeedsExplorerRestart אומר שאין צורך.</summary>
    public enum ExplorerAutoLaunchMode
    {
        /// <summary>ברירת המחדל: כשנדרשת הפעלה מחדש, שואלים אישור מהמשתמש בכל פעם.</summary>
        AskEachTime,

        /// <summary>לעולם לא לשאול ולא להפעיל מחדש אוטומטית - המשתמש יכול תמיד להפעיל ידנית (ראו המתג הצמוד בפאנל ההגדרות).</summary>
        Never,

        /// <summary>הפעלה מחדש אוטומטית לגמרי, בלי לשאול.</summary>
        Automatic,
    }

    /// <summary>מקור הצליל הכללי להתראות (ראו AppSettings.NotificationSoundSource).</summary>
    public enum NotificationSoundSourceMode
    {
        /// <summary>ברירת המחדל: צליל קבוע אחד מתוך רשימה סגורה (מזוהה, לא תלוי בערכת השמע של Windows).</summary>
        Fixed,

        /// <summary>הכרזה קולית חכמה, מורכבת מכמה קבצי שמע קצרים המושמעים ברצף (שם הזמן + משך הזמן במילים) - ראו Services/VoiceAnnouncementService.</summary>
        Voice,

        /// <summary>קובץ שמע יחיד שנבחר ע"י המשתמש מהמחשב (עיון בתיקיה).</summary>
        CustomFile,
    }

    /// <summary>התראה לזמן בודד ברשימה הראשית בלשונית "התראות".</summary>
    public sealed class ZmanNotificationRule
    {
        public string ZmanName { get; set; } = string.Empty;
        public bool Enabled { get; set; } = false;
        public int MinutesBefore { get; set; } = 10;

        /// <summary>נתיב לקובץ צליל מיוחד לזמן הזה בלבד (עיון בתיקיה) - גובר על ההגדרה הכללית. null/ריק = לא הוגדר קובץ מיוחד.</summary>
        public string? SoundOverridePath { get; set; }

        /// <summary>צליל קבוע מיוחד לזמן הזה בלבד (מזהה פנימי, כמו NotificationFixedSoundName) - רלוונטי רק כאשר SoundOverridePath ריק. null = אין צליל מיוחד, משתמשים בהגדרה הכללית.</summary>
        public string? SoundOverrideFixedName { get; set; }

        /// <summary>true = הזמן הזה תמיד ישתמש בהכרזה קולית (עם ערכת הקול הכללית, NotificationVoiceKitFolderName), ללא תלות במקור הצליל הכללי שנבחר - גובר על SoundOverridePath/SoundOverrideFixedName אם שניהם ריקים. false (ברירת המחדל) = לא נבחרה הכרזה קולית מיוחדת לזמן הזה.</summary>
        public bool SoundOverrideUseVoice { get; set; } = false;
    }

    /// <summary>שם מותאם ו/או שיטת חישוב לזמן בודד. BaseZmanName הוא השם הקנוני
    /// ושאר הקוד מתייחס אליו; CustomName משמש רק לתצוגה.</summary>
    public sealed class ZmanCustomization
    {
        public string BaseZmanName { get; set; } = string.Empty;

        /// <summary>null = השם הקנוני הרגיל (ללא התאמה אישית).</summary>
        public string? CustomName { get; set; }

        /// <summary>null = משתמש בשיטה הכללית (AppSettings.DefaultZmanCalculationMethod). לא רלוונטי ל"הדלקת נרות" (אין לו שיטת חישוב בכלל).</summary>
        public ZmanCalculationMethod? MethodOverride { get; set; }
    }

    /// <summary>אותו זמן בסיסי פעם נוספת בשיטת חישוב אחרת, עם שם משלו.
    /// Id הוא המפתח היציב, כדי ששינוי שם לא ישבור כללי התראה ונראות.</summary>
    public sealed class ZmanDuplicateRow
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string BaseZmanName { get; set; } = string.Empty;
        public string CustomName { get; set; } = string.Empty;
        public ZmanCalculationMethod Method { get; set; }
    }

    /// <summary>כמה התראות על אותו זמן (למשל 40, 30 ו-5 דקות לפני), כל אחת עם הגדרות משלה.</summary>
    public sealed class AdvancedNotificationRule
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string ZmanName { get; set; } = string.Empty;
        public int MinutesBefore { get; set; } = 10;
        public bool Enabled { get; set; } = true;
        public bool ShowPopup { get; set; } = true;

        /// <summary>כמה שניות ההודעה הצפה של ההתראה הזו תוצג לפני שהיא נעלמת אוטומטית.</summary>
        public double ToastDurationSeconds { get; set; } = 15.0;

        public bool PlaySound { get; set; } = false;

        /// <summary>מקור הצליל להתראה הזו - הקראה קולית / צליל קבוע / קובץ מהמחשב.</summary>
        public NotificationSoundSourceMode SoundSource { get; set; } = NotificationSoundSourceMode.Voice;

        /// <summary>נתיב לקובץ צליל שנבחר מהמחשב - רלוונטי רק כאשר SoundSource = CustomFile.</summary>
        public string? SoundPath { get; set; }
        public string FixedSoundName { get; set; } = "Asterisk";

        /// <summary>שם תיקיית ערכת הקול הנבחרת - רלוונטי רק כאשר SoundSource = Voice.</summary>
        public string? VoiceKitFolderName { get; set; }
    }

    /// <summary>
    /// שיטת חישוב הזמנים: לוח אור החיים או לוח עתים לבינה, כל זמן לפי ההגדרה
    /// של אותו לוח - ראו Services/ZmanimMethods.cs. אף אחת מהן אינה פסק הלכה.
    /// </summary>
    public enum ZmanCalculationMethod
    {
        /// <summary>
        /// שיטה ישנה (זווית שמש 16.1°/8.5°) שהוסרה. נשארה רק כדי שהגדרות
        /// ישנות ייקראו, ומחושבת כמו <see cref="OrHaChaim"/>.
        /// </summary>
        Gra,

        /// <summary>
        /// שיטה ישנה (72 דקות זמניות) שהוסרה. נשארה רק כדי שהגדרות ישנות
        /// ייקראו, ומחושבת כמו <see cref="OrHaChaim"/>.
        /// </summary>
        Mga72Zmaniyos,

        /// <summary>לוח אור החיים: בלי מעלות, הכל בשעות זמניות מהנץ עד השקיעה מהגובה.
        /// עלות השחר 72 דקות זמניות, צאת הכוכבים 13.5, רבנו תם 72.</summary>
        OrHaChaim,

        /// <summary>לוח עתים לבינה: עלות השחר ויום המג"א 90 דקות במעלות (72 בחו"ל), שעות זמניות מהמישור,
        /// צאת הכוכבים 18 דקות במעלות, צאת שבת 8.5°, שקיעה והדלקת נרות לפי עיר.</summary>
        ItimLeBina,
    }

    /// <summary>
    /// כלל ההגדרות הניתנות לשמירה של האפליקציה - נשמר כ-JSON תחת
    /// %AppData%\HebrewTaskbarWidget\settings.json ונטען מחדש עם עליית התוכנה.
    /// </summary>
    public sealed class AppSettings
    {
        // --- הוידג'ט בשורת המשימות ---
        /// <summary>כשכבוי רק התצוגה מוסתרת; ההתראות ממשיכות לפעול.</summary>
        public bool ShowWidget { get; set; } = true;
        public WidgetPositionMode PositionMode { get; set; } = WidgetPositionMode.ChevronAttached;
        /// <summary>איך לוח הזמנים ממוקם אופקית ביחס לוידג'ט כשהוא נפתח (מיקום וזמנים, לשונית "כללי").</summary>
        public ZmanimPopupAlignment ZmanimPopupAlignment { get; set; } = ZmanimPopupAlignment.Auto;
        /// <summary>בלוח הזמנים: לוח השנה מעל זמני היום, ונפתח בכפתור החץ (בכל פתיחה מתחיל סגור).
        /// כבוי: זמני היום מעל לוח השנה, והחץ מכווץ אותם (ZmanimPopupZmanimExpanded).</summary>
        public bool ZmanimPopupCalendarOnTop { get; set; } = false;

        // --- מצב "מרחק מותאם אישית מקצה שורת המשימות" (WidgetPositionMode.CustomEdgeOffset) ---
        public WidgetAttachSide CustomOffsetSide { get; set; } = WidgetAttachSide.Left;
        public double CustomOffsetPixels { get; set; } = 250.0;

        /// <summary>נועל את מיקום הוידג'ט בשורת המשימות - מונע גרירה (Ctrl + גרירת עכבר) כשמסומן. כבוי כברירת מחדל.</summary>
        public bool LockWidgetPosition { get; set; } = false;

        /// <summary>נועל את מיקום תצוגת שולחן העבודה החופשית - מונע גרירה (Ctrl + גרירת עכבר) כשמסומן. כבוי כברירת מחדל.</summary>
        public bool LockOverlayPosition { get; set; } = false;

        // --- מצב "מיקום חופשי" שנקבע ע"י גרירה עם Ctrl (WidgetPositionMode.FreeDrag) ---
        // נשמר כ-null עד שהמשתמש גורר בפועל בפעם הראשונה.
        public double? FreeDragLeft { get; set; }
        public double? FreeDragTop { get; set; }

        /// <summary>ShowTopLine/ShowBottomLine/SwapLineOrder: אין להם UI, נשארו לתאימות לאחור.</summary>
        public bool ShowTopLine { get; set; } = true;
        public bool ShowBottomLine { get; set; } = true;
        public bool SwapLineOrder { get; set; } = false;
        public bool UseCustomFont { get; set; } = false;
        public string? FontFamilyName { get; set; }
        public double FontSize { get; set; } = 12.0;
        public bool UseCustomTextColor { get; set; } = false;
        public string CustomTextColorHex { get; set; } = "#FFFFFF";

        // --- הפעלה אוטומטית עם עליית Windows ---
        public bool StartWithWindows { get; set; } = true;

        // --- עדכוני תוכנה (GitHub Releases) ---
        /// <summary>בדיקה שקטה פעם ביום אם יש גרסה חדשה.</summary>
        public bool CheckForUpdates { get; set; } = true;
        /// <summary>מתי בוצעה בדיקת העדכונים האחרונה (UTC) - null אם עדיין לא בוצעה בדיקה מעולם.</summary>
        public DateTime? LastUpdateCheckUtc { get; set; }

        // --- הסתרת תצוגת התאריך/שעה המקורית של Windows (best-effort, ראו
        // הערת מגבלות ב-WindowsClockVisibilityService) ---
        public bool HideWindowsClock { get; set; } = false;
        /// <summary>מצב "מלא" - מצמצם גם את הרווח הריק שההסתרה החיה בלבד משאירה, ע"י שילוב מדיניות Registry + הפעלה מחדש חד-פעמית של Explorer (ראו WindowsClockVisibilityService.ApplyFullEffectWithRestart).</summary>
        public bool HideWindowsClockReduceGap { get; set; } = false;

        /// <summary>כאשר גם ההסתרה החיה וגם צמצום הרווח מופעלים - כיצד לנהוג לגבי הפעלה מחדש של Explorer בכל עליית התוכנה: שאל בכל פעם (ברירת המחדל) / לעולם אל תשאל / הפעל אוטומטית תמיד. ראו ExplorerAutoLaunchMode.</summary>
        public ExplorerAutoLaunchMode ExplorerAutoLaunchMode { get; set; } = ExplorerAutoLaunchMode.AskEachTime;

        /// <summary>מיושן: נשאר רק למיגרציה ב-SettingsService.Load ל-ExplorerAutoLaunchMode.</summary>
        public bool? AutoRestartExplorerOnLaunch { get; set; }

        /// <summary>זמן העלייה (UTC) של explorer.exe בבדיקה האחרונה. אם Explorer עלה מחדש מאז,
        /// הוא כבר קרא את HideClock ואין צורך להפעיל אותו שוב.</summary>
        public DateTime? LastKnownExplorerStartTimeUtc { get; set; }

        // --- שעון ותאריך לועזי בתוך הוידג'ט, בלי תלות בהסתרת השעון של Windows ---
        public bool ShowGregorianClock { get; set; } = false;
        /// <summary>לאיזה צד ממוקם השעון הלועזי ביחס לשורות העבריות (בתפיסה חזותית).</summary>
        public WidgetAttachSide GregorianClockSide { get; set; } = WidgetAttachSide.Left;
        /// <summary>האם להציג קו מפריד דק בין התאריך העברי לתאריך/שעון הלועזי. ברירת מחדל: כן.</summary>
        public bool ShowGregorianSeparator { get; set; } = true;
        /// <summary>תבנית DateTime לתאריך הלועזי, תמיד עם AppTimeService.GregorianDisplayCulture.
        /// "dd/MM/yyyy" ולא "d" של האזור, שנראה שונה בין אזורים.</summary>
        public string GregorianDateFormat { get; set; } = "dd/MM/yyyy";


        // --- חלק "חג ומועד" - מוצג רק בימים שיש בהם חג/מועד, לא מוצג
        // כברירת מחדל (המשתמש צריך להפעיל אותו במפורש). ---
        public bool ShowHolidayPanel { get; set; } = false;
        /// <summary>לאיזה צד ממוקם חלק "חג ומועד" ביחס לשאר הוידג'ט (בתפיסה חזותית) - ברירת מחדל: הצד הימני ביותר.</summary>
        public HolidayPanelPosition HolidayPanelSide { get; set; } = HolidayPanelPosition.FarRight;
        /// <summary>האם להציג קו מפריד דק לצד חלק "חג ומועד". ברירת מחדל: כן.</summary>
        public bool ShowHolidaySeparator { get; set; } = true;

        /// <summary>לוח ארץ ישראל או חו"ל, מנהג פורים, ואילו סוגי מועדים להציג - ראו Services/HolidayCalendar.</summary>
        public HolidaySettings Holidays { get; set; } = new();

        // --- רקע קוביית הוידג'ט (ברירת מחדל: שקוף) ---
        public bool UseCustomBackgroundColor { get; set; } = false;
        public string WidgetBackgroundColorHex { get; set; } = "#202020";
        /// <summary>שקיפות הרקע: 0 = שקוף לגמרי, 1 = אטום לגמרי.</summary>
        public double WidgetBackgroundOpacity { get; set; } = 0.55;

        // --- קו מתאר (מסגרת) לקוביית הוידג'ט (ברירת מחדל: כבוי) ---
        public bool UseWidgetBorder { get; set; } = false;
        public string WidgetBorderColorHex { get; set; } = "#FFFFFF";
        public double WidgetBorderThickness { get; set; } = 1.0;

        // --- מיקום גיאוגרפי לחישוב זמני היום ---
        public string LocationName { get; set; } = "ירושלים";
        public double Latitude { get; set; } = 31.7683;
        public double Longitude { get; set; } = 35.2137;
        public double ElevationMeters { get; set; } = 754;
        public string TimeZoneId { get; set; } = "Israel Standard Time";

        /// <summary>כמה דקות לפני השקיעה זמן "הדלקת נרות" (מוצג רק בערבי שבת וחג - ראו HolidayCalendar.GetCandleLighting).</summary>
        public int CandleLightingMinutesBeforeSunset { get; set; } = 40;

        /// <summary>דקות אחרי השקיעה לצאת הכוכבים המוצג; null = לפי מעלות (8.5°).
        /// לא משפיע על חישובים פנימיים כמו זמני המג"א.</summary>
        public int? TzeitHakochavimMinutesAfterSunset { get; set; }

        /// <summary>
        /// שיטת החישוב הכללית: לוח אור החיים או לוח עתים לבינה - ראו
        /// ZmanCalculationMethod למעלה.
        /// </summary>
        public ZmanCalculationMethod DefaultZmanCalculationMethod { get; set; } = ZmanCalculationMethod.OrHaChaim;

        /// <summary>
        /// true = הדלקת הנרות לפי מנהג העיר בלוח שנבחר (כמה דקות, ומאיזו
        /// שקיעה). false = CandleLightingMinutesBeforeSunset.
        /// </summary>
        public bool CandleLightingByLuach { get; set; } = true;

        /// <summary>עיגול לחומרא כמו בלוחות: זמן סוף יורד לדקה שלמה, זמן התחלה עולה לדקה הבאה.
        /// false = עיגול לדקה הקרובה.</summary>
        public bool RoundZmanimLechumra { get; set; } = true;

        /// <summary>התאמות אישיות (שם/שיטת חישוב) לזמנים בודדים - ראו ZmanCustomization.</summary>
        public List<ZmanCustomization> ZmanCustomizations { get; set; } = new();

        /// <summary>שורות "זמן כפול" - ראו ZmanDuplicateRow.</summary>
        public List<ZmanDuplicateRow> ZmanDuplicateRows { get; set; } = new();

        /// <summary>הזמנים שמוצגים בלוח ובלשונית ההתראות. null = כולם, כדי שזמנים חדשים יופיעו בלי עדכון הגדרות.</summary>
        public List<string>? VisibleZmanNames { get; set; }

        /// <summary>false בקובץ ישן, שבו רבינו תם הוצג יחד עם צאת השבת (ראו SettingsService).</summary>
        public bool RabbeinuTamSeparate { get; set; }

        /// <summary>לפי ה-Key הקנוני (או Id של שורה כפולה). זמני החמץ מוצגים תמיד.</summary>
        public bool IsZmanVisible(string zmanKey) =>
            VisibleZmanNames is null || Services.ZmanimCalendar.IsShownAutomatically(zmanKey) || VisibleZmanNames.Contains(zmanKey);

        // --- תאריך ושעה (ראו Services/AppTimeService) ---
        /// <summary>"עכשיו" נלקח מהתאריך והשעה הידניים, וממשיך לזרום מרגע ההגדרה.</summary>
        public bool UseManualDateTime { get; set; } = false;
        /// <summary>התאריך/שעה שנקבעו ידנית (Ticks, DateTimeKind.Unspecified) - "עוגן" שממנו הזמן ממשיך לזרום קדימה כרגיל.</summary>
        public long ManualDateTimeBaseTicks { get; set; }
        /// <summary>הזמן (UTC, Ticks) שבו העוגן שלמעלה נקבע בפועל - משמש לחישוב כמה זמן "אמיתי" עבר מאז, כדי שהזמן הידני ימשיך לתקתק קדימה ולא יישאר קפוא.</summary>
        public long ManualDateTimeSetAtUtcTicks { get; set; }
        /// <summary>false (ברירת מחדל) = פריסת 24 שעות; true = פריסת 12 שעות (AM/PM).</summary>
        public bool Use12HourFormat { get; set; } = false;
        /// <summary>האם להציג שניות בתצוגות השעה (וידג'ט/שולחן עבודה) - לא רלוונטי ללוח הזמנים ולהתראות, שם תמיד מוצגות דקות בלבד.</summary>
        public bool ShowSecondsInTime { get; set; } = false;

        /// <summary>מתי "היום" מבחינת התאריך העברי המוצג בפועל מתקדם ליום העברי הבא - ברירת מחדל: חצות הלילה (כמו התאריך הלועזי). ראו HebrewDayRolloverService.</summary>
        public HebrewDayChangeMode HebrewDayChangeMode { get; set; } = HebrewDayChangeMode.Midnight;

        // --- התראות על זמני היום ---
        public bool NotificationsEnabled { get; set; } = false;

        /// <summary>
        /// משתיק את ההתראות בשבת וביום טוב עצמם (לפי HolidayCalendar.IsShabbatOrYomTov).
        /// ערב שבת וערב חג, כולל התראת "הדלקת נרות", לא מושתקים.
        /// </summary>
        public bool DisableNotificationsOnShabbatAndChagim { get; set; } = true;

        /// <summary>האם להציג הודעה קופצת (צפה מעל הוידג'ט). ניתן לסמן זאת ו/או השמעת צליל, אחד או שניהם.</summary>
        public bool NotificationShowPopup { get; set; } = true;

        /// <summary>כמה שניות ההודעה הצפה תוצג לפני שהיא נעלמת אוטומטית.</summary>
        public double NotificationToastDurationSeconds { get; set; } = 15.0;

        /// <summary>כמה דקות "הנודניק" (כפתור הפעמון בהודעה הצפה) דוחה את התזכורת קדימה.</summary>
        public int SnoozeDurationMinutes { get; set; } = 2;

        /// <summary>היכן ההודעה הצפה תוצג על המסך - ראו ToastPositionMode.</summary>
        public ToastPositionMode NotificationToastPositionMode { get; set; } = ToastPositionMode.AboveWidget;

        /// <summary>מרחק (בפיקסלים) מהקצה השמאלי של המסך, למיקום מותאם אישית של ההודעה הצפה - רלוונטי רק כאשר NotificationToastPositionMode = Custom.</summary>
        public double NotificationToastCustomX { get; set; } = 100;

        /// <summary>מרחק (בפיקסלים) מהקצה העליון של המסך, למיקום מותאם אישית של ההודעה הצפה - רלוונטי רק כאשר NotificationToastPositionMode = Custom.</summary>
        public double NotificationToastCustomY { get; set; } = 100;

        /// <summary>האם להשמיע צליל (הגדרה כללית - חלה על כל הזמנים שאין להם צליל מיוחד משלהם).</summary>
        public bool NotificationPlaySound { get; set; } = false;

        /// <summary>מקור הצליל הכללי - צליל קבוע מתוך רשימה, הכרזה קולית חכמה, או קובץ שמע שנבחר מהמחשב. ראו NotificationSoundSourceMode.</summary>
        public NotificationSoundSourceMode NotificationSoundSource { get; set; } = NotificationSoundSourceMode.Voice;

        /// <summary>שם הצליל הקבוע הנבחר (מזהה פנימי - ראו FixedSoundKeys ב-SettingsWindow.xaml.cs), רלוונטי רק כאשר NotificationSoundSource = Fixed.</summary>
        public string NotificationFixedSoundName { get; set; } = "Asterisk";

        /// <summary>נתיב לקובץ צליל כללי שנבחר מהמחשב (עיון בתיקיה) - רלוונטי רק כאשר NotificationSoundSource = CustomFile.</summary>
        public string? NotificationCustomSoundPath { get; set; }

        /// <summary>שם תיקיית ערכת הקול הנבחרת (תת-תיקייה בתוך VoiceAnnouncements, למשל "קול-א") - רלוונטי רק כאשר NotificationSoundSource = Voice. null = לא נבחרה ערכה (אין הכרזה קולית).</summary>
        public string? NotificationVoiceKitFolderName { get; set; }

        /// <summary>שורה לכל זמן. כברירת מחדל 4 הזמנים הנפוצים מופעלים, 10 דקות לפני.</summary>
        public List<ZmanNotificationRule> ZmanNotificationRules { get; set; } = new()
        {
            new() { ZmanName = HebrewTaskbarWidget.Services.ZmanimCalendar.NameNetz, Enabled = true, MinutesBefore = 10 },
            new() { ZmanName = HebrewTaskbarWidget.Services.ZmanimCalendar.NameMinchaKetana, Enabled = true, MinutesBefore = 10 },
            new() { ZmanName = HebrewTaskbarWidget.Services.ZmanimCalendar.NameShkia, Enabled = true, MinutesBefore = 10 },
            new() { ZmanName = HebrewTaskbarWidget.Services.ZmanimCalendar.NameTzeitHakochavim, Enabled = true, MinutesBefore = 10 },
        };

        /// <summary>כללים מתקדמים, עצמאיים מהרשימה הראשית.</summary>
        public List<AdvancedNotificationRule> AdvancedNotificationRules { get; set; } = new();

        // --- לוח הזמנים (ZmanimPopup) ---
        /// <summary>תצוגת לוח השנה בלוח הזמנים: עברי ולועזי יחד, עברי בלבד או לועזי בלבד.</summary>
        public CalendarDisplayMode ZmanimPopupCalendarMode { get; set; } = CalendarDisplayMode.Both;

        /// <summary>ב"עברי ולועזי": החודשים בלוח השנה לפי הלוח העברי והלועזי בקטן.
        /// כבוי: לפי הלוח הלועזי והעברי בקטן (עמוד "לוח עברי ומועדים").</summary>
        public bool ZmanimPopupHebrewCalendarLeads { get; set; } = true;

        /// <summary>האם רשימת זמני היום פתוחה בלוח הזמנים (כפתור ההרחבה בכותרת).</summary>
        public bool ZmanimPopupZmanimExpanded { get; set; } = true;

        // --- תצוגה חופשית מעל שולחן העבודה ---
        public bool OverlayEnabled { get; set; } = false;
        public bool OverlayShowTime { get; set; } = true;
        public bool OverlayShowGregorianDate { get; set; } = true;
        public bool OverlayShowHebrewDate { get; set; } = true;
        public bool OverlayShowDayAndParasha { get; set; } = true;
        /// <summary>האם להציג את המועדים של היום (לפי ההגדרות ב-Holidays). ימים לאומיים לא נכללים בלוח.</summary>
        public bool OverlayShowHoliday { get; set; } = true;
        public OverlayPosition OverlayPositionMode { get; set; } = OverlayPosition.Center;
        public double OverlayCustomX { get; set; } = 100;
        public double OverlayCustomY { get; set; } = 100;
        public string OverlayFontFamilyName { get; set; } = "Segoe UI";
        public double OverlayFontSize { get; set; } = 26.0;
        public string OverlayTextColorHex { get; set; } = "#FFFFFF";
        public bool OverlayAlwaysOnTop { get; set; } = false;

        // --- תצוגה חופשית: עיצוב נפרד לכל פריט (כבוי כברירת מחדל) ---
        public OverlayItemStyle OverlayTimeStyle { get; set; } = new();
        // ברירות מחדל משלהם לגודל (20 ו-19), לא 26 של OverlayItemStyle.
        public OverlayItemStyle OverlayGregorianDateStyle { get; set; } = new() { FontSize = 19.0 };
        public OverlayItemStyle OverlayHebrewDateStyle { get; set; } = new();
        public OverlayItemStyle OverlayDayParashaStyle { get; set; } = new() { FontSize = 20.0 };
        public OverlayItemStyle OverlayHolidayStyle { get; set; } = new();

        /// <summary>סדר הפריטים מלמעלה למטה: DayParasha, Holiday, HebrewDate, GregorianDate, Time.
        /// פריט חסר מתווסף בסוף (DesktopOverlayWindow.ApplyItemOrder).</summary>
        public List<string> OverlayItemOrder { get; set; } = new()
        {
            "Time", "DayParasha", "HebrewDate", "GregorianDate", "Holiday",
        };
    }
}
