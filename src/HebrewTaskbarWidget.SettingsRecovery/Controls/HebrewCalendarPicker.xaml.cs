using System.Globalization;
using HebrewTaskbarWidget.Models;
using HebrewTaskbarWidget.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.System;

namespace HebrewTaskbarWidget.Controls
{
    /// <summary>
    /// לוח שנה בעיצוב Windows 11: עברי, לועזי, או לועזי ומתחת לכל יום היום העברי (כמו "לוח נוסף").
    /// רשת מותאמת ולא CalendarView, כי זה לא מציג תאריך עברי בגימטריה.
    /// </summary>
    public partial class HebrewCalendarPicker : UserControl
    {
        /// <summary>גובה שורה ברשת (תא של 40 ועוד מרווח).</summary>
        internal const double DayRowHeight = 42;

        private int _displayedYear;
        private int _displayedMonth;

        // בחירת תאריך (יום, חודש, שנה) במקום רשת הימים; null כשמוצגת הרשת
        private CalendarSystem? _pickSystem;

        // בזמן מילוי הרשימות מהקוד SelectionChanged אינו בחירה של המשתמש
        private bool _fillingDateLists;

        // מה שהמשתמש בחר; התאריך בפועל מותאם לשנה (HebrewDatePick.Resolve)
        private int _pickYear;
        private HebrewMonth _pickHebrewMonth;
        private int _pickGregorianMonth;
        private int _pickDay;

        public DateTime? SelectedDate { get; private set; }

        public CalendarDisplayMode DisplayMode { get; private set; } = CalendarDisplayMode.Both;

        /// <summary>ב"עברי ולועזי": האם הרשת לפי החודשים העבריים (והלועזי בקטן).</summary>
        public bool HebrewLeads { get; private set; } = true;

        /// <summary>הלוח שלפיו בנויה הרשת: עברי בתצוגת "עברי", וב"עברי ולועזי" כשהעברי שולט.</summary>
        public CalendarSystem Mode =>
            DisplayMode == CalendarDisplayMode.Hebrew || (DisplayMode == CalendarDisplayMode.Both && HebrewLeads)
                ? CalendarSystem.Hebrew
                : CalendarSystem.Gregorian;

        /// <summary>מופעל כשבוחרים יום ברשת (לא בניווט בין חודשים).</summary>
        public event EventHandler<DateTime>? DateSelected;

        public HebrewCalendarPicker()
        {
            InitializeComponent();
        }

        /// <summary>מציג את החודש שמכיל את התאריך ומסמן אותו כנבחר.</summary>
        public void ShowMonthContaining(DateTime gregorianDate)
        {
            SelectedDate = gregorianDate.Date;
            _pickSystem = null;
            (_displayedYear, _displayedMonth) = CalendarMonthBuilder.MonthContaining(Mode, gregorianDate);
            Rebuild();
        }

        /// <summary>מחליף תצוגה ונשאר על החודש של היום הנבחר.</summary>
        public void SetMode(CalendarDisplayMode mode)
        {
            DisplayMode = mode;
            (_displayedYear, _displayedMonth) = CalendarMonthBuilder.MonthContaining(Mode, SelectedDate ?? AppTimeService.Today());
            Rebuild();
        }

        /// <summary>מחליף את הלוח ה"שולט" ב"עברי ולועזי" ונשאר על החודש של היום הנבחר.</summary>
        public void SetHebrewLeads(bool hebrewLeads)
        {
            if (HebrewLeads != hebrewLeads)
            {
                HebrewLeads = hebrewLeads;
                SetMode(DisplayMode);
            }
        }

        private void PrevMonthButton_Click(object sender, RoutedEventArgs e) => StepMonth(-1);

        private void NextMonthButton_Click(object sender, RoutedEventArgs e) => StepMonth(1);

        private void StepMonth(int delta)
        {
            (_displayedYear, _displayedMonth) = CalendarMonthBuilder.Step(Mode, _displayedYear, _displayedMonth, delta);
            Rebuild();
            AnimateMonthChange(delta);
        }

        private void HebrewTitleButton_Click(object sender, RoutedEventArgs e) => ToggleDatePicker(CalendarSystem.Hebrew);

        private void GregorianTitleButton_Click(object sender, RoutedEventArgs e) => ToggleDatePicker(CalendarSystem.Gregorian);

        private void ToggleDatePicker(CalendarSystem system) => ShowDatePicker(_pickSystem == system ? null : system);

