#if DEBUG
using System.Runtime.InteropServices;
using HebrewTaskbarWidget.Controls;
using HebrewTaskbarWidget.Interop;
using HebrewTaskbarWidget.Models;
using HebrewTaskbarWidget.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.Graphics;

namespace HebrewTaskbarWidget.SelfTests
{
    /// <summary>לוח זמני היום ולוח השנה: תוכן, בחירת יום, ניווט בין חודשים, שלוש התצוגות, כיווץ זמני היום,
    /// חלון יציב בכל לחיצה, לחיצה דרך האזור השקוף, ובהיר/כהה.</summary>
    internal static partial class SelfTestRunner
    {
        private static void RegisterPopupChecks()
        {
            foreach (bool dark in BothThemes)
            {
                Add($"Popup: כותרת, זמני היום ולוח השנה ({ThemeName(dark)})", () => PopupRendersContent(dark));
                Add($"Calendar: עברי, לועזי ועברי ולועזי ({ThemeName(dark)})", () => CalendarDisplayModes(dark));
            }

            Add("Calendar: החלפת תצוגה מהקוד לא בוחרת יום", CalendarSetModeRaisesNothing);
            Add("Calendar: חיצים במקלדת עוברים בין ימים", CalendarArrowKeysMoveBetweenDays);
            Add("Popup: נפתח ונסגר בהחלקה", PopupSlidesOpenAndClosed);
            Add("Popup: בחירת יום מעדכנת את הכותרת והזמנים, וחזרה להיום", PopupDaySelection);
            Add("Popup: ניווט בין חודשים בלי שהחלון זז או משנה גודל", PopupMonthNavigationKeepsWindowStable);
            Add("Popup: מעבר לתאריך לועזי לפי יום, חודש ושנה", PopupGregorianDateSelection);
            Add("Popup: לוח השנה מעל זמני היום לפי ההגדרה", PopupSectionOrderFollowsSetting);
            Add("Popup: כיווץ זמני היום נשמר והחלון לא זז", PopupExpandCollapsePersists);
            Add("Popup: לוח השנה העליון סגור בכל פתיחה מחדש", PopupTopCalendarIsNotRemembered);
            Add("Popup: מעבר לתאריך עברי לפי יום, חודש ושנה", PopupHebrewDateSelection);
            Add("Popup: בחירת תצוגה בלוח נשמרת", PopupModeRadiosPersist);
            Add("Popup: האזור השקוף מעל המשטח לא תופס לחיצות", PopupTransparentAreaIsClickThrough);
        }

        // ===================== עזרים =====================

        private static async Task<ZmanimPopup> ShowPopupAsync(bool dark = false, bool aboveWidget = false)
        {
            var popup = Track(new ZmanimPopup());
            AppTheme.Apply(popup, dark);
            if (aboveWidget)
            {
                // מעל "וידג'ט" בתחתית אזור העבודה, כמו בשימוש אמיתי
                RectInt32 work = WindowHelper.GetWorkArea(popup);
                popup.PositionAboveWidget(work.X + work.Width / 2.0, work.Y + work.Height, 200);
            }

            popup.Show();
            Check(await WaitUntilAsync(() => popup.Surface.ActualHeight > 0), "הלוח לא נטען");
            Check(await WaitUntilAsync(() => popup.SlideHost.Opacity == 1 && popup.Root.Clip is null), "אנימציית הפתיחה לא הסתיימה");
            await WaitIdleAsync(300);
            return popup;
        }

