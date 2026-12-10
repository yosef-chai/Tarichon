using HebrewTaskbarWidget.Models;
using HebrewTaskbarWidget.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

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

        // תצוגת השנה (בחירת חודש ושנה) במקום רשת הימים
        private bool _yearView;

        // הצבת ערך ב-YearBox מהקוד מפעילה ValueChanged
        private bool _settingYearBox;

        public DateTime? SelectedDate { get; private set; }

        public CalendarDisplayMode DisplayMode { get; private set; } = CalendarDisplayMode.Both;

        /// <summary>הלוח שלפיו בנויה הרשת: עברי רק בתצוגת "עברי", אחרת לועזי.</summary>
        public CalendarSystem Mode => DisplayMode == CalendarDisplayMode.Hebrew ? CalendarSystem.Hebrew : CalendarSystem.Gregorian;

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
            _yearView = false;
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

        private void PrevMonthButton_Click(object sender, RoutedEventArgs e) => StepMonth(-1);

        private void NextMonthButton_Click(object sender, RoutedEventArgs e) => StepMonth(1);

        private void StepMonth(int delta)
        {
            if (_yearView)
            {
                MoveToYear(_displayedYear + delta);
                return;
            }

            (_displayedYear, _displayedMonth) = CalendarMonthBuilder.Step(Mode, _displayedYear, _displayedMonth, delta);
            Rebuild();
            AnimateMonthChange(delta);
        }

        private void TitleButton_Click(object sender, RoutedEventArgs e) => SetYearView(!_yearView);

        /// <summary>מעבר בין רשת הימים לבחירת חודש ושנה. הגובה זהה, כך שהלוח לא קופץ.</summary>
        internal void SetYearView(bool yearView)
        {
            _yearView = yearView;
            Rebuild();
            if (yearView)
            {
                MonthsGrid.Children.OfType<Button>().FirstOrDefault(b => b.Tag is int m && m == _displayedMonth)?.Focus(FocusState.Programmatic);
            }
        }

        private void YearBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
        {
            if (_settingYearBox || double.IsNaN(args.NewValue))
            {
                return;
            }

            MoveToYear((int)Math.Round(args.NewValue));
        }

        /// <summary>אותו חודש בשנה אחרת; שנה מחוץ לטווח מחזירה את התיבה לשנה המוצגת.</summary>
        private void MoveToYear(int year)
        {
            if (CalendarMonthBuilder.MoveToYear(Mode, _displayedYear, _displayedMonth, year) is { } target)
            {
                (_displayedYear, _displayedMonth) = target;
            }

            Rebuild();
        }

        private void SelectMonth(int month)
        {
            _displayedMonth = month;
            SetYearView(false);
            AnimateMonthChange(1);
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

            DayView.Visibility = _yearView ? Visibility.Collapsed : Visibility.Visible;
            MonthView.Visibility = _yearView ? Visibility.Visible : Visibility.Collapsed;
            AutomationProperties.SetName(TitleButton, _yearView ? "חזרה לימי החודש" : "בחירת חודש ושנה");
            if (_yearView)
            {
                RebuildYearView();
                return;
            }

            SetStepButtons("חודש קודם", "חודש הבא");
            CalendarMonthView view = CalendarMonthBuilder.Build(Mode, _displayedYear, _displayedMonth);
            bool both = DisplayMode == CalendarDisplayMode.Both;
            MonthYearText.Text = view.Title;
            // החודשים בלוח השני: בעברי הלועזיים, ב"עברי ולועזי" העבריים
            SubtitleText.Text = view.Subtitle;
            SubtitleText.Visibility = DisplayMode == CalendarDisplayMode.Gregorian ? Visibility.Collapsed : Visibility.Visible;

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

        /// <summary>כותרת השנה, תיבת השנה וחודשי השנה (12 או 13) בארבע עמודות.</summary>
        private void RebuildYearView()
        {
            CalendarSystem system = Mode;
            MonthYearText.Text = CalendarMonthBuilder.FormatYear(system, _displayedYear);
            SubtitleText.Text = CalendarMonthBuilder.BuildYearSubtitle(system, _displayedYear);
            SubtitleText.Visibility = DisplayMode == CalendarDisplayMode.Gregorian ? Visibility.Collapsed : Visibility.Visible;

            SetStepButtons("שנה קודמת", "שנה הבאה");
            PrevMonthButton.IsEnabled = CalendarMonthBuilder.MoveToYear(system, _displayedYear, _displayedMonth, _displayedYear - 1) is not null;
            NextMonthButton.IsEnabled = CalendarMonthBuilder.MoveToYear(system, _displayedYear, _displayedMonth, _displayedYear + 1) is not null;

            (int minYear, int maxYear) = CalendarMonthBuilder.SupportedYears(system);
            _settingYearBox = true;
            YearBox.Minimum = minYear;
            YearBox.Maximum = maxYear;
            YearBox.Value = _displayedYear;
            _settingYearBox = false;
            YearHintText.Text = system == CalendarSystem.Hebrew ? "לדוגמה 5787" : $"{minYear}–{maxYear}";

            int months = CalendarMonthBuilder.MonthsInYear(system, _displayedYear);
            int columns = MonthsGrid.ColumnDefinitions.Count;
            MonthsGrid.Children.Clear();
            MonthsGrid.RowDefinitions.Clear();
            for (int r = 0; r < (months + columns - 1) / columns; r++)
            {
                MonthsGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            }

            (int todayYear, int todayMonth) = CalendarMonthBuilder.MonthContaining(system, AppTimeService.Today());
            for (int month = 1; month <= months; month++)
            {
                string name = CalendarMonthBuilder.GetMonthName(system, _displayedYear, month);
                bool isCurrent = _displayedYear == todayYear && month == todayMonth;
                string styleKey = (month == _displayedMonth, isCurrent) switch
                {
                    (true, true) => "DisplayedCurrentMonthCellButtonStyle",
                    (true, false) => "DisplayedMonthCellButtonStyle",
                    (false, true) => "CurrentMonthCellButtonStyle",
                    _ => "MonthCellButtonStyle",
                };
                var button = new Button
                {
                    Content = name,
                    Tag = month,
                    Style = (Style)Resources[styleKey],
                    IsEnabled = CalendarMonthBuilder.IsMonthSupported(system, _displayedYear, month),
                };

                AutomationProperties.SetName(button, $"{name} {CalendarMonthBuilder.FormatYear(system, _displayedYear)}");
                int selected = month;
                button.Click += (_, _) => SelectMonth(selected);
                Grid.SetRow(button, (month - 1) / columns);
                Grid.SetColumn(button, (month - 1) % columns);
                MonthsGrid.Children.Add(button);
            }
        }

        private void SetStepButtons(string previous, string next)
        {
            ToolTipService.SetToolTip(PrevMonthButton, previous);
            AutomationProperties.SetName(PrevMonthButton, previous);
            ToolTipService.SetToolTip(NextMonthButton, next);
            AutomationProperties.SetName(NextMonthButton, next);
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