        /// <summary>מעבר בין רשת הימים (null) לבחירת תאריך בלוח הנתון, החל מהיום הנבחר. הגובה זהה.</summary>
        internal void ShowDatePicker(CalendarSystem? system)
        {
            _pickSystem = system;
            if (system is { } chosen)
            {
                DateTime current = SelectedDate ?? AppTimeService.Today();
                if (chosen == CalendarSystem.Hebrew)
                {
                    HebrewDate hebrew = HebrewCalendarMath.FromGregorian(current);
                    (_pickYear, _pickHebrewMonth, _pickDay) = HebrewDatePick.Resolve(hebrew.Year, hebrew.Month, hebrew.Day);
                }
                else
                {
                    (int minYear, int maxYear) = PickYears(chosen);
                    (_pickYear, _pickGregorianMonth, _pickDay) = (Math.Clamp(current.Year, minYear, maxYear), current.Month, current.Day);
                }
            }

            Rebuild();
            if (system is not null)
            {
                // הרשימות צריכות להיות פרוסות לפני הגלילה אל הבחירה
                DatePickView.UpdateLayout();
                FillDateLists(scrollAll: true);
                DayList.Focus(FocusState.Programmatic);
            }
        }

        // בלועזי השנה האחרונה נתמכת רק בחלקה
        private static (int Min, int Max) PickYears(CalendarSystem system)
        {
            if (system == CalendarSystem.Hebrew)
            {
                return (HebrewDatePick.MinYear, HebrewDatePick.MaxYear);
            }

            (int min, int max) = CalendarMonthBuilder.SupportedYears(system);
            return (min, max - 1);
        }

        /// <summary>התאריך שנבחר ברשימות, מותאם לחודש ולשנה (יום 31 בחודש קצר הוא היום האחרון בו).</summary>
        private DateTime PickedDate()
        {
            if (_pickSystem == CalendarSystem.Hebrew)
            {
                HebrewDate date = HebrewDatePick.Resolve(_pickYear, _pickHebrewMonth, _pickDay);
                return HebrewCalendarMath.ToGregorian(date.Year, date.Month, date.Day);
            }

            return new DateTime(_pickYear, _pickGregorianMonth, Math.Min(_pickDay, DateTime.DaysInMonth(_pickYear, _pickGregorianMonth)));
        }

        private void FillDateLists(bool scrollAll = false)
        {
            if (_pickSystem is not { } system)
            {
                return;
            }

            DateTime picked = PickedDate();
            HebrewDate hebrew = HebrewCalendarMath.FromGregorian(picked);
            (int minYear, int maxYear) = PickYears(system);

            int year, monthIndex, day, dayCount;
            List<string> monthNames;
            Func<int, string> formatDay;
            if (system == CalendarSystem.Hebrew)
            {
                List<HebrewMonth> months = HebrewDatePick.Months(hebrew.Year).ToList();
                year = hebrew.Year;
                monthNames = months.Select(m => HebrewCalendarMath.MonthName(hebrew.Year, m)).ToList();
                monthIndex = months.IndexOf(hebrew.Month);
                day = hebrew.Day;
                dayCount = HebrewCalendarMath.DaysInMonth(hebrew.Year, hebrew.Month);
                formatDay = HebrewGematria.FormatDay;
            }
            else
            {
                year = picked.Year;
                monthNames = Enumerable.Range(1, 12).Select(CalendarMonthBuilder.GetGregorianMonthName).ToList();
                monthIndex = picked.Month - 1;
                day = picked.Day;
                dayCount = DateTime.DaysInMonth(picked.Year, picked.Month);
                formatDay = d => d.ToString(CultureInfo.InvariantCulture);
            }

            List<string> years = Enumerable.Range(minYear, maxYear - minYear + 1)
                .Select(y => CalendarMonthBuilder.FormatYear(system, y)).ToList();

            _fillingDateLists = true;
            SetDateList(YearList, years, year - minYear, scrollAll);
            SetDateList(MonthList, monthNames, monthIndex, scrollAll);
            SetDateList(DayList, Enumerable.Range(1, dayCount).Select(formatDay).ToList(), day - 1, scrollAll);
            _fillingDateLists = false;

            DatePreviewText.Text = system == CalendarSystem.Hebrew
                ? $"{picked.Day} ב{CalendarMonthBuilder.GetGregorianMonthName(picked.Month)} {picked.Year}"
                : $"{HebrewGematria.FormatDay(hebrew.Day)} {HebrewCalendarMath.MonthName(hebrew.Year, hebrew.Month)} {HebrewGematria.FormatYear(hebrew.Year)}";
        }