        /// <summary>הסגירה באנימציה סוגרת בפועל, ולחיצה חוזרת באמצע פותחת בחזרה.</summary>
        private static async Task PopupSlidesOpenAndClosed()
        {
            // כשהאנימציות כבויות ב-Windows (כמו בשרתי בנייה) אין החלקה לבדוק
            if (!new Windows.UI.ViewManagement.UISettings().AnimationsEnabled)
            {
                return;
            }

            ZmanimPopup popup = await ShowPopupAsync(aboveWidget: true);
            var initial = Placement(popup);
            bool closed = false;
            popup.Closed += (_, _) => closed = true;

            Check(popup.IsOpen, "לא פתוח אחרי הפתיחה");
            popup.CloseOnce();
            Check(!closed && popup.Root.Clip is not null, "נסגר בלי אנימציה");
            Check(!popup.IsOpen, "נחשב פתוח באמצע הסגירה");

            // סגירה כפולה (איבוד פוקוס ואז הלחיצה עצמה) לא פותחת בחזרה
            popup.CloseOnce();
            await WaitIdleAsync(20);
            popup.Reopen();
            await WaitIdleAsync(700);
            Check(!closed && popup.IsOpen, "פתיחה חוזרת באמצע הסגירה לא פתחה בחזרה");
            CheckEqual(initial, Placement(popup), "המיקום אחרי פתיחה חוזרת");

            popup.CloseOnce();
            Check(await WaitUntilAsync(() => closed), "הסגירה לא הושלמה");
        }

        private static IEnumerable<Button> DayButtons(HebrewCalendarPicker picker) => picker.DaysGrid.Children.OfType<Button>();

        private static CalendarDayCell Cell(Button day) => (CalendarDayCell)day.DataContext;

        /// <summary>מיקום וגודל החלון, ותחתית המשטח בתוכו: כל לחיצה משנה רק תוכן (בלי ריצוד).</summary>
        private static (PointInt32 Position, SizeInt32 Size, double SurfaceBottom) Placement(ZmanimPopup popup) =>
            (popup.AppWindow.Position, popup.AppWindow.Size, Math.Round(BoundsIn(popup.Surface, popup.Root).Bottom, 1));

        private static async Task CheckStableAsync(ZmanimPopup popup, (PointInt32, SizeInt32, double) initial, string step)
        {
            await WaitIdleAsync(250);
            var now = Placement(popup);
            CheckEqual(initial, now, $"החלון או תחתית המשטח זזו אחרי: {step}");
            Check(popup.Surface.ActualHeight <= popup.Root.ActualHeight + 0.5, $"המשטח חורג מהחלון אחרי: {step}");
        }

        // ===================== לוח הזמנים =====================

        private static async Task PopupRendersContent(bool dark)
        {
            ZmanimPopup popup = await ShowPopupAsync(dark);
            CheckEqual(dark ? ElementTheme.Dark : ElementTheme.Light, popup.Root.ActualTheme, "ערכת הנושא");
            Check(!string.IsNullOrWhiteSpace(popup.HeaderDateText.Text), "אין כותרת תאריך");
            Check(!string.IsNullOrWhiteSpace(popup.DayInfoText.Text), "אין שורת מידע על היום");
            Check(((IEnumerable<ZmanDisplayItem>)popup.ZmanimList.ItemsSource).Any(), "אין זמנים ברשימה");
            Check(FindDescendants<ListViewItem>(popup.ZmanimList).Any(), "שורות הזמנים לא מוצגות");
            CheckEqual(Visibility.Collapsed, popup.TodayButton.Visibility, "\"היום\" מוצג ביום הנוכחי");
            Check(DayButtons(popup.HebrewDatePicker).Count(b => b.Tag as string == "Selected" || Cell(b).Date == AppTimeService.Today()) >= 1, "היום לא מסומן בלוח");

            CheckColorClose(PaletteColor(dark, "FlyoutBackgroundBrush"), ColorOf(popup.Surface.Background)!.Value, "רקע הלוח");
            Snapshot snapshot = await SnapshotFlatAsync(popup.Surface, $"zmanim-popup-{ThemeName(dark)}");
            double toBlack = Contrast(DominantColor(snapshot, new Rect(0, 0, snapshot.Width, snapshot.Height)), Microsoft.UI.Colors.Black);
            Check(dark ? toBlack < 3 : toBlack > 12, $"צבע הלוח בצילום לא של הערכה ({toBlack:0.0})");
            CheckTextContrast(popup.Surface, dark, "לוח הזמנים", OutOfMonthDay);

            // בלי מתג בהיר/כהה: הלוח הולך אחרי ערכת Windows; וההסתייגות עברה לעמוד הזמנים בהגדרות
            Check(!FindDescendants<Button>(popup.Root).Any(b => (Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(b) ?? "").Contains("מצב", StringComparison.Ordinal)),
                "יש בלוח מתג בהיר/כהה");
            Check(!FindDescendants<TextBlock>(popup.Root).Any(t => t.Text == Disclaimer), "ההסתייגות עדיין בלוח");

            // בלי זמני היום
            Click(popup.ExpandButton);
            await WaitIdleAsync(300);
            await SnapshotFlatAsync(popup.Surface, $"zmanim-popup-collapsed-{ThemeName(dark)}");
            Click(popup.ExpandButton);
        }

