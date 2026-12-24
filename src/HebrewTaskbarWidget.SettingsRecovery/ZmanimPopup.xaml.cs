using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using HebrewTaskbarWidget.Interop;
using HebrewTaskbarWidget.Models;
using HebrewTaskbarWidget.Services;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;
using Windows.Graphics;
using Windows.System;
using Windows.UI.ViewManagement;

namespace HebrewTaskbarWidget
{
    /// <summary>שורה ברשימת הזמנים: שם וזמן מפורמט ("—" אם לא חושב).</summary>
    public sealed class ZmanDisplayItem
    {
        public required string Name { get; init; }
        public required string DisplayTime { get; init; }

        /// <summary>true עבור הזמן הקרוב ביותר שעוד לא עבר (רק כאשר היום המוצג הוא היום בפועל) - מודגש בצבע ההדגשה.</summary>
        public bool IsNext { get; init; }

        public static ZmanDisplayItem From(ZmanEntry entry, bool isNext) => new()
        {
            Name = ZmanimCalendar.GetPopupDisplayName(entry),
            DisplayTime = entry.Time.HasValue ? AppTimeService.FormatZmanTime(entry.Time.Value) : "—",
            IsNext = isNext,
        };
    }

    /// <summary>בוחר את תבנית השורה: רגילה, או מודגשת לזמן הקרוב.</summary>
    public sealed partial class ZmanRowTemplateSelector : DataTemplateSelector
    {
        public DataTemplate? Normal { get; set; }
        public DataTemplate? Next { get; set; }

        protected override DataTemplate? SelectTemplateCore(object item) =>
            item is ZmanDisplayItem { IsNext: true } ? Next : Normal;

        protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container) => SelectTemplateCore(item);
    }

    /// <summary>לוח השנה וזמני היום מעל הוידג'ט, בעיצוב לוח השנה של Windows 11. נסגר באיבוד פוקוס.</summary>
    public partial class ZmanimPopup : Window
    {
        /// <summary>השוליים השקופים סביב המשטח (בשביל הצל) - ראו Margin ב-ZmanimPopup.xaml.</summary>
        internal const double ShadowInset = 12.0;

        /// <summary>רוחב החלון: המשטח (338 ומסגרת של 1 מכל צד) ועוד שולי הצל משני הצדדים.</summary>
        private const double PopupWidth = 338 + 2 + 2 * ShadowInset;

        /// <summary>גובה החלון כשלא נקבע מיקום מעל הוידג'ט.</summary>
        private const double DefaultHeight = 720;

        /// <summary>המרווח הנראה בין תחתית הלוח לראש הוידג'ט.</summary>
        private const double GapAboveWidget = 6.0;

        /// <summary>מרווח מינימלי בין ראש הלוח לראש אזור העבודה של המסך.</summary>
        private const double TopScreenMargin = 8.0;

        /// <summary>גובה מינימלי לחלון, גם במסך נמוך מאוד (הרשימה נגללת).</summary>
        internal const double MinWindowHeight = 360.0;

        // משכי הכניסה והיציאה של Fluent
        private static readonly TimeSpan OpenDuration = TimeSpan.FromMilliseconds(300);
        private static readonly TimeSpan CloseDuration = TimeSpan.FromMilliseconds(167);
        private static readonly TimeSpan ExpandDuration = TimeSpan.FromMilliseconds(250);

        // סגירה שנדחתה כי הסמן על הוידג'ט: כמה זמן מחכים שהלחיצה תגיע ל-ToggleZmanimPopup
        private static readonly TimeSpan WidgetPressGrace = TimeSpan.FromMilliseconds(300);

        // גובה שורת זמן ברשימה (ZmanRowContainerStyle)
        private const double ZmanRowHeight = 32.0;

        private static readonly CultureInfo HebrewCulture = new("he-IL");

        private static readonly string[] DayOfWeekNames =
        {
            "יום ראשון", "יום שני", "יום שלישי", "יום רביעי", "יום חמישי", "יום שישי", "יום שבת",
        };

        // מיקום החישוב נלקח מהגדרות המשתמש; ברירת המחדל היא ירושלים.
        private GeoLocation _location = SettingsService.BuildLocation();

        private DateTime _selectedDate = AppTimeService.Today();

        // מיקום הוידג'ט בפיקסלים פיזיים, כפי שהתקבל ב-PositionAboveWidget (null = לא נקבע)
        private (double Left, double Top, double Width)? _widget;

        /// <summary>מצב "צמוד לקצה" של הוידג'ט בזמן הפתיחה, כפי שחושב ב-MainWindow - נצרך רק ביישור Auto.</summary>
        private WidgetAttachSide? _widgetEdgeSnapAlignment;

        private GlobalClickWatcher? _clickWatcher;
        private double _lastScale;
        private bool _closed;
        private bool _closing;
        private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _slideTimer;
        private bool? _expanded;
        private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _widgetPressTimer;

        // לוח השנה העליון נפתח רק בלחיצה על החץ, ולא נשמר: כל פתיחה של הלוח מתחילה כשהוא סגור
        private bool _calendarExpanded;

        // null עד ההחלה הראשונה של ApplySectionOrder
        private bool? _calendarOnTop;
        private int _regionTop = -1;
        private SizeInt32 _regionSize;
        private Storyboard? _expandStoryboard;

        // לחיצה על הוידג'ט לא סוגרת כאן, אלא ב-ToggleZmanimPopup; אחרת הלוח היה נסגר ונפתח מחדש
        private readonly IntPtr _additionalProtectedHandle;

        public ZmanimPopup(IntPtr additionalProtectedHandle = default)
        {
            _additionalProtectedHandle = additionalProtectedHandle;

            InitializeComponent();

            WindowHelper.ConfigureFloating(this, transparent: true, topmost: true, noActivate: false);
            // במקום האנימציה של המערכת יש החלקה, והתוכן מוסתר עד שהיא מתחילה
            WindowHelper.DisableSystemTransitions(this);
            SlideHost.Opacity = 0;
            _slideTimer = DispatcherQueue.CreateTimer();
            _slideTimer.IsRepeating = false;
            _slideTimer.Tick += (_, _) => OnSlideEnded();
            _widgetPressTimer = DispatcherQueue.CreateTimer();
            _widgetPressTimer.IsRepeating = false;
            _widgetPressTimer.Interval = WidgetPressGrace;
            _widgetPressTimer.Tick += (_, _) => CloseOnce();

            WindowHelper.SetAppIcon(this);
            WindowHelper.ResizeClientDip(this, PopupWidth, DefaultHeight);
            AppMessageBoxWindow.AttachShadow(ShadowHost, Surface, blurRadius: 12, offsetY: 2);

            AppTheme.Attach(this);
            ApplyCalendarMode(SettingsService.Current.ZmanimPopupCalendarMode);
            ApplySectionOrder(SettingsService.Current.ZmanimPopupCalendarOnTop);
            RefreshDisplay();

            Root.PreviewKeyDown += Root_PreviewKeyDown;
            Root.SizeChanged += (_, _) => UpdateClickRegion();
            Surface.SizeChanged += (_, _) => UpdateClickRegion();
            Root.SizeChanged += (_, _) => SnapZmanimListHeight();
            Surface.SizeChanged += (_, _) => SnapZmanimListHeight();
            Root.Loaded += Root_Loaded;
            Activated += ZmanimPopup_Activated;

            SettingsService.SettingsChanged += SettingsService_SettingsChanged;
            Closed += (_, _) =>
            {
                _closed = true;
                SettingsService.SettingsChanged -= SettingsService_SettingsChanged;
                if (Root.XamlRoot is { } xamlRoot)
                {
                    xamlRoot.Changed -= XamlRoot_Changed;
                }

                _clickWatcher?.Dispose();
                _clickWatcher = null;
                _slideTimer.Stop();
                _widgetPressTimer.Stop();
            };
        }

        /// <summary>מציג את החלון ומפעיל אותו (כדי לקבל מקלדת ולהיסגר באיבוד פוקוס).</summary>
        public void Show()
        {
            if (_closed)
            {
                return;
            }

            // Activated לא תמיד עקבי בחלון צף ותמיד-עליון, ולכן GlobalClickWatcher משמש רשת ביטחון ברמת Win32
            if (_clickWatcher is null)
            {
                IntPtr myHandle = WindowHelper.GetHwnd(this);
                _clickWatcher = new GlobalClickWatcher(
                    onClickOutside: () => DispatcherQueue.TryEnqueue(CloseFromOutside),
                    getProtectedRootHandles: () => _additionalProtectedHandle != IntPtr.Zero
                        ? new[] { myHandle, _additionalProtectedHandle }
                        : new[] { myHandle });
            }

            Activate();
        }

        /// <summary>פתוח ולא בדרך להיסגר.</summary>
        public bool IsOpen => !_closed && !_closing;

        /// <summary>פותח בחזרה מהמקום הנוכחי, אם הלוח באמצע סגירה.</summary>
        public void Reopen()
        {
            if (_closed || !_closing)
            {
                return;
            }

            _closing = false;
            if (_calendarOnTop == true)
            {
                _calendarExpanded = false;
                ApplyExpanded(false);
            }

            Show();
            Slide(opening: true, fromCurrent: true);
        }

        /// <summary>סוגר פעם אחת בלבד (איבוד פוקוס, לחיצה בחוץ, Escape ולחיצה על הוידג'ט עשויים להגיע יחד).</summary>
        public void CloseOnce()
        {
            if (_closed || _closing)
            {
                return;
            }

            _closing = true;
            Slide(opening: false, fromCurrent: true);
        }

        /// <summary>
        /// סגירה בגלל איבוד פוקוס או לחיצה בחוץ. כשהסמן על הוידג'ט לא סוגרים מיד: הפוקוס עלול ללכת
        /// עוד לפני שהלחיצה מגיעה לוידג'ט, ואז הוא היה פותח את הלוח מחדש. ToggleZmanimPopup סוגר;
        /// ואם לא הגיעה לחיצה (למשל Alt+Tab כשהסמן שם) הלוח נסגר אחרי רגע.
        /// </summary>
        private void CloseFromOutside()
        {
            if (_closed || _closing)
            {
                return;
            }

            if (IsCursorOverWidget())
            {
                _widgetPressTimer.Start();
                return;
            }

            CloseOnce();
        }

        private bool IsCursorOverWidget() =>
            _additionalProtectedHandle != IntPtr.Zero
            && NativeMethods.GetCursorPos(out NativeMethods.POINT cursor)
            && NativeMethods.GetWindowRect(_additionalProtectedHandle, out RECT widget)
            && cursor.X >= widget.Left && cursor.X < widget.Right
            && cursor.Y >= widget.Top && cursor.Y < widget.Bottom;

        /// <summary>החלקה מאחורי שורת המשימות ואליה, כמו לוח השנה של Windows, בעקומות התנועה של Fluent.</summary>
        private void Slide(bool opening, bool fromCurrent)
        {
            _slideTimer.Stop();
            if (SlideHost.XamlRoot is null || Surface.ActualHeight <= 0 || !new UISettings().AnimationsEnabled)
            {
                OnSlideEnded();
                return;
            }

            TimeSpan duration = opening ? OpenDuration : CloseDuration;
            var hidden = new Vector3(0, (float)(Surface.ActualHeight + 2 * ShadowInset), 0);
            Compositor compositor = ElementCompositionPreview.GetElementVisual(SlideHost).Compositor;
            CompositionEasingFunction easing = opening
                ? compositor.CreateCubicBezierEasingFunction(new Vector2(0, 0), new Vector2(0, 1))
                : compositor.CreateCubicBezierEasingFunction(new Vector2(1, 0), new Vector2(1, 1));

            Vector3KeyFrameAnimation animation = compositor.CreateVector3KeyFrameAnimation();
            animation.Target = nameof(UIElement.Translation);
            animation.Duration = duration;
            if (!fromCurrent)
            {
                animation.InsertKeyFrame(0, hidden);
            }

            animation.InsertKeyFrame(1, opening ? Vector3.Zero : hidden, easing);

            ClipToWorkArea();
            SlideHost.StartAnimation(animation);
            SlideHost.Opacity = 1;

            // טיימר ולא CompositionScopedBatch: נסגר גם אם הרינדור נעצר (מסך כבוי)
            _slideTimer.Interval = duration + TimeSpan.FromMilliseconds(30);
            _slideTimer.Start();
        }

        /// <summary>בזמן התנועה לא מצייר מעל שורת המשימות.</summary>
        private void ClipToWorkArea()
        {
            double height = Root.ActualHeight;
            if (_widget is { } w)
            {
                RectInt32 work = WindowHelper.GetWorkAreaAt(new PointInt32((int)(w.Left + w.Width / 2), (int)w.Top));
                double visible = (work.Y + work.Height - AppWindow.Position.Y) / Root.XamlRoot.RasterizationScale;
                if (visible > Root.ActualHeight / 2)
                {
                    height = Math.Min(height, visible);
                }
            }

            Root.Clip = new RectangleGeometry { Rect = new Rect(0, 0, Root.ActualWidth, height) };
        }

        private void OnSlideEnded()
        {
            if (_closed)
            {
                return;
            }

            if (_closing)
            {
                Close();
                return;
            }

            Root.Clip = null;
            SlideHost.Opacity = 1;
            UpdateClickRegion();
        }

        private void Root_Loaded(object sender, RoutedEventArgs e)
        {
            if (Root.XamlRoot is { } xamlRoot)
            {
                _lastScale = xamlRoot.RasterizationScale;
                xamlRoot.Changed -= XamlRoot_Changed;
                xamlRoot.Changed += XamlRoot_Changed;
            }

            UpdateClickRegion();
            if (!_closing)
            {
                Slide(opening: true, fromCurrent: false);
            }

            // בלי פוקוס המקלדת לא מגיעה לחלון (Escape); Pointer כדי שלא תוצג מסגרת מיקוד
            ExpandButton.Focus(FocusState.Pointer);
        }

        /// <summary>מעבר למסך עם DPI אחר (או שינוי קנה המידה): ממקמים מחדש ומעדכנים את אזור הלחיצה.</summary>
        private void XamlRoot_Changed(XamlRoot sender, XamlRootChangedEventArgs args)
        {
            if (_closed || sender.RasterizationScale == _lastScale)
            {
                return;
            }

            _lastScale = sender.RasterizationScale;
            if (_widget is null)
            {
                WindowHelper.ResizeClientDip(this, PopupWidth, DefaultHeight);
            }
            else
            {
                ApplyPlacement();
            }

            UpdateClickRegion();
        }

        private void SettingsService_SettingsChanged(object? sender, EventArgs e)
        {
            // השמירה עשויה להגיע מחוט אחר; אם התור כבר נסגר (יציאה) אין מה לעדכן
            _ = DispatcherQueue.TryEnqueue(() =>
            {
                if (_closed)
                {
                    return;
                }

                _location = SettingsService.BuildLocation();
                ApplyCalendarMode(SettingsService.Current.ZmanimPopupCalendarMode);
                ApplySectionOrder(SettingsService.Current.ZmanimPopupCalendarOnTop);
                RefreshDisplay();
            });
        }

        /// <summary>
        /// שני סדרים: זמני היום למעלה ולוח השנה מתחת, כשכפתור החץ מכווץ את הזמנים; או לוח השנה למעלה,
        /// והוא שנפתח בכפתור החץ, כך שלחיצה על הוידג'ט מציגה רק את זמני היום. השורה הגמישה (*) תמיד
        /// של הזמנים, כי הם נגללים, והקו המפריד בתחתית החלק העליון.
        /// </summary>
        internal void ApplySectionOrder(bool calendarOnTop)
        {
            AppSettings settings = SettingsService.Current;
            bool expanded = calendarOnTop ? _calendarExpanded : settings.ZmanimPopupZmanimExpanded;
            if (_calendarOnTop == calendarOnTop)
            {
                ApplyExpanded(expanded);
                return;
            }

            // החלק שהיה מתקפל חוזר להיות גלוי במלואו
            _expandStoryboard?.Stop();
            _expandStoryboard = null;
            ResetSectionLayout();
            CollapsibleSection.Visibility = Visibility.Visible;

            _calendarOnTop = calendarOnTop;
            _expanded = null;
            // לוח שנה, קוביית התאריך, זמנים; או קוביית התאריך, זמנים, לוח שנה
            Grid.SetRow(HeaderHost, calendarOnTop ? 1 : 0);
            Grid.SetRow(ZmanimHost, calendarOnTop ? 2 : 1);
            Grid.SetRow(CalendarHost, calendarOnTop ? 0 : 2);
            UpperSectionRow.Height = calendarOnTop ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
            LowerSectionRow.Height = calendarOnTop ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;
            ZmanimSection.BorderThickness = calendarOnTop ? new Thickness(0) : new Thickness(0, 0, 0, 1);
            CalendarSection.BorderThickness = calendarOnTop ? new Thickness(0, 0, 0, 1) : new Thickness(0);
            ApplyExpanded(expanded);
        }

        /// <summary>החלק שכפתור החץ פותח וסוגר: זמני היום, או לוח השנה כשהוא למעלה.</summary>
        private FrameworkElement CollapsibleHost => _calendarOnTop == true ? CalendarHost : ZmanimHost;

        private FrameworkElement CollapsibleSection => _calendarOnTop == true ? CalendarSection : ZmanimSection;

        /// <summary>מציג את מצב התצוגה בכפתורים ובלוח, בלי לשמור.</summary>
        private void ApplyCalendarMode(CalendarDisplayMode mode)
        {
            HebrewDatePicker.SetHebrewLeads(SettingsService.Current.ZmanimPopupHebrewCalendarLeads);

            // הלוח קודם, כדי ש-CalendarModeRadio_Checked יזהה שאין שינוי ולא ישמור
            if (HebrewDatePicker.DisplayMode != mode)
            {
                HebrewDatePicker.SetMode(mode);
            }

            BothModeRadio.IsChecked = mode == CalendarDisplayMode.Both;
            HebrewModeRadio.IsChecked = mode == CalendarDisplayMode.Hebrew;
            GregorianModeRadio.IsChecked = mode == CalendarDisplayMode.Gregorian;
        }

        private void CalendarModeRadio_Checked(object sender, RoutedEventArgs e)
        {
            CalendarDisplayMode mode = ReferenceEquals(sender, HebrewModeRadio) ? CalendarDisplayMode.Hebrew
                : ReferenceEquals(sender, GregorianModeRadio) ? CalendarDisplayMode.Gregorian
                : CalendarDisplayMode.Both;

            // גם הצבה מהקוד מפעילה Checked; שומרים רק שינוי אמיתי
            if (HebrewDatePicker is null || HebrewDatePicker.DisplayMode == mode)
            {
                return;
            }

            HebrewDatePicker.SetMode(mode);
            UpdateHeaderDate();
            AppSettings settings = SettingsService.Current;
            settings.ZmanimPopupCalendarMode = mode;
            SettingsService.Save(settings);
        }

        /// <summary>מציג או מסתיר את החלק המתקפל ומעדכן את חץ הכפתור (מטה = מכווץ).</summary>
        private void ApplyExpanded(bool expanded, bool animate = false)
        {
            // השמירה של לחיצה חוזרת לכאן דרך SettingsChanged, ואסור לה לקטוע את האנימציה
            if (_expanded == expanded)
            {
                return;
            }

            _expanded = expanded;
            if (animate && SlideHost.XamlRoot is not null && new UISettings().AnimationsEnabled)
            {
                AnimateExpand(expanded);
            }
            else
            {
                FinishExpand();
            }

            string what = _calendarOnTop == true ? "לוח השנה" : "זמני היום";
            string tip = expanded ? $"הסתרת {what}" : $"הצגת {what}";
            // לוח השנה העליון נפתח כלפי מעלה, ולכן החץ הפוך
            bool pointUp = _calendarOnTop == true ? !expanded : expanded;
            ExpandButton.Content = pointUp ? "\uE70E" : "\uE70D";
            ToolTipService.SetToolTip(ExpandButton, tip);
            AutomationProperties.SetName(ExpandButton, tip);
        }

        /// <summary>הגובה גדל או קטן והחלק נחשף במקומו, בלי לזוז; בלחיצה חוזרת ממשיך מהגובה הנוכחי.</summary>
        private void AnimateExpand(bool expanded)
        {
            FrameworkElement host = CollapsibleHost;
            FrameworkElement section = CollapsibleSection;
            double from = section.Visibility == Visibility.Visible ? host.ActualHeight : 0;
            double opacity = section.Visibility == Visibility.Visible ? section.Opacity : 0;

            // מדידת הגובה המלא, עם רשימה בכפולות של שורה
            _expandStoryboard?.Stop();
            _expandStoryboard = null;
            ResetSectionLayout();
            section.Visibility = Visibility.Visible;
            UpdateHeaderCorners();
            Root.UpdateLayout();
            SnapZmanimListHeight();
            Root.UpdateLayout();
            double full = host.ActualHeight;

            section.Height = full;
            section.VerticalAlignment = VerticalAlignment.Bottom;
            host.Height = from;
            Root.UpdateLayout();

            var storyboard = new Storyboard();
            AddAnimation(storyboard, host, "Height", from, expanded ? full : 0);
            AddAnimation(storyboard, section, "Opacity", opacity, expanded ? 1 : 0);
            storyboard.Completed += (_, _) =>
            {
                if (ReferenceEquals(_expandStoryboard, storyboard) && !_closed)
                {
                    FinishExpand();
                }
            };

            _expandStoryboard = storyboard;
            UpdateClickRegion();
            storyboard.Begin();
        }

        private static void AddAnimation(Storyboard storyboard, DependencyObject target, string property, double from, double to)
        {
            // KeySpline לא ניתן לשיתוף בין אנימציות
            var easing = new KeySpline { ControlPoint1 = new Point(0, 0), ControlPoint2 = new Point(0, 1) };
            var animation = new DoubleAnimationUsingKeyFrames { EnableDependentAnimation = true };
            animation.KeyFrames.Add(new DiscreteDoubleKeyFrame { KeyTime = TimeSpan.Zero, Value = from });
            animation.KeyFrames.Add(new SplineDoubleKeyFrame { KeyTime = ExpandDuration, Value = to, KeySpline = easing });
            Storyboard.SetTarget(animation, target);
            Storyboard.SetTargetProperty(animation, property);
            storyboard.Children.Add(animation);
        }

        private void FinishExpand()
        {
            Storyboard? storyboard = _expandStoryboard;
            _expandStoryboard = null;
            CollapsibleSection.Visibility = _expanded == true ? Visibility.Visible : Visibility.Collapsed;
            UpdateHeaderCorners();
            ResetSectionLayout();
            storyboard?.Stop();
            SnapZmanimListHeight();
            UpdateClickRegion();
        }

        /// <summary>כשלוח השנה פתוח מעליה הקוביה באמצע החלונית, בלי פינות מעוגלות.</summary>
        private void UpdateHeaderCorners()
        {
            bool underCalendar = _calendarOnTop == true && CalendarSection.Visibility == Visibility.Visible;
            HeaderHost.CornerRadius = underCalendar ? new CornerRadius(0) : new CornerRadius(7, 7, 0, 0);
        }

        private void ResetSectionLayout()
        {
            FrameworkElement host = CollapsibleHost;
            FrameworkElement section = CollapsibleSection;
            host.Height = double.NaN;
            section.Height = double.NaN;
            section.VerticalAlignment = VerticalAlignment.Stretch;
            section.Opacity = 1;
        }

        private void ExpandButton_Click(object sender, RoutedEventArgs e)
        {
            bool expanded = _expanded != true;
            ApplyExpanded(expanded, animate: true);
            if (_calendarOnTop == true)
            {
                _calendarExpanded = expanded;
                return;
            }

            AppSettings settings = SettingsService.Current;
            settings.ZmanimPopupZmanimExpanded = expanded;
            SettingsService.Save(settings);
        }

        /// <summary>כותרת קצרה ("שבת י״ח כסלו", ובתצוגה לועזית "שבת 28 נובמבר"), ושורת מידע עם התאריך בלוח השני.</summary>
        private void UpdateHeaderDate()
        {
            string day = DayOfWeekNames[(int)_selectedDate.DayOfWeek].Replace("יום ", string.Empty);
            int hebrewYear = HebrewDateFormatter.Calendar.GetYear(_selectedDate);
            string hebrewShort = $"{HebrewGematria.FormatDay(HebrewDateFormatter.Calendar.GetDayOfMonth(_selectedDate))} " +
                HebrewDateFormatter.GetMonthName(HebrewDateFormatter.Calendar.GetMonth(_selectedDate), HebrewDateFormatter.Calendar.IsLeapYear(hebrewYear));
            // ב"עברי" וב"עברי ולועזי" התאריך הגדול עברי והקטן לועזי; ב"לועזי" להפך
            bool hebrewFirst = HebrewDatePicker.DisplayMode != CalendarDisplayMode.Gregorian;
            HeaderDateText.Text = hebrewFirst
                ? $"{day} {hebrewShort}"
                : $"{day} {_selectedDate.Day} {CalendarMonthBuilder.GetGregorianMonthName(_selectedDate.Month)}";

            string? parasha = ParashaService.GetParashaName(_selectedDate);
            string other = hebrewFirst ? FormatGregorianLong(_selectedDate) : HebrewDateFormatter.Format(_selectedDate).BottomLine;
            DayInfoText.Text = parasha is null ? other : $"{other} · פרשת {parasha}";
        }

        private void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            App.WidgetWindow?.OpenSettings();
        }

        /// <summary>
        /// ממקמת מעל הוידג'ט לפי היישור שבהגדרות. הארגומנטים בפיקסלים פיזיים; לקרוא לפני Show.
        /// </summary>
        public void PositionAboveWidget(double widgetLeft, double widgetTop, double widgetWidth, WidgetAttachSide? widgetEdgeSnapAlignment = null)
        {
            _widget = (widgetLeft, widgetTop, widgetWidth);
            _widgetEdgeSnapAlignment = widgetEdgeSnapAlignment;
            ApplyPlacement();
        }

        /// <summary>מחשבת ביחידות XAML של מסך הוידג'ט וממירה לפיקסלים לפי קנה המידה שלו.</summary>
        private void ApplyPlacement()
        {
            if (_widget is not { } w || _closed)
            {
                return;
            }

            double scale = GetWidgetScale();
            RectInt32 work = WindowHelper.GetWorkAreaAt(new PointInt32((int)(w.Left + w.Width / 2), (int)w.Top));

            double height = ComputeWindowHeight(w.Top / scale, work.Y / scale);
            double left = ComputeLeft(w.Left / scale, w.Width / scale, PopupWidth);
            double top = ComputePopupTop(w.Top / scale, height);

            WindowHelper.MoveAndResizeClient(this, new RectInt32(
                (int)Math.Round(left * scale),
                (int)Math.Round(top * scale),
                (int)Math.Ceiling(PopupWidth * scale),
                (int)Math.Ceiling(height * scale)));
        }

        /// <summary>קנה המידה של המסך שעליו הוידג'ט (החלון עצמו עוד לא בהכרח שם).</summary>
        private double GetWidgetScale()
        {
            if (_additionalProtectedHandle != IntPtr.Zero)
            {
                uint dpi = NativeMethods.GetDpiForWindow(_additionalProtectedHandle);
                if (dpi > 0)
                {
                    return dpi / 96.0;
                }
            }

            return WindowHelper.GetScale(this);
        }

        /// <summary>כל הגובה הפנוי מראש אזור העבודה ועד מעל הוידג'ט, כולל שולי הצל.</summary>
        internal static double ComputeWindowHeight(double widgetTop, double workAreaTop) =>
            Math.Max(MinWindowHeight, widgetTop - GapAboveWidget - workAreaTop - TopScreenMargin + 2 * ShadowInset);

        /// <summary>מיקום ה-Left של החלון לפי היישור הנוכחי, כולל קיזוז שולי הצל.</summary>
        private double ComputeLeft(double widgetLeft, double widgetWidth, double popupWidth)
        {
            ZmanimPopupAlignment alignment = SettingsService.Current.ZmanimPopupAlignment;

            if (alignment == ZmanimPopupAlignment.Auto)
            {
                alignment = _widgetEdgeSnapAlignment switch
                {
                    WidgetAttachSide.Right => ZmanimPopupAlignment.RightEdge,
                    WidgetAttachSide.Left => ZmanimPopupAlignment.LeftEdge,
                    _ => ZmanimPopupAlignment.Center,
                };
            }

            return ComputePopupLeft(alignment, widgetLeft, widgetWidth, popupWidth);
        }

        /// <summary>חישוב טהור של Left: המשטח הנראה (בלי שולי הצל) מיושר לוידג'ט.</summary>
        internal static double ComputePopupLeft(ZmanimPopupAlignment alignment, double widgetLeft, double widgetWidth, double popupWidth)
        {
            return alignment switch
            {
                ZmanimPopupAlignment.RightEdge => widgetLeft + widgetWidth - popupWidth + ShadowInset,
                ZmanimPopupAlignment.LeftEdge => widgetLeft - ShadowInset,
                _ => widgetLeft + (widgetWidth / 2.0) - (popupWidth / 2.0),
            };
        }

        /// <summary>חישוב טהור של Top: תחתית המשטח הנראה נמצאת GapAboveWidget פיקסלים מעל הוידג'ט.</summary>
        internal static double ComputePopupTop(double widgetTop, double popupHeight) =>
            widgetTop - popupHeight + ShadowInset - GapAboveWidget;

        /// <summary>
        /// אזור החלון מוגבל למשטח ולשולי הצל, כך שלחיצה באזור השקוף שמעליו מגיעה לחלון שמתחת (בכל תהליך).
        /// </summary>
        private void UpdateClickRegion()
        {
            if (_closed || Root.XamlRoot is not { } xamlRoot || Surface.ActualHeight <= 0)
            {
                return;
            }

            double scale = xamlRoot.RasterizationScale;
            SizeInt32 size = AppWindow.Size;
            double surfaceTop = Surface.TransformToVisual(SlideHost).TransformPoint(new Point(0, 0)).Y;

            // בזמן ההרחבה כל החלון באזור, כדי לא לעדכן אותו בכל פריים
            int top = _expandStoryboard is not null ? 0 : Math.Clamp((int)Math.Floor((surfaceTop - ShadowInset) * scale), 0, size.Height);
            if (top == _regionTop && size.Width == _regionSize.Width && size.Height == _regionSize.Height)
            {
                return;
            }

            _regionTop = top;
            _regionSize = size;

            IntPtr region = CreateRectRgn(0, top, size.Width, size.Height);
            if (region == IntPtr.Zero)
            {
                return;
            }

            // אחרי הצלחה המערכת אחראית לאזור; רק בכישלון משחררים אותו כאן
            if (SetWindowRgn(WindowHelper.GetHwnd(this), region, true) == 0)
            {
                _ = DeleteObject(region);
            }
        }

        /// <summary>רשימה שנגללת נחתכת בין שורות ולא באמצע שורה: הגובה בכפולות של שורה.
        /// המקום הפנוי = גובה הרשימה ועוד מה שנשאר בחלון מעל המשטח.</summary>
        private void SnapZmanimListHeight()
        {
            if (_closed || _expandStoryboard is not null || ZmanimSection.Visibility != Visibility.Visible || Surface.ActualHeight <= 0)
            {
                return;
            }

            double slack = Math.Max(0, Root.ActualHeight - Surface.Margin.Top - Surface.Margin.Bottom - Surface.ActualHeight);
            double snapped = Math.Floor((ZmanimList.ActualHeight + slack) / ZmanRowHeight) * ZmanRowHeight;
            if (snapped > 0 && snapped != ZmanimList.MaxHeight)
            {
                ZmanimList.MaxHeight = snapped;
            }
        }

        private void RefreshDisplay()
        {
            DateTime today = AppTimeService.Today();

            string? holidayName = HolidayCalendar.GetDisplayText(_selectedDate, HolidayDisplayContext.Popup);
            HolidayHeaderText.Text = holidayName ?? string.Empty;
            HolidayChip.Visibility = holidayName is null ? Visibility.Collapsed : Visibility.Visible;

            IReadOnlyList<ZmanEntry> zmanim = ZmanimCalendar.Calculate(
                    _selectedDate, _location,
                    ZmanimOptions.FromSettings(SettingsService.Current))
                .Where(z => SettingsService.Current.IsZmanVisible(z.Key))
                .ToList();

            // הזמן הקרוב מסומן רק ביום הנוכחי: הראשון שעוד לא הגיע
            ZmanEntry? nextEntry = null;
            if (_selectedDate.Date == today)
            {
                DateTime now = AppTimeService.Now();
                nextEntry = zmanim.FirstOrDefault(z => z.Time.HasValue && z.Time.Value > now);
            }

            ZmanimList.ItemsSource = zmanim.Select(entry => ZmanDisplayItem.From(entry, isNext: entry == nextEntry)).ToList();

            TodayButton.Visibility = _selectedDate.Date != today ? Visibility.Visible : Visibility.Collapsed;

            UpdateHeaderDate();
            HebrewDatePicker.ShowMonthContaining(_selectedDate);
        }

        /// <summary>"5 באוקטובר 2026".</summary>
        internal static string FormatGregorianLong(DateTime date) =>
            $"{date.Day} ב{CalendarMonthBuilder.GetGregorianMonthName(date.Month)} {date.Year.ToString(HebrewCulture)}";

        private void TodayButton_Click(object sender, RoutedEventArgs e) => MoveToDate(AppTimeService.Today());

        private void MoveToDate(DateTime date)
        {
            if (!CalendarMonthBuilder.IsSupported(date))
            {
                return;
            }

            _selectedDate = date.Date;
            RefreshDisplay();
        }

        private void HebrewDatePicker_DateSelected(object? sender, DateTime pickedDate)
        {
            if (pickedDate.Date != _selectedDate.Date)
            {
                _selectedDate = pickedDate.Date;
                RefreshDisplay();
            }
        }

        private void Root_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Escape)
            {
                CloseOnce();

                e.Handled = true;
            }
        }

        private void ZmanimPopup_Activated(object sender, WindowActivatedEventArgs args)
        {
            // התנהגות פופ-אפ רגילה: נסגר כשלוחצים במקום אחר
            if (args.WindowActivationState == WindowActivationState.Deactivated)
            {
                CloseFromOutside();
            }
            else
            {
                _widgetPressTimer.Stop();
            }
        }

        [LibraryImport("gdi32.dll")]
        private static partial IntPtr CreateRectRgn(int left, int top, int right, int bottom);

        [LibraryImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool DeleteObject(IntPtr handle);

        [LibraryImport("user32.dll")]
        private static partial int SetWindowRgn(IntPtr hwnd, IntPtr region, [MarshalAs(UnmanagedType.Bool)] bool redraw);
    }
}