        /// <summary>מחליף פריטים רק כשהשתנו, כדי לא לאבד את מקום הגלילה.</summary>
        private static void SetDateList(ListView list, List<string> items, int selected, bool scroll)
        {
            bool changed = list.ItemsSource is not List<string> current || !current.SequenceEqual(items);
            if (changed)
            {
                list.ItemsSource = items;
            }

            list.SelectedIndex = selected;
            if (changed || scroll)
            {
                // שתי שורות מעל הבחירה, כדי שהיא תופיע באמצע בערך
                list.UpdateLayout();
                list.ScrollIntoView(items[Math.Max(0, selected - 2)], ScrollIntoViewAlignment.Leading);
            }
        }

        private void DateList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_fillingDateLists || _pickSystem is not { } system || sender is not ListView list || list.SelectedIndex < 0)
            {
                return;
            }

            if (list == DayList)
            {
                _pickDay = list.SelectedIndex + 1;
            }
            else if (list == YearList)
            {
                _pickYear = PickYears(system).Min + list.SelectedIndex;
            }
            else if (system == CalendarSystem.Hebrew)
            {
                _pickHebrewMonth = HebrewDatePick.Months(_pickYear)[list.SelectedIndex];
            }
            else
            {
                _pickGregorianMonth = list.SelectedIndex + 1;
            }