        private static async Task PopupDaySelection()
        {
            ZmanimPopup popup = await ShowPopupAsync();
            string header = popup.HeaderDateText.Text;
            string info = popup.DayInfoText.Text;
            var zmanim = (IEnumerable<ZmanDisplayItem>)popup.ZmanimList.ItemsSource;

            DateTime today = AppTimeService.Today();
            Button other = DayButtons(popup.HebrewDatePicker).First(b => Cell(b).IsInDisplayedMonth && Math.Abs((Cell(b).Date - today).TotalDays) >= 2);
            DateTime picked = Cell(other).Date;
            Click(other);
            await WaitIdleAsync();

            Check(popup.HeaderDateText.Text != header, "הכותרת לא השתנתה");
            Check(popup.DayInfoText.Text != info, "שורת המידע לא השתנתה");
            Check(!ReferenceEquals(zmanim, popup.ZmanimList.ItemsSource), "הזמנים לא חושבו מחדש");
            CheckEqual(Visibility.Visible, popup.TodayButton.Visibility, "כפתור \"היום\"");
            Check(DayButtons(popup.HebrewDatePicker).Single(b => b.Tag as string == "Selected") is { } selected && Cell(selected).Date == picked, "היום שנבחר לא מסומן");
            string headerDay = popup.HebrewDatePicker.DisplayMode == CalendarDisplayMode.Gregorian
                ? picked.Day.ToString()
                : HebrewGematria.FormatDay(HebrewDateFormatter.Calendar.GetDayOfMonth(picked));
            Check(popup.HeaderDateText.Text.Contains(headerDay, StringComparison.Ordinal), "הכותרת לא של היום שנבחר");

            // חזרה להיום
            Click(popup.TodayButton);
            await WaitIdleAsync();
            CheckEqual(header, popup.HeaderDateText.Text, "הכותרת אחרי חזרה להיום");
            CheckEqual(Visibility.Collapsed, popup.TodayButton.Visibility, "\"היום\" אחרי חזרה");
        }

        private static async Task PopupMonthNavigationKeepsWindowStable()
        {
            ZmanimPopup popup = await ShowPopupAsync(aboveWidget: true);
            var initial = Placement(popup);
            HebrewCalendarPicker picker = popup.HebrewDatePicker;
            double calendarHeight = picker.ActualHeight;

            foreach (CalendarDisplayMode mode in new[] { CalendarDisplayMode.Both, CalendarDisplayMode.Hebrew, CalendarDisplayMode.Gregorian })
            {
                (mode switch { CalendarDisplayMode.Hebrew => popup.HebrewModeRadio, CalendarDisplayMode.Gregorian => popup.GregorianModeRadio, _ => popup.BothModeRadio }).IsChecked = true;
                await CheckStableAsync(popup, initial, $"תצוגה {mode}");
                string title = GridTitle(picker);
                for (int i = 0; i < 14; i++)
                {
                    Click(picker.NextMonthButton);
                    await CheckStableAsync(popup, initial, $"חודש הבא {i} ({mode})");
                    Check(Math.Abs(picker.ActualHeight - calendarHeight) < 1, $"גובה הלוח השתנה ({mode}, {i})");
                }

                Check(GridTitle(picker) != title, "החודש לא התקדם");
                for (int i = 0; i < 14; i++)
                {
                    Click(picker.PrevMonthButton);
                }

                await CheckStableAsync(popup, initial, $"חזרה אחורה ({mode})");
                CheckEqual(title, GridTitle(picker), $"חזרה לאותו חודש ({mode})");
            }
        }

        // כותרת החודש של הרשת עצמה (העברי למעלה, הלועזי למטה)
        private static string GridTitle(HebrewCalendarPicker picker) =>
            (picker.Mode == CalendarSystem.Hebrew ? picker.HebrewTitleText : picker.GregorianTitleText).Text;

        /// <summary>חלק הכותרת הלועזי פותח בחירת תאריך לועזי; הבחירה חוזרת לרשת הימים באותו גובה.</summary>
        private static async Task PopupGregorianDateSelection()
        {
            ZmanimPopup popup = await ShowPopupAsync(aboveWidget: true);
            var initial = Placement(popup);
            HebrewCalendarPicker picker = popup.HebrewDatePicker;
            popup.GregorianModeRadio.IsChecked = true;
            await WaitIdleAsync();
            double calendarHeight = picker.ActualHeight;

            Click(picker.GregorianTitleButton);
            await CheckStableAsync(popup, initial, "פתיחת בחירת תאריך לועזי");
            CheckEqual(Visibility.Visible, picker.DatePickView.Visibility, "הבחירה לא נפתחה");
            Check(Math.Abs(picker.ActualHeight - calendarHeight) < 1, "גובה הלוח השתנה");

            // 15 במרץ 1950
            picker.YearList.SelectedIndex = 1950 - CalendarMonthBuilder.SupportedYears(CalendarSystem.Gregorian).Min;
            picker.MonthList.SelectedIndex = 2;
            picker.DayList.SelectedIndex = 14;
            await WaitIdleAsync();
            Click(picker.DateGoButton);
            await CheckStableAsync(popup, initial, "מעבר לתאריך");

            CheckEqual(Visibility.Visible, picker.DayView.Visibility, "לא חזר לרשת הימים");
            CheckEqual(new DateTime(1950, 3, 15), picker.SelectedDate!.Value, "התאריך שנבחר");
            CheckEqual("מרץ 1950", picker.GregorianTitleText.Text, "כותרת לועזית");
            Check(popup.TodayButton.Visibility == Visibility.Visible, "\"היום\" לא מוצג ביום מ-1950");
        }

        private static async Task PopupSectionOrderFollowsSetting()
        {
            ZmanimPopup popup = await ShowPopupAsync(aboveWidget: true);

            // בלי מסגרת מערכת (WS_DLGFRAME צייר פס לבן סביב החלונות הצפים)
            SizeInt32 outer = popup.AppWindow.Size, client = popup.AppWindow.ClientSize;
            Check(outer.Equals(client), $"לחלון הצף יש מסגרת: {outer.Width}x{outer.Height} מול {client.Width}x{client.Height}");
            CheckEqual(1, Grid.GetRow(popup.ZmanimHost), "זמני היום למעלה כברירת מחדל");

            CheckEqual(Visibility.Visible, popup.CalendarSection.Visibility, "לוח השנה מוצג כשהזמנים למעלה");

            // לוח השנה למעלה: בפתיחה רק זמני היום, והחץ פותח את הלוח מעליהם
            AppSettings settings = SettingsService.Current;
            settings.ZmanimPopupCalendarOnTop = true;
            SettingsService.Save(settings);
            Check(await WaitUntilAsync(() => Grid.GetRow(popup.CalendarHost) == 0), "לוח השנה לא עלה למעלה");
            await WaitIdleAsync();
            CheckEqual(Visibility.Collapsed, popup.CalendarSection.Visibility, "לוח השנה פתוח בלי לחיצה על החץ");
            CheckEqual(Visibility.Visible, popup.ZmanimSection.Visibility, "זמני היום לא מוצגים");

            Click(popup.ExpandButton);
            Check(await WaitUntilAsync(() => popup.CalendarSection.Visibility == Visibility.Visible && double.IsNaN(popup.CalendarSection.Height)),
                "החץ לא פתח את לוח השנה");
            await WaitIdleAsync(300);
            CheckEqual(Visibility.Visible, popup.ZmanimSection.Visibility, "זמני היום נעלמו כשלוח השנה נפתח");
            Check(BoundsIn(popup.HebrewDatePicker, popup.Root).Bottom <= BoundsIn(popup.HeaderHost, popup.Root).Top + 1, "לוח השנה לא מעל קוביית התאריך");
            Check(BoundsIn(popup.HeaderHost, popup.Root).Bottom <= BoundsIn(popup.ZmanimHost, popup.Root).Top + 1, "קוביית התאריך לא מעל הזמנים");

            Click(popup.ExpandButton);
            Check(await WaitUntilAsync(() => popup.CalendarSection.Visibility == Visibility.Collapsed), "החץ לא סגר את לוח השנה");

            // חזרה לסדר הרגיל: לוח השנה גלוי שוב, והחץ שוב של זמני היום
            settings = SettingsService.Current;
            settings.ZmanimPopupCalendarOnTop = false;
            SettingsService.Save(settings);
            Check(await WaitUntilAsync(() => Grid.GetRow(popup.ZmanimHost) == 1), "הזמנים לא חזרו למעלה");
            await WaitIdleAsync();
            CheckEqual(Visibility.Visible, popup.CalendarSection.Visibility, "לוח השנה נשאר מוסתר");
            Check(ToolTipService.GetToolTip(popup.ExpandButton) as string == "הסתרת זמני היום", "החץ לא חזר לזמני היום");
        }