            FillDateLists();
        }

        private void DateGoButton_Click(object sender, RoutedEventArgs e) => ApplyPickedDate();

        private void DatePickView_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter && e.OriginalSource is ListViewItem)
            {
                ApplyPickedDate();
                e.Handled = true;
            }
        }

        private void ApplyPickedDate()
        {
            DateTime date = PickedDate();
            _pickSystem = null;
            SelectDate(date);
        }

        /// <summary>החודש החדש נכנס מלמטה (הבא) או מלמעלה (הקודם), כמו בלוח השנה של Windows 11.</summary>
        private void AnimateMonthChange(int delta)
        {
            var transform = new TranslateTransform();
            DaysGrid.RenderTransform = transform;

            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var duration = new Duration(TimeSpan.FromMilliseconds(200));
            var slide = new DoubleAnimation { From = 16 * Math.Sign(delta), To = 0, Duration = duration, EasingFunction = ease };
            var fade = new DoubleAnimation { From = 0.3, To = 1, Duration = duration, EasingFunction = ease };
            Storyboard.SetTarget(slide, transform);
            Storyboard.SetTargetProperty(slide, "Y");
            Storyboard.SetTarget(fade, DaysGrid);
            Storyboard.SetTargetProperty(fade, "Opacity");

            var storyboard = new Storyboard();
            storyboard.Children.Add(slide);
            storyboard.Children.Add(fade);
            storyboard.Begin();
        }

        private void Rebuild()
        {
            if (_displayedYear == 0)
            {
                (_displayedYear, _displayedMonth) = CalendarMonthBuilder.MonthContaining(Mode, AppTimeService.Today());
            }

            bool picking = _pickSystem is not null;
            DayView.Visibility = picking ? Visibility.Collapsed : Visibility.Visible;
            DatePickView.Visibility = picking ? Visibility.Visible : Visibility.Collapsed;
            PrevMonthButton.Visibility = picking ? Visibility.Collapsed : Visibility.Visible;
            NextMonthButton.Visibility = PrevMonthButton.Visibility;

            CalendarMonthView view = CalendarMonthBuilder.Build(Mode, _displayedYear, _displayedMonth);
            bool both = DisplayMode == CalendarDisplayMode.Both;

            // העברי תמיד למעלה והלועזי למטה, בכל התצוגות
            bool hebrewGrid = Mode == CalendarSystem.Hebrew;
            SetTitleLine(HebrewTitleButton, HebrewTitleText, hebrewGrid ? view.Title : view.Subtitle,
                CalendarSystem.Hebrew, "בחירת תאריך עברי");
            SetTitleLine(GregorianTitleButton, GregorianTitleText, hebrewGrid ? view.Subtitle : view.Title,
                CalendarSystem.Gregorian, "בחירת תאריך לועזי");
            if (picking)
            {
                return;
            }

            PrevMonthButton.IsEnabled = CalendarMonthBuilder.Step(Mode, _displayedYear, _displayedMonth, -1) != (_displayedYear, _displayedMonth);
            NextMonthButton.IsEnabled = CalendarMonthBuilder.Step(Mode, _displayedYear, _displayedMonth, 1) != (_displayedYear, _displayedMonth);

            // שורות בגובה קבוע (גם ריקות בקצה הטווח), כדי שגובה הלוח לא ישתנה
            DaysGrid.Children.Clear();
            DaysGrid.RowDefinitions.Clear();
            for (int r = 0; r < view.RowCount; r++)
            {
                DaysGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(DayRowHeight) });
            }

            DateTime today = AppTimeService.Today();
            var style = (Style)Resources["DayCellButtonStyle"];

            foreach (CalendarDayCell cell in view.Cells)
            {
                string? holiday = HolidayCalendar.GetDisplayText(cell.Date, HolidayDisplayContext.Popup);

                // התא עצמו ב-DataContext; Tag הוא המצב (Selected / Today)
                var button = new Button
                {
                    Content = BuildCellContent(cell, both, cell.Date == today),
                    DataContext = cell,
                    Style = style,
                    Tag = SelectedDate == cell.Date ? "Selected" : (cell.Date == today ? "Today" : null),
                };
                if (holiday is not null)
                {
                    ToolTipService.SetToolTip(button, holiday);
                }

                AutomationProperties.SetName(button, BuildAccessibleName(cell, holiday));

                DateTime date = cell.Date;
                button.Click += (_, _) => SelectDate(date);

                // המצבים חיים בתבנית: מוחלים מיד אם היא כבר קיימת, ובכל טעינה
                bool hasHoliday = holiday is not null;
                button.Loaded += (_, _) => ApplyCellStates(button, cell, hasHoliday, today);

                Grid.SetRow(button, cell.Row);
                Grid.SetColumn(button, cell.Column);
                DaysGrid.Children.Add(button);
                ApplyCellStates(button, cell, hasHoliday, today);
            }
        }

        /// <summary>שורת כותרת; השורה שהבחירה שלה פתוחה מסומנת בקו תחתון.</summary>
        private void SetTitleLine(Button button, TextBlock text, string value, CalendarSystem system, string action)
        {
            bool active = _pickSystem == system;
            text.Text = value;
            text.TextDecorations = active ? Windows.UI.Text.TextDecorations.Underline : Windows.UI.Text.TextDecorations.None;
            string name = active ? "חזרה לימי החודש" : action;
            ToolTipService.SetToolTip(button, name);
            AutomationProperties.SetName(button, name);
        }

        private static StackPanel BuildCellContent(CalendarDayCell cell, bool withSecondary, bool isToday)
        {
            var panel = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            panel.Children.Add(new TextBlock
            {
                Text = cell.PrimaryLabel,
                FontSize = withSecondary ? 13 : 14,
                LineHeight = withSecondary ? 15 : 18,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            if (withSecondary)
            {
                panel.Children.Add(new TextBlock
                {
                    Text = cell.SecondaryLabel,
                    FontSize = 9.5,
                    Opacity = isToday ? 1 : 0.75, // על מילוי ההדגשה של היום מעומעם מדי לקריאה
                    HorizontalAlignment = HorizontalAlignment.Center,
                });
            }

            return panel;
        }

        /// <summary>היום מסומן במילוי הדגשה, יום נבחר אחר בטבעת, כמו ב-Windows 11.</summary>
        private static void ApplyCellStates(Button button, CalendarDayCell cell, bool hasHoliday, DateTime today)
        {
            button.ApplyTemplate();
            string state = cell.Date == today ? "Today" : (button.Tag as string == "Selected" ? "Selected" : "RegularDay");
            VisualStateManager.GoToState(button, state, false);
            VisualStateManager.GoToState(button, hasHoliday ? "Holiday" : "NoHoliday", false);
            VisualStateManager.GoToState(button, cell.IsInDisplayedMonth || state != "RegularDay" ? "InMonth" : "OutOfMonth", false);
        }

        private void SelectDate(DateTime date)
        {
            SelectedDate = date;
            (_displayedYear, _displayedMonth) = CalendarMonthBuilder.MonthContaining(Mode, date);
            Rebuild();
            DateSelected?.Invoke(this, date);

            // הרשת נבנתה מחדש; הפוקוס נשאר על היום שנבחר כדי שאפשר להמשיך במקלדת
            DaysGrid.Children.OfType<Button>()
                .FirstOrDefault(b => b.DataContext is CalendarDayCell c && c.Date == date)
                ?.Focus(FocusState.Programmatic);
        }

        private static string BuildAccessibleName(CalendarDayCell cell, string? holiday)
        {
            string name = $"{HebrewDateFormatter.Format(cell.Date).BottomLine}, {cell.Date:d/M/yyyy}";
            return holiday is null ? name : $"{name}, {holiday}";
        }
    }
}