        private static async Task PopupExpandCollapsePersists()
        {
            ZmanimPopup popup = await ShowPopupAsync(aboveWidget: true);
            var initial = Placement(popup);
            CheckEqual(Visibility.Visible, popup.ZmanimSection.Visibility, "זמני היום בפתיחה");

            Click(popup.ExpandButton);
            Check(popup.ZmanimSection.Visibility == Visibility.Visible || !new Windows.UI.ViewManagement.UISettings().AnimationsEnabled,
                "הכיווץ בלי אנימציה");
            await WaitUntilAsync(() => popup.ZmanimSection.Visibility == Visibility.Collapsed);
            await CheckStableAsync(popup, initial, "כיווץ זמני היום");
            CheckEqual(Visibility.Collapsed, popup.ZmanimSection.Visibility, "זמני היום אחרי כיווץ");
            Check(!SettingsService.Current.ZmanimPopupZmanimExpanded, "הכיווץ לא נשמר");
            popup.Close();

            // פתיחה מחדש זוכרת את הבחירה
            ZmanimPopup again = await ShowPopupAsync(aboveWidget: true);
            CheckEqual(Visibility.Collapsed, again.ZmanimSection.Visibility, "זמני היום בפתיחה הבאה");
            double collapsedHeight = again.Surface.ActualHeight;
            Click(again.ExpandButton);
            await WaitIdleAsync(60);
            Click(again.ExpandButton);
            await WaitIdleAsync(60);
            Click(again.ExpandButton); // היפוך כיוון באמצע
            await WaitIdleAsync(600);
            await CheckStableAsync(again, Placement(again), "הרחבה");
            CheckEqual(Visibility.Visible, again.ZmanimSection.Visibility, "זמני היום אחרי הרחבה");
            Check(again.Surface.ActualHeight > collapsedHeight + 60 && again.ZmanimSection.Opacity == 1 && double.IsNaN(again.ZmanimSection.Height),
                $"ההרחבה לא הושלמה: {collapsedHeight} {again.Surface.ActualHeight} {again.ZmanimSection.Opacity} {again.ZmanimSection.Height}");
            Check(SettingsService.Current.ZmanimPopupZmanimExpanded, "ההרחבה לא נשמרה");
        }

        private static async Task PopupTopCalendarIsNotRemembered()
        {
            SettingsService.Save(new AppSettings { ZmanimPopupCalendarOnTop = true });
            ZmanimPopup popup = await ShowPopupAsync(aboveWidget: true);
            Click(popup.ExpandButton);
            Check(await WaitUntilAsync(() => popup.CalendarSection.Visibility == Visibility.Visible && double.IsNaN(popup.CalendarSection.Height)),
                "החץ לא פתח את לוח השנה");
            popup.Close();

            ZmanimPopup again = await ShowPopupAsync(aboveWidget: true);
            CheckEqual(Visibility.Collapsed, again.CalendarSection.Visibility, "לוח השנה נשאר פתוח בפתיחה הבאה");
        }

        private static async Task PopupHebrewDateSelection()
        {
            ZmanimPopup popup = await ShowPopupAsync(aboveWidget: true);
            var initial = Placement(popup);
            HebrewCalendarPicker picker = popup.HebrewDatePicker;
            double calendarHeight = picker.ActualHeight;

            Click(picker.HebrewTitleButton);
            await CheckStableAsync(popup, initial, "פתיחת בחירת תאריך עברי");
            CheckEqual(Visibility.Visible, picker.DatePickView.Visibility, "הבחירה לא נפתחה");
            Check(Math.Abs(picker.ActualHeight - calendarHeight) < 1, "גובה הלוח השתנה");

            // כ"ה כסלו תשפ"ז
            picker.YearList.SelectedIndex = 5787 - HebrewDatePick.MinYear;
            picker.MonthList.SelectedIndex = 2;
            picker.DayList.SelectedIndex = 24;
            await WaitIdleAsync();
            Click(picker.DateGoButton);
            await CheckStableAsync(popup, initial, "מעבר לתאריך");

            CheckEqual(Visibility.Visible, picker.DayView.Visibility, "לא חזר לרשת הימים");
            CheckEqual(HebrewCalendarMath.ToGregorian(5787, HebrewMonth.Kislev, 25), picker.SelectedDate!.Value, "התאריך שנבחר");

            Click(picker.HebrewTitleButton);
            await WaitIdleAsync();
            picker.YearList.SelectedIndex = 5784 - HebrewDatePick.MinYear;
            await WaitIdleAsync();
            CheckEqual(13, picker.MonthList.Items.Count, "חודשי שנה מעוברת");
        }

        private static async Task PopupModeRadiosPersist()
        {
            ZmanimPopup popup = await ShowPopupAsync();
            popup.HebrewModeRadio.IsChecked = true;
            await WaitIdleAsync();
            CheckEqual(CalendarDisplayMode.Hebrew, SettingsService.Current.ZmanimPopupCalendarMode, "התצוגה שנשמרה");
            CheckEqual(CalendarDisplayMode.Hebrew, popup.HebrewDatePicker.DisplayMode, "התצוגה בלוח");
            popup.Close();

            ZmanimPopup again = await ShowPopupAsync();
            Check(again.HebrewModeRadio.IsChecked == true, "התצוגה לא נטענה בפתיחה הבאה");
            CheckEqual(CalendarDisplayMode.Hebrew, again.HebrewDatePicker.DisplayMode, "התצוגה בלוח בפתיחה הבאה");
        }

        /// <summary>האזור השקוף שמעל המשטח לא תופס לחיצות - הן עוברות לחלון שמתחת.</summary>
        private static async Task PopupTransparentAreaIsClickThrough()
        {
            // בלי זמני היום המשטח נמוך, ומעליו בטוח אזור שקוף
            SettingsService.Save(new AppSettings { ZmanimPopupZmanimExpanded = false });
            ZmanimPopup popup = await ShowPopupAsync(aboveWidget: true);
            IntPtr handle = WindowHelper.GetHwnd(popup);
            double scale = popup.Root.XamlRoot.RasterizationScale;
            Rect surface = BoundsIn(popup.Surface, popup.Root);
            Check(surface.Top > 60, $"המשטח צריך להיות צמוד לתחתית ומעליו אזור שקוף (ראש המשטח {surface.Top:0})");

            PointInt32 origin = popup.AppWindow.Position;
            var center = new POINT { X = origin.X + (int)(popup.Root.ActualWidth / 2 * scale), Y = origin.Y + (int)((surface.Top + surface.Height / 2) * scale) };
            var above = new POINT { X = center.X, Y = origin.Y + (int)(20 * scale) };
            CheckEqual(handle, GetAncestor(WindowFromPoint(center), 2), "לחיצה על המשטח");
            Check(GetAncestor(WindowFromPoint(above), 2) != handle, "לחיצה באזור השקוף נתפסת בלוח");
        }

        // ===================== לוח השנה =====================

        /// <summary>ימים מחוץ לחודש מעומעמים בכוונה, כמו בלוח של Windows.</summary>
        private static bool OutOfMonthDay(TextBlock text)
        {
            for (DependencyObject? node = text; node is not null; node = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(node))
            {
                if (node is Button { DataContext: CalendarDayCell cell })
                {
                    return !cell.IsInDisplayedMonth;
                }
            }

            return false;
        }

        /// <summary>חיצים במקלדת עוברים בין הימים (ב-RTL שמאלה = היום הבא), בכל תצוגה.</summary>
        private static async Task CalendarArrowKeysMoveBetweenDays()
        {
            var picker = new HebrewCalendarPicker { Width = 320 };
            Window host = await HostAsync(picker, 360, 420, dark: false);
            picker.ShowMonthContaining(new DateTime(2026, 10, 28));
            foreach (CalendarDisplayMode mode in new[] { CalendarDisplayMode.Hebrew, CalendarDisplayMode.Gregorian, CalendarDisplayMode.Both })
            {
                picker.SetMode(mode);
                await WaitIdleAsync();
                CheckEqual(XYFocusKeyboardNavigationMode.Enabled, picker.DaysGrid.XYFocusKeyboardNavigation, "ניווט חיצים ברשת");
                Button start = DayButtons(picker).Single(b => b.Tag as string == "Selected");
                var options = new FindNextElementOptions { SearchRoot = picker.DaysGrid };
                foreach ((FocusNavigationDirection direction, int days) in new[]
                         {
                             (FocusNavigationDirection.Left, 1), (FocusNavigationDirection.Right, -1),
                             (FocusNavigationDirection.Down, 7), (FocusNavigationDirection.Up, -7),
                         })
                {
                    Check(start.Focus(FocusState.Keyboard), "אין פוקוס ליום");
                    await WaitIdleAsync(50);
                    var next = FocusManager.FindNextElement(direction, options) as Button;
                    Check(next is not null, $"{direction}: אין יום ({mode})");
                    CheckEqual(Cell(start).Date.AddDays(days), Cell(next!).Date, $"{direction} ({mode})");
                }
            }

            host.Close();
        }

        private static async Task CalendarDisplayModes(bool dark)
        {
            var picker = new HebrewCalendarPicker { Width = 320 };
            await HostAsync(picker, 360, 420, dark);
            var selected = new DateTime(2026, 10, 5);
            picker.ShowMonthContaining(selected);

            // עברי: תשרי תשפ"ז מתחיל בשבת ונמשך 30 יום - 6 שורות
            picker.SetMode(CalendarDisplayMode.Hebrew);
            await WaitIdleAsync();
            CheckEqual("תשרי ה'תשפ\"ז", picker.HebrewTitleText.Text, "כותרת עברית");
            CheckEqual(42, picker.DaysGrid.Children.Count, "תאים בתשרי");
            Check(DayButtons(picker).Single(b => b.Tag as string == "Selected") is { } sel && Cell(sel).Date == selected, "היום הנבחר לא מסומן");
            Check(DayButtons(picker).All(b => FindDescendants<TextBlock>(b).Count(t => t.Text.Length > 0) == 1), "בתצוגה עברית יש כיתוב משני");
            await SnapshotAsync(picker, $"calendar-hebrew-{ThemeName(dark)}");
            CheckTextContrast(picker, dark, "לוח עברי", OutOfMonthDay);
            CheckEqual("ספטמבר–אוקטובר 2026", picker.GregorianTitleText.Text, "החודשים הלועזיים בעברי");

            // לועזי: בלי כיתוב משני
            picker.SetMode(CalendarDisplayMode.Gregorian);
            await WaitIdleAsync();
            CheckEqual("אוקטובר 2026", picker.GregorianTitleText.Text, "כותרת לועזית");
            Check(DayButtons(picker).All(b => FindDescendants<TextBlock>(b).Count(t => t.Text.Length > 0) == 1), "בתצוגה לועזית יש כיתוב משני");
            await SnapshotAsync(picker, $"calendar-gregorian-{ThemeName(dark)}");

            // עברי ולועזי, לועזי "שולט": רשת לועזית ומתחת לכל יום היום העברי
            picker.SetHebrewLeads(false);
            picker.SetMode(CalendarDisplayMode.Both);
            await WaitIdleAsync();
            CheckEqual("אוקטובר 2026", picker.GregorianTitleText.Text, "כותרת בתצוגה משולבת");
            CheckEqual("תשרי–חשון ה'תשפ\"ז", picker.HebrewTitleText.Text, "החודשים העבריים");
            Button first = DayButtons(picker).First(b => Cell(b).Date == new DateTime(2026, 10, 1));
            CheckEqual("כ'", Cell(first).SecondaryLabel, "היום העברי של 1 באוקטובר");
            Check(FindDescendants<TextBlock>(first).Any(t => t.Text == "כ'"), "הכיתוב העברי לא מוצג בתא");
            await SnapshotAsync(picker, $"calendar-both-{ThemeName(dark)}");
            CheckTextContrast(picker, dark, "לוח משולב", OutOfMonthDay);

            // ניווט וחזרה
            Click(picker.NextMonthButton);
            CheckEqual("נובמבר 2026", picker.GregorianTitleText.Text, "חודש הבא");
            Click(picker.PrevMonthButton);
            CheckEqual("אוקטובר 2026", picker.GregorianTitleText.Text, "חודש קודם");

            // בחירת יום
            DateTime? picked = null;
            picker.DateSelected += (_, d) => picked = d;
            Click(DayButtons(picker).First(b => Cell(b).Date == new DateTime(2026, 10, 20)));
            CheckEqual<DateTime?>(new DateTime(2026, 10, 20), picked, "היום שנבחר (אירוע)");
            CheckEqual<DateTime?>(new DateTime(2026, 10, 20), picker.SelectedDate, "SelectedDate");

            // עברי "שולט": רשת עברית ומתחת לכל יום התאריך הלועזי
            picker.SetHebrewLeads(true);
            await WaitIdleAsync();
            CheckEqual(CalendarSystem.Hebrew, picker.Mode, "הרשת לא עברית");
            CheckEqual("חשון ה'תשפ\"ז", picker.HebrewTitleText.Text, "כותרת כשהעברי שולט");
            Check(DayButtons(picker).All(b => FindDescendants<TextBlock>(b).Count(t => t.Text.Length > 0) == 2), "חסר התאריך הלועזי בתא");
            await SnapshotAsync(picker, $"calendar-both-hebrew-{ThemeName(dark)}");
            CheckTextContrast(picker, dark, "לוח משולב עברי", OutOfMonthDay);
        }

        private static async Task CalendarSetModeRaisesNothing()
        {
            var picker = new HebrewCalendarPicker();
            await HostAsync(picker, 360, 420, dark: false);
            picker.ShowMonthContaining(new DateTime(2026, 10, 5));
            bool raised = false;
            picker.DateSelected += (_, _) => raised = true;

            picker.SetMode(CalendarDisplayMode.Gregorian);
            Check(!raised, "SetMode בחר יום");
            CheckEqual(CalendarDisplayMode.Gregorian, picker.DisplayMode, "DisplayMode");
            CheckEqual(CalendarSystem.Gregorian, picker.Mode, "Mode");
            CheckEqual<DateTime?>(new DateTime(2026, 10, 5), picker.SelectedDate, "היום הנבחר נשמר");
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(POINT point);

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
    }
}
#endif
