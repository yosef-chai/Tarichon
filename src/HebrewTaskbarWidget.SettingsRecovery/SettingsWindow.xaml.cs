using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using HebrewTaskbarWidget.Controls;
using HebrewTaskbarWidget.Models;
using HebrewTaskbarWidget.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Devices.Geolocation;
using Windows.Foundation;

namespace HebrewTaskbarWidget
{
    /// <summary>
    /// פאנל ההגדרות המלא. עובדים על עותק של ההגדרות, ושומרים רק ב"שמירה"/"החלה",
    /// כדי ש"ביטול" באמת יבטל.
    /// </summary>
    public sealed partial class SettingsWindow : Window
    {
        /// <summary>ערים מוגדרות מראש (מרכז העיר בקירוב; מספיק לזמני היום). אזור זמן בפורמט של Windows.</summary>
        private static readonly (string Name, double Lat, double Lng, double Elevation, string TimeZoneId)[] LocationPresets =
        {
            // --- ישראל ---
            ("ירושלים", 31.7683, 35.2137, 754, "Israel Standard Time"),
            ("תל אביב - יפו", 32.0853, 34.7818, 5, "Israel Standard Time"),
            ("חיפה", 32.7940, 34.9896, 100, "Israel Standard Time"),
            ("ראשון לציון", 31.9730, 34.7925, 30, "Israel Standard Time"),
            ("פתח תקווה", 32.0878, 34.8878, 54, "Israel Standard Time"),
            ("אשדוד", 31.8044, 34.6553, 30, "Israel Standard Time"),
            ("נתניה", 32.3215, 34.8532, 35, "Israel Standard Time"),
            ("באר שבע", 31.2530, 34.7915, 280, "Israel Standard Time"),
            ("בני ברק", 32.0807, 34.8338, 30, "Israel Standard Time"),
            ("חולון", 32.0117, 34.7735, 30, "Israel Standard Time"),
            ("רמת גן", 32.0684, 34.8248, 35, "Israel Standard Time"),
            ("אשקלון", 31.6688, 34.5715, 45, "Israel Standard Time"),
            ("רחובות", 31.8928, 34.8113, 65, "Israel Standard Time"),
            ("בת ים", 32.0171, 34.7502, 15, "Israel Standard Time"),
            ("כפר סבא", 32.1750, 34.9070, 65, "Israel Standard Time"),
            ("הרצליה", 32.1663, 34.8436, 30, "Israel Standard Time"),
            ("חדרה", 32.4340, 34.9196, 20, "Israel Standard Time"),
            ("מודיעין-מכבים-רעות", 31.8969, 35.0095, 230, "Israel Standard Time"),
            ("נצרת", 32.7021, 35.2978, 350, "Israel Standard Time"),
            ("לוד", 31.9515, 34.8898, 60, "Israel Standard Time"),
            ("רמלה", 31.9286, 34.8656, 90, "Israel Standard Time"),
            ("רעננה", 32.1847, 34.8706, 45, "Israel Standard Time"),
            ("גבעתיים", 32.0723, 34.8107, 40, "Israel Standard Time"),
            ("אילת", 29.5577, 34.9519, 10, "Israel Standard Time"),
            ("טבריה", 32.7940, 35.5305, -200, "Israel Standard Time"),
            ("צפת", 32.9646, 35.4960, 900, "Israel Standard Time"),
            ("בית שמש", 31.7452, 34.9887, 300, "Israel Standard Time"),
            ("קריית גת", 31.6100, 34.7642, 130, "Israel Standard Time"),
            ("נהריה", 33.0100, 35.0989, 5, "Israel Standard Time"),
            ("עכו", 32.9280, 35.0817, 5, "Israel Standard Time"),
            ("עפולה", 32.6076, 35.2897, 60, "Israel Standard Time"),
            ("כרמיאל", 32.9186, 35.2952, 220, "Israel Standard Time"),
            ("קריית שמונה", 33.2075, 35.5697, 150, "Israel Standard Time"),
            ("אריאל", 32.1058, 35.1749, 550, "Israel Standard Time"),
            ("ביתר עילית", 31.6969, 35.1122, 780, "Israel Standard Time"),
            ("אלעד", 32.0500, 34.9500, 100, "Israel Standard Time"),
            ("מודיעין עילית", 31.9319, 35.0472, 280, "Israel Standard Time"),
            ("מעלה אדומים", 31.7728, 35.2975, 490, "Israel Standard Time"),
            ("אום אל-פחם", 32.5169, 35.1531, 450, "Israel Standard Time"),
            ("דימונה", 31.0689, 35.0325, 585, "Israel Standard Time"),

            // --- חוץ לארץ ---
            ("ניו יורק, ארה״ב", 40.7128, -74.0060, 10, "Eastern Standard Time"),
            ("לוס אנג'לס, ארה״ב", 34.0522, -118.2437, 71, "Pacific Standard Time"),
            ("מיאמי, ארה״ב", 25.7617, -80.1918, 2, "Eastern Standard Time"),
            ("שיקגו, ארה״ב", 41.8781, -87.6298, 180, "Central Standard Time"),
            ("טורונטו, קנדה", 43.6532, -79.3832, 76, "Eastern Standard Time"),
            ("מונטריאול, קנדה", 45.5019, -73.5674, 36, "Eastern Standard Time"),
            ("לונדון, אנגליה", 51.5074, -0.1278, 11, "GMT Standard Time"),
            ("מנצ'סטר, אנגליה", 53.4808, -2.2426, 38, "GMT Standard Time"),
            ("פריז, צרפת", 48.8566, 2.3522, 35, "Romance Standard Time"),
            ("אנטוורפן, בלגיה", 51.2194, 4.4025, 8, "Romance Standard Time"),
            ("מוסקבה, רוסיה", 55.7558, 37.6173, 156, "Russian Standard Time"),
            ("יוהנסבורג, דרום אפריקה", -26.2041, 28.0473, 1753, "South Africa Standard Time"),
            ("בואנוס איירס, ארגנטינה", -34.6037, -58.3816, 25, "Argentina Standard Time"),
            ("מלבורן, אוסטרליה", -37.8136, 144.9631, 31, "AUS Eastern Standard Time"),
            ("סידני, אוסטרליה", -33.8688, 151.2093, 3, "AUS Eastern Standard Time"),
        };

        // אינדקסי העמודים לפי הסדר בתפריט הניווט
        public const int WidgetTabIndex = 0;
        public const int CalendarTabIndex = 1;
        public const int ZmanimTabIndex = 2;
        public const int NotificationsTabIndex = 3;
        public const int DesktopTabIndex = 4;
        public const int GeneralTabIndex = 5;
        public const int AboutTabIndex = 6;

        private AppSettings _working;
        private bool _isLoading;

        /// <summary>"צמצום הרווח" סומן בחלון הזה; Explorer מופעל מחדש רק בשמירה, ורק אם נשאר מסומן.</summary>
        private bool _reduceGapRestartPendingOnSave;

        /// <summary>המיקום השמור נקבע בגרירה; נשמר כמו שהוא עד שהמשתמש נוגע בהגדרות המרחק.</summary>
        private bool _freeDragPreserved;

        // התאריך והשעה שהוצגו בשעון הידני בטעינה, לזיהוי עריכה
        private DateTime? _loadedManualDate;
        private string _loadedManualTimeText = string.Empty;

        // הגדרות המיקום נערכו כאן, ולכן גוברות על גרירה שקרתה בינתיים
        private bool _positionTouched;
        private readonly List<ZmanRuleRow> _zmanRuleRows = new();

        /// <summary>עותק עבודה של ההתראות המתקדמות; נשמר רק בשמירה הראשית.</summary>
        private List<AdvancedNotificationRule> _workingAdvancedRules = new();

        /// <summary>ההתראה המתקדמת שבעריכה (null = התראה חדשה).</summary>
        private string? _editingAdvancedRuleId;

        private sealed class ZmanRuleRow
        {
            public required string ZmanName { get; init; }
            public required CheckBox EnabledCheckBox { get; init; }
            public required TextBox MinutesTextBox { get; init; }
            public required ComboBox SoundComboBox { get; init; }
            public required ToggleButton TestToggle { get; init; }
        }

        // עותקי עבודה של סדר הפריטים בשולחן העבודה ושל "האם להציג" לכל פריט
        private List<string> _workingOverlayOrder = new();
        private Dictionary<string, bool> _overlayShowState = new();

        private static readonly Dictionary<string, string> OverlayItemLabels = new()
        {
            ["Time"] = "שעה",
            ["DayParasha"] = "יום ופרשת שבוע",
            ["HebrewDate"] = "תאריך עברי מלא",
            ["GregorianDate"] = "תאריך לועזי",
            ["Holiday"] = "מועדים",
        };

        private readonly ScrollViewer[] _pages;
        private CancellationTokenSource? _updateDownloadCts;

        /// <summary>פותח את פאנל ההגדרות על העמוד initialTabIndex.</summary>
        public SettingsWindow(int initialTabIndex = 0)
        {
            InitializeComponent();
            AdaptClockCards(WindowsClockVisibilityService.GetMode());
            _pages = new[]
            {
                WidgetTabScrollViewer, CalendarTabScrollViewer, ZmanimTabScrollViewer, NotificationsTabScrollViewer,
                DesktopTabScrollViewer, GeneralTabScrollViewer, AboutTabScrollViewer,
            };

            InitializeWindowChrome();
            foreach (ScrollViewer page in _pages)
            {
                page.SizeChanged += (_, _) => UpdatePagePadding(page);
            }

            // אירוע סטטי: חובה להסיר בסגירה, אחרת החלון לא משתחרר
            UpdateService.AvailableUpdateChanged += OnAvailableUpdateChanged;

            BuildLocationPresetItems();
            FitComboBoxWidthToContent(OverlayPositionComboBox, OverlayPositionComboBox.Items.OfType<ComboBoxItem>().Select(i => i.Content?.ToString() ?? string.Empty));
            FitComboBoxWidthToContent(NotificationToastPositionComboBox, NotificationToastPositionComboBox.Items.OfType<ComboBoxItem>().Select(i => i.Content?.ToString() ?? string.Empty));

            foreach (ZmanCalculationMethod method in ZmanimMethods.All)
            {
                ZmanCalculationMethodComboBox.Items.Add(new ComboBoxItem { Content = ZmanimMethods.Label(method) });
            }

            _working = CloneSettings(SettingsService.Current);
            LoadFromSettings(_working);

            TimeMaskTextBoxBehavior.Attach(ManualTimeTextBox);
            TimeMaskTextBoxBehavior.Attach(AdvancedRuleMinutesTextBox);

            ConfigureAccordionGroups();

            string version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
            AboutVersionText.Text = $"תאריכון - גרסה {version}";

            InitializeNavigationAndSearch();
            SelectTab(initialTabIndex >= 0 && initialTabIndex < _pages.Length ? initialTabIndex : 0);
        }

        /// <summary>קופץ לעמוד מסוים כשהחלון כבר פתוח.</summary>
        public void SelectTab(int tabIndex)
        {
            if (tabIndex < 0 || tabIndex >= NavView.MenuItems.Count)
            {
                return;
            }

            NavView.SelectedItem = NavView.MenuItems[tabIndex];
            ShowPage(tabIndex);
        }

        private static AppSettings CloneSettings(AppSettings source)
        {
            return new AppSettings
            {
                ShowWidget = source.ShowWidget,
                PositionMode = source.PositionMode,
                CustomOffsetSide = source.CustomOffsetSide,
                CustomOffsetPixels = source.CustomOffsetPixels,
                LockWidgetPosition = source.LockWidgetPosition,
                LockOverlayPosition = source.LockOverlayPosition,
                FreeDragLeft = source.FreeDragLeft,
                FreeDragTop = source.FreeDragTop,
                ShowTopLine = source.ShowTopLine,
                ShowBottomLine = source.ShowBottomLine,
                SwapLineOrder = source.SwapLineOrder,
                UseCustomFont = source.UseCustomFont,
                FontFamilyName = source.FontFamilyName,
                FontSize = source.FontSize,
                UseCustomTextColor = source.UseCustomTextColor,
                CustomTextColorHex = source.CustomTextColorHex,
                ZmanimPopupAlignment = source.ZmanimPopupAlignment,
                ZmanimPopupCalendarOnTop = source.ZmanimPopupCalendarOnTop,
                ZmanimPopupHebrewCalendarLeads = source.ZmanimPopupHebrewCalendarLeads,
                StartWithWindows = source.StartWithWindows,
                CheckForUpdates = source.CheckForUpdates,
                HideWindowsClock = source.HideWindowsClock,
                HideWindowsClockReduceGap = source.HideWindowsClockReduceGap,
                ExplorerAutoLaunchMode = source.ExplorerAutoLaunchMode,
                ShowGregorianClock = source.ShowGregorianClock,
                GregorianClockSide = source.GregorianClockSide,
                ShowGregorianSeparator = source.ShowGregorianSeparator,
                GregorianDateFormat = source.GregorianDateFormat,
                ShowHolidayPanel = source.ShowHolidayPanel,
                HolidayPanelSide = source.HolidayPanelSide,
                ShowHolidaySeparator = source.ShowHolidaySeparator,
                Holidays = (source.Holidays ?? new HolidaySettings()).Clone(),
                UseCustomBackgroundColor = source.UseCustomBackgroundColor,
                WidgetBackgroundColorHex = source.WidgetBackgroundColorHex,
                WidgetBackgroundOpacity = source.WidgetBackgroundOpacity,
                UseWidgetBorder = source.UseWidgetBorder,
                WidgetBorderColorHex = source.WidgetBorderColorHex,
                WidgetBorderThickness = source.WidgetBorderThickness,
                LocationName = source.LocationName,
                Latitude = source.Latitude,
                Longitude = source.Longitude,
                ElevationMeters = source.ElevationMeters,
                TimeZoneId = source.TimeZoneId,
                HebrewDayChangeMode = source.HebrewDayChangeMode,
                CandleLightingMinutesBeforeSunset = source.CandleLightingMinutesBeforeSunset,
                TzeitHakochavimMinutesAfterSunset = source.TzeitHakochavimMinutesAfterSunset,
                DefaultZmanCalculationMethod = source.DefaultZmanCalculationMethod,
                CandleLightingByLuach = source.CandleLightingByLuach,
                RoundZmanimLechumra = source.RoundZmanimLechumra,
                ZmanCustomizations = source.ZmanCustomizations.Select(c => new ZmanCustomization
                {
                    BaseZmanName = c.BaseZmanName,
                    CustomName = c.CustomName,
                    MethodOverride = c.MethodOverride,
                }).ToList(),
                ZmanDuplicateRows = source.ZmanDuplicateRows.Select(d => new ZmanDuplicateRow
                {
                    Id = d.Id,
                    BaseZmanName = d.BaseZmanName,
                    CustomName = d.CustomName,
                    Method = d.Method,
                }).ToList(),
                VisibleZmanNames = source.VisibleZmanNames is null ? null : new List<string>(source.VisibleZmanNames),
                UseManualDateTime = source.UseManualDateTime,
                ManualDateTimeBaseTicks = source.ManualDateTimeBaseTicks,
                ManualDateTimeSetAtUtcTicks = source.ManualDateTimeSetAtUtcTicks,
                Use12HourFormat = source.Use12HourFormat,
                ShowSecondsInTime = source.ShowSecondsInTime,
                NotificationsEnabled = source.NotificationsEnabled,
                DisableNotificationsOnShabbatAndChagim = source.DisableNotificationsOnShabbatAndChagim,
                NotificationShowPopup = source.NotificationShowPopup,
                NotificationToastDurationSeconds = source.NotificationToastDurationSeconds,
                SnoozeDurationMinutes = source.SnoozeDurationMinutes,
                NotificationToastPositionMode = source.NotificationToastPositionMode,
                NotificationToastCustomX = source.NotificationToastCustomX,
                NotificationToastCustomY = source.NotificationToastCustomY,
                NotificationPlaySound = source.NotificationPlaySound,
                NotificationSoundSource = source.NotificationSoundSource,
                NotificationFixedSoundName = source.NotificationFixedSoundName,
                NotificationCustomSoundPath = source.NotificationCustomSoundPath,
                NotificationVoiceKitFolderName = source.NotificationVoiceKitFolderName,
                ZmanNotificationRules = source.ZmanNotificationRules.Select(CloneZmanRule).ToList(),
                AdvancedNotificationRules = source.AdvancedNotificationRules.Select(CloneAdvancedRule).ToList(),
                ZmanimPopupCalendarMode = source.ZmanimPopupCalendarMode,
                ZmanimPopupZmanimExpanded = source.ZmanimPopupZmanimExpanded,
                OverlayEnabled = source.OverlayEnabled,
                OverlayShowTime = source.OverlayShowTime,
                OverlayShowGregorianDate = source.OverlayShowGregorianDate,
                OverlayShowHebrewDate = source.OverlayShowHebrewDate,
                OverlayShowDayAndParasha = source.OverlayShowDayAndParasha,
                OverlayShowHoliday = source.OverlayShowHoliday,
                OverlayPositionMode = source.OverlayPositionMode,
                OverlayCustomX = source.OverlayCustomX,
                OverlayCustomY = source.OverlayCustomY,
                OverlayFontFamilyName = source.OverlayFontFamilyName,
                OverlayFontSize = source.OverlayFontSize,
                OverlayTextColorHex = source.OverlayTextColorHex,
                OverlayAlwaysOnTop = source.OverlayAlwaysOnTop,
                OverlayTimeStyle = CloneOverlayItemStyle(source.OverlayTimeStyle),
                OverlayGregorianDateStyle = CloneOverlayItemStyle(source.OverlayGregorianDateStyle),
                OverlayHebrewDateStyle = CloneOverlayItemStyle(source.OverlayHebrewDateStyle),
                OverlayDayParashaStyle = CloneOverlayItemStyle(source.OverlayDayParashaStyle),
                OverlayHolidayStyle = CloneOverlayItemStyle(source.OverlayHolidayStyle),
                OverlayItemOrder = new List<string>(source.OverlayItemOrder),
            };
        }

        private static ZmanNotificationRule CloneZmanRule(ZmanNotificationRule source) => new()
        {
            ZmanName = source.ZmanName,
            Enabled = source.Enabled,
            MinutesBefore = source.MinutesBefore,
            SoundOverridePath = source.SoundOverridePath,
            SoundOverrideFixedName = source.SoundOverrideFixedName,
            SoundOverrideUseVoice = source.SoundOverrideUseVoice,
        };

        private static AdvancedNotificationRule CloneAdvancedRule(AdvancedNotificationRule source) => new()
        {
            Id = source.Id,
            ZmanName = source.ZmanName,
            MinutesBefore = source.MinutesBefore,
            Enabled = source.Enabled,
            ShowPopup = source.ShowPopup,
            ToastDurationSeconds = source.ToastDurationSeconds,
            PlaySound = source.PlaySound,
            SoundSource = source.SoundSource,
            SoundPath = source.SoundPath,
            FixedSoundName = source.FixedSoundName,
            VoiceKitFolderName = source.VoiceKitFolderName,
        };

        private static OverlayItemStyle CloneOverlayItemStyle(OverlayItemStyle source) => new()
        {
            UseCustomStyle = source.UseCustomStyle,
            FontFamilyName = source.FontFamilyName,
            FontSize = source.FontSize,
            ColorHex = source.ColorHex,
        };

        /// <summary>ממלא את רשימת הערים, ובסוף "מותאם אישית..." (אינדקס מחוץ למערך = מותאם אישית).</summary>
        private void BuildLocationPresetItems()
        {
            LocationPresetComboBox.Items.Clear();
            foreach ((string name, _, _, _, _) in LocationPresets)
            {
                LocationPresetComboBox.Items.Add(new ComboBoxItem { Content = name });
            }

            LocationPresetComboBox.Items.Add(new ComboBoxItem { Content = "מותאם אישית..." });
            FitComboBoxWidthToContent(LocationPresetComboBox, LocationPresets.Select(p => p.Name).Append("מותאם אישית..."));
        }

        /// <summary>רוחב מינימלי לפי הפריט הארוך ביותר, כדי שהרשימה לא תימתח לכל הרוחב וגם לא תיחתך.</summary>
        private static void FitComboBoxWidthToContent(ComboBox combo, IEnumerable<string> itemTexts)
        {
            double maxTextWidth = 0;
            foreach (string text in itemTexts)
            {
                var probe = new TextBlock { Text = text ?? string.Empty, FontSize = combo.FontSize, FontFamily = combo.FontFamily };
                probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                maxTextWidth = Math.Max(maxTextWidth, probe.DesiredSize.Width);
            }

            // ריפוד פנימי ועמודת החץ של ComboBox
            combo.MinWidth = Math.Ceiling(maxTextWidth) + 64;
        }

        // תגיות קבועות לפריטי תיבת בחירת הצליל
        private const string SoundComboDefaultTag = "__default__";
        private const string SoundComboVoiceTag = "__voice__";
        private const string SoundComboBrowseTag = "__browse__";
        private const string SoundComboFilePrefix = "file:";

        /// <summary>שורה לכל זמן גלוי ברשימת ההתראות: הפעלה, זמן לפני, צליל מיוחד ונסוי.</summary>
        private void BuildZmanRulesPanel()
        {
            _zmanRuleRows.Clear();
            ZmanimRulesPanel.Children.Clear();
            ZmanimRulesPanel.RowDefinitions.Clear();
            ZmanimRulesPanel.ColumnDefinitions.Clear();
            // עמודת השם ברוחב השם הארוך ביותר, כך שכל השורות מיושרות
            foreach (GridLength width in new[] { GridLength.Auto, new GridLength(10), new GridLength(72), new GridLength(12), new GridLength(170), new GridLength(8), GridLength.Auto })
            {
                ZmanimRulesPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            }

            IEnumerable<ZmanEntry> visibleEntries = ComputeZmanEntriesForSettingsUi()
                .Where(entry => !_zmanVisibilityCheckBoxes.TryGetValue(entry.Key, out CheckBox? visibilityBox) || visibilityBox.IsChecked == true);

            int rowIndex = 0;
            foreach (ZmanEntry entry in visibleEntries)
            {
                ZmanimRulesPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                var checkBox = new CheckBox { Content = entry.DisplayName, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 0, 2) };
                var minutesBox = new TextBox { VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center };
                ToolTipService.SetToolTip(minutesBox, "זמן לפני, בתבנית שעות:דקות (למשל 0:10 או 1:15)");
                TimeMaskTextBoxBehavior.Attach(minutesBox);

                var soundCombo = new ComboBox { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Stretch };
                BuildSoundComboBoxItems(soundCombo);

                var testToggle = new ToggleButton
                {
                    Content = "נסוי",
                    VerticalAlignment = VerticalAlignment.Center,
                    MinWidth = 64,
                    Style = AppStyle("ToggleActionButtonStyle"),
                };

                (FrameworkElement Element, int Column)[] cells = { (checkBox, 0), (minutesBox, 2), (soundCombo, 4), (testToggle, 6) };
                foreach ((FrameworkElement element, int column) in cells)
                {
                    Grid.SetRow(element, rowIndex);
                    Grid.SetColumn(element, column);
                    ZmanimRulesPanel.Children.Add(element);
                }

                var row = new ZmanRuleRow
                {
                    ZmanName = entry.Key,
                    EnabledCheckBox = checkBox,
                    MinutesTextBox = minutesBox,
                    SoundComboBox = soundCombo,
                    TestToggle = testToggle,
                };

                checkBox.Checked += (_, _) => UpdateZmanRuleRowEnabledState(row);
                checkBox.Unchecked += (_, _) => UpdateZmanRuleRowEnabledState(row);
                soundCombo.SelectionChanged += (_, _) => ZmanRuleSoundComboBox_SelectionChanged(soundCombo);
                testToggle.Checked += (_, _) =>
                {
                    SimulateZmanRuleTest(row);
                    testToggle.IsChecked = false;
                };

                TrackChanges(checkBox);
                TrackChanges(minutesBox);
                TrackChanges(soundCombo);
                _zmanRuleRows.Add(row);
                rowIndex++;
            }
        }

        /// <summary>בונה מחדש את "אילו זמנים להציג" ואת רשימת ההתראות, ושומר את מה שכבר נבחר בכל שורה.</summary>
        private void RefreshZmanPanelsPreservingState()
        {
            var previousVisibility = _zmanVisibilityCheckBoxes.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.IsChecked == true);
            var previousRules = _zmanRuleRows.ToDictionary(
                r => r.ZmanName,
                r =>
                {
                    (string? path, string? fixedName, bool useVoice) = ReadSoundComboSelection(r.SoundComboBox);
                    return (Enabled: r.EnabledCheckBox.IsChecked == true, Minutes: r.MinutesTextBox.Text, SoundPath: path, SoundFixed: fixedName, SoundUseVoice: useVoice);
                });

            bool wasLoading = _isLoading;
            _isLoading = true;
            try
            {
                BuildZmanVisibilityPanel();
                foreach ((string zmanKey, CheckBox refreshedCheckBox) in _zmanVisibilityCheckBoxes)
                {
                    refreshedCheckBox.IsChecked = !previousVisibility.TryGetValue(zmanKey, out bool wasVisible) || wasVisible;
                }

                BuildZmanRulesPanel();
                foreach (ZmanRuleRow row in _zmanRuleRows)
                {
                    if (previousRules.TryGetValue(row.ZmanName, out var prev))
                    {
                        row.EnabledCheckBox.IsChecked = prev.Enabled;
                        row.MinutesTextBox.Text = prev.Minutes;
                        row.MinutesTextBox.IsEnabled = prev.Enabled;
                        row.TestToggle.IsEnabled = prev.Enabled;
                        SetSoundComboSelection(row.SoundComboBox, prev.SoundPath, prev.SoundFixed, prev.SoundUseVoice);
                    }
                    else
                    {
                        row.EnabledCheckBox.IsChecked = false;
                        row.MinutesTextBox.Text = FormatMinutesAsHhMm(10);
                        row.MinutesTextBox.IsEnabled = false;
                        row.TestToggle.IsEnabled = false;
                    }
                }
            }
            finally
            {
                _isLoading = wasLoading;
            }
        }

        /// <summary>שם זמן → תיבת הנראות שלו ב"אילו זמנים להציג".</summary>
        private readonly Dictionary<string, CheckBox> _zmanVisibilityCheckBoxes = new();

        // נערכים בחלונית עריכת הזמן (ZmanEditDialog)
        private int _candleLightingMinutesBeforeSunset = 40;
        private bool _candleLightingByLuach = true;
        private int? _tzeitMinutesAfterSunsetOverride;
        private readonly Dictionary<string, ZmanCustomization> _zmanCustomizations = new();
        private readonly List<ZmanDuplicateRow> _zmanDuplicateRows = new();

        /// <summary>
        /// "אילו זמנים להציג": שורה לכל זמן (כולל שורות כפולות) עם תיבת נראות, שם שפותח עריכה והזמן המחושב היום.
        /// שורה כפולה פותחת את העריכה של הזמן הבסיסי שלה.
        /// </summary>
        private void BuildZmanVisibilityPanel()
        {
            _zmanVisibilityCheckBoxes.Clear();
            ZmanVisibilityPanel.Children.Clear();

            IReadOnlyList<ZmanEntry> entries = ComputeZmanEntriesForSettingsUi();
            var baseNamesSet = new HashSet<string>(ZmanimCalendar.AllZmanNames);

            foreach (ZmanEntry entry in entries)
            {
                bool isDuplicate = !baseNamesSet.Contains(entry.Key);
                string dialogTargetKey = isDuplicate
                    ? _zmanDuplicateRows.FirstOrDefault(d => d.Id == entry.Key)?.BaseZmanName ?? entry.Key
                    : entry.Key;

                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };

                var checkBox = new CheckBox { VerticalAlignment = VerticalAlignment.Center, IsChecked = true, Padding = new Thickness(0) };
                row.Children.Add(checkBox);
                _zmanVisibilityCheckBoxes[entry.Key] = checkBox;

                string shownName = ZmanimCalendar.GetPopupDisplayName(entry);

                var nameLink = new HyperlinkButton
                {
                    Content = shownName,
                    Style = LocalStyle("LinkButtonStyle"),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                AutomationProperties.SetName(checkBox, shownName);
                nameLink.Click += async (_, _) => await RunSafeAsync("ZmanEdit", () => OpenZmanEditDialogAsync(dialogTargetKey));
                row.Children.Add(nameLink);

                row.Children.Add(new TextBlock
                {
                    Text = entry.Time.HasValue ? AppTimeService.FormatZmanTime(entry.Time.Value) : "—",
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(10, 0, 0, 0),
                    Style = LocalStyle("FieldLabel"),
                });

                TrackChanges(checkBox);
                ZmanVisibilityPanel.Children.Add(row);
            }
        }

        /// <summary>הזמנים לרשימות ההגדרות (כולל הדלקת נרות תמיד). הגדרות לא תקינות באמצע עריכה מחזירות רשימה ריקה.</summary>
        private IReadOnlyList<ZmanEntry> ComputeZmanEntriesForSettingsUi()
        {
            try
            {
                return ZmanimCalendar.Calculate(AppTimeService.Today(), BuildEditedLocation(), BuildEditedZmanimOptions(), forSettingsList: true);
            }
            catch (Exception ex)
            {
                ErrorLog.Write("SettingsZmanim", ex);
                return Array.Empty<ZmanEntry>();
            }
        }

        private ZmanCalculationMethod SelectedGlobalMethod()
        {
            int index = ZmanCalculationMethodComboBox.SelectedIndex;
            return index >= 0 && index < ZmanimMethods.All.Count ? ZmanimMethods.All[index] : ZmanCalculationMethod.OrHaChaim;
        }

        /// <summary>הגדרות החישוב כפי שהן כרגע בחלון (כולל שינויים שעוד לא נשמרו).</summary>
        private ZmanimOptions BuildEditedZmanimOptions() => new()
        {
            Method = SelectedGlobalMethod(),
            CandleLightingMinutesBeforeSunset = _candleLightingMinutesBeforeSunset,
            CandleLightingByLuach = _candleLightingByLuach,
            TzeitHakochavimMinutesAfterSunset = _tzeitMinutesAfterSunsetOverride,
            RoundLechumra = RoundZmanimLechumraCheckBox.IsOn,
            Customizations = _zmanCustomizations.Values.ToList(),
            DuplicateRows = _zmanDuplicateRows.ToList(),
        };

        /// <summary>המיקום כפי שהוא כרגע בחלון, כדי שהזמנים יתעדכנו מיד עם בחירת עיר.</summary>
        private GeoLocation BuildEditedLocation()
        {
            int locationIndex = LocationPresetComboBox.SelectedIndex;
            bool isPreset = locationIndex >= 0 && locationIndex < LocationPresets.Length;

            return new GeoLocation
            {
                Name = isPreset ? LocationPresets[locationIndex].Name : _working.LocationName,
                LatitudeDegrees = NumberClamped(LatitudeTextBox, _working.Latitude, -90, 90),
                LongitudeDegrees = NumberClamped(LongitudeTextBox, _working.Longitude, -180, 180),
                ElevationMeters = NumberClamped(ElevationTextBox, _working.ElevationMeters, -500, 9000),
                TimeZoneId = string.IsNullOrWhiteSpace(TimeZoneTextBox.Text) ? _working.TimeZoneId : TimeZoneTextBox.Text.Trim(),
            };
        }

        private void ZmanCalculationMethodComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ZmanCalculationMethodCard.Description = ZmanimMethods.Description(SelectedGlobalMethod());
            if (!_isLoading)
            {
                RefreshZmanPanelsPreservingState();
            }
        }

        private void RoundZmanimLechumraCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (!_isLoading)
            {
                RefreshZmanPanelsPreservingState();
            }
        }

        /// <summary>הזמן של baseZmanName לפי שיטה מסוימת, לתצוגה החיה בחלונית העריכה.</summary>
        private DateTime? ComputeZmanTimeForMethod(string baseZmanName, ZmanCalculationMethod method)
        {
            try
            {
                var testCustomizations = _zmanCustomizations.Values
                    .Where(c => c.BaseZmanName != baseZmanName)
                    .Append(new ZmanCustomization { BaseZmanName = baseZmanName, MethodOverride = method })
                    .ToList();

                IReadOnlyList<ZmanEntry> testEntries = ZmanimCalendar.Calculate(
                    AppTimeService.Today(), BuildEditedLocation(),
                    BuildEditedZmanimOptions() with { Customizations = testCustomizations, DuplicateRows = Array.Empty<ZmanDuplicateRow>() },
                    forSettingsList: true);

                return testEntries.FirstOrDefault(e => e.Key == baseZmanName)?.Time;
            }
            catch (Exception ex)
            {
                ErrorLog.Write("SettingsZmanim", ex);
                return null;
            }
        }

        private async Task OpenZmanEditDialogAsync(string baseZmanName)
        {
            _zmanCustomizations.TryGetValue(baseZmanName, out ZmanCustomization? existingCustomization);
            ZmanDuplicateRow? existingDuplicate = _zmanDuplicateRows.FirstOrDefault(d => d.BaseZmanName == baseZmanName);
            ZmanCalculationMethod globalMethod = SelectedGlobalMethod();

            var dialog = new ZmanEditDialog(
                baseZmanName,
                existingCustomization?.CustomName,
                existingCustomization?.MethodOverride,
                _candleLightingMinutesBeforeSunset,
                _candleLightingByLuach,
                ZmanimMethods.LuachCandleLightingMinutes(globalMethod, BuildEditedLocation()),
                _tzeitMinutesAfterSunsetOverride,
                existingDuplicate,
                globalMethod,
                m => ComputeZmanTimeForMethod(baseZmanName, m));

            if (!await dialog.ShowAsync(this) || _closed)
            {
                return;
            }

            // הדיאלוג הוא חלון נפרד, ולכן השינוי לא מסומן אוטומטית
            SetUnsavedChanges(true);

            if (baseZmanName == ZmanimCalendar.NameCandleLighting)
            {
                _candleLightingMinutesBeforeSunset = dialog.ResultCandleLightingMinutes;
                _candleLightingByLuach = dialog.ResultCandleLightingByLuach;
            }
            else if (baseZmanName == ZmanimCalendar.NameTzeitHakochavim)
            {
                _tzeitMinutesAfterSunsetOverride = dialog.ResultTzeitMinutesOverride;
            }

            if (baseZmanName != ZmanimCalendar.NameCandleLighting &&
                (dialog.ResultCustomName is not null || dialog.ResultMethodOverride is not null))
            {
                _zmanCustomizations[baseZmanName] = new ZmanCustomization
                {
                    BaseZmanName = baseZmanName,
                    CustomName = dialog.ResultCustomName,
                    MethodOverride = dialog.ResultMethodOverride,
                };
            }
            else if (baseZmanName == ZmanimCalendar.NameCandleLighting && dialog.ResultCustomName is not null)
            {
                _zmanCustomizations[baseZmanName] = new ZmanCustomization { BaseZmanName = baseZmanName, CustomName = dialog.ResultCustomName };
            }
            else
            {
                _zmanCustomizations.Remove(baseZmanName);
            }

            _zmanDuplicateRows.RemoveAll(d => d.BaseZmanName == baseZmanName);
            if (dialog.ResultDuplicateRow is not null)
            {
                _zmanDuplicateRows.Add(dialog.ResultDuplicateRow);
            }

            RefreshZmanPanelsPreservingState();
        }

        /// <summary>אפשרויות הצליל: הצליל הכללי, הקראה קולית, צלילים קבועים ובחירת קובץ.</summary>
        private static void BuildSoundComboBoxItems(ComboBox combo)
        {
            combo.Items.Add(new ComboBoxItem { Content = "הצליל הכללי", Tag = SoundComboDefaultTag });
            combo.Items.Add(new ComboBoxItem { Content = "הקראה קולית", Tag = SoundComboVoiceTag });

            for (int i = 0; i < FixedSoundKeys.Length; i++)
            {
                combo.Items.Add(new ComboBoxItem { Content = $"צליל {i + 1}", Tag = FixedSoundKeys[i] });
            }

            combo.Items.Add(new ComboBoxItem { Content = "בחירת קובץ מהמחשב...", Tag = SoundComboBrowseTag });
            combo.SelectedIndex = 0;
        }

        /// <summary>בוחר בתיבת הצליל לפי ההגדרה: קובץ גובר על צליל קבוע, שגובר על הקראה קולית.</summary>
        private static void SetSoundComboSelection(ComboBox combo, string? overridePath, string? overrideFixedName, bool overrideUseVoice)
        {
            for (int i = combo.Items.Count - 1; i >= 0; i--)
            {
                if (combo.Items[i] is ComboBoxItem { Tag: string tag } && tag.StartsWith(SoundComboFilePrefix, StringComparison.Ordinal))
                {
                    combo.Items.RemoveAt(i);
                }
            }

            if (!string.IsNullOrWhiteSpace(overridePath))
            {
                var fileItem = new ComboBoxItem
                {
                    Content = Path.GetFileName(overridePath),
                    Tag = SoundComboFilePrefix + overridePath,
                };
                combo.Items.Insert(combo.Items.Count - 1, fileItem);
                combo.SelectedItem = fileItem;
                return;
            }

            string? wantedTag = !string.IsNullOrWhiteSpace(overrideFixedName) ? overrideFixedName : overrideUseVoice ? SoundComboVoiceTag : null;
            ComboBoxItem? match = wantedTag is null ? null : combo.Items.OfType<ComboBoxItem>().FirstOrDefault(item => (string?)item.Tag == wantedTag);
            if (match is null && overrideUseVoice && wantedTag != SoundComboVoiceTag)
            {
                match = combo.Items.OfType<ComboBoxItem>().FirstOrDefault(item => (string?)item.Tag == SoundComboVoiceTag);
            }

            if (match is not null)
            {
                combo.SelectedItem = match;
            }
            else
            {
                combo.SelectedIndex = 0;
            }
        }

        /// <summary>(נתיב קובץ, שם צליל קבוע, הקראה קולית); הכל ריק בברירת המחדל.</summary>
        private static (string? Path, string? FixedName, bool UseVoice) ReadSoundComboSelection(ComboBox combo)
        {
            if (combo.SelectedItem is ComboBoxItem { Tag: string tag })
            {
                if (tag.StartsWith(SoundComboFilePrefix, StringComparison.Ordinal))
                {
                    return (tag[SoundComboFilePrefix.Length..], null, false);
                }

                if (tag == SoundComboVoiceTag)
                {
                    return (null, null, true);
                }

                if (tag != SoundComboDefaultTag && tag != SoundComboBrowseTag)
                {
                    return (null, tag, false);
                }
            }

            return (null, null, false);
        }

        private async void ZmanRuleSoundComboBox_SelectionChanged(ComboBox combo)
        {
            if (_isLoading || combo.SelectedItem is not ComboBoxItem { Tag: SoundComboBrowseTag })
            {
                return;
            }

            string? path = await BrowseForSoundFileAsync();
            if (_closed)
            {
                return;
            }

            if (path is not null)
            {
                SetSoundComboSelection(combo, path, null, false);
                SetUnsavedChanges(true);
            }
            else
            {
                combo.SelectedIndex = 0;
            }
        }

        private static void UpdateZmanRuleRowEnabledState(ZmanRuleRow row)
        {
            bool enabled = row.EnabledCheckBox.IsChecked == true;
            row.MinutesTextBox.IsEnabled = enabled;
            row.TestToggle.IsEnabled = enabled;
        }

        /// <summary>בחירת קובץ שמע מהמחשב; null אם בוטל או נכשל.</summary>
        private async Task<string?> BrowseForSoundFileAsync()
        {
            try
            {
                var picker = new Microsoft.Windows.Storage.Pickers.FileOpenPicker(AppWindow.Id);
                foreach (string type in new[] { ".wav", ".mp3", ".wma", "*" })
                {
                    picker.FileTypeFilter.Add(type);
                }

                var result = await picker.PickSingleFileAsync();
                return string.IsNullOrEmpty(result?.Path) ? null : result.Path;
            }
            catch (Exception ex)
            {
                ErrorLog.Write("SoundPicker", ex);
                return null;
            }
        }

        /// <summary>סוג ההתראה הקולית לפי הסדר ברשימה: הקראה / צליל קבוע / קובץ.</summary>
        private NotificationSoundSourceMode GetSelectedNotificationSoundSource() => NotificationSoundSourceComboBox.SelectedIndex switch
        {
            0 => NotificationSoundSourceMode.Voice,
            2 => NotificationSoundSourceMode.CustomFile,
            _ => NotificationSoundSourceMode.Fixed,
        };

        /// <summary>"נסוי" בשורת זמן: הודעה צפה, וצליל אם ההתראה הקולית פעילה.</summary>
        private void SimulateZmanRuleTest(ZmanRuleRow row)
        {
            int minutesBefore = ParseHhMmToMinutes(row.MinutesTextBox.Text, 10);
            ZmanEntry? entry = ResolveTestZmanEntry(row.ZmanName);
            string voiceKey = entry?.VoiceKey ?? row.ZmanName;
            string displayName = entry is not null ? ZmanimCalendar.GetPopupDisplayName(entry) : row.ZmanName;

            Action? replaySound = null;
            if (NotificationPlaySoundCheckBox.IsOn)
            {
                (string? path, string? fixedName, bool useVoice) = ReadSoundComboSelection(row.SoundComboBox);
                var previewSettings = new AppSettings
                {
                    NotificationPlaySound = true,
                    NotificationSoundSource = GetSelectedNotificationSoundSource(),
                    NotificationCustomSoundPath = NotificationCustomSoundPathTextBox.Text,
                    NotificationFixedSoundName = FixedSoundKeys[Math.Clamp(NotificationFixedSoundComboBox.SelectedIndex, 0, FixedSoundKeys.Length - 1)],
                    NotificationVoiceKitFolderName = (NotificationVoiceKitComboBox.SelectedItem as ComboBoxItem)?.Tag as string,
                };
                replaySound = () => NotificationSoundService.PlayForZman(previewSettings, path, fixedName, useVoice, voiceKey, minutesBefore, entry?.Time);
            }

            ToastNotificationWindow.Show(displayName, minutesBefore, entry?.Time is DateTime t0 ? AppTimeService.FormatZmanTime(t0) : "--:--", isTest: true, zmanTime: entry?.Time, onSnoozeReplaySound: replaySound);
            replaySound?.Invoke();
        }

        /// <summary>הזמן המחושב היום לפי ההגדרות החיות בחלון (גם לפני שמירה).</summary>
        private ZmanEntry? ResolveTestZmanEntry(string zmanKey) =>
            ComputeZmanEntriesForSettingsUi().FirstOrDefault(z => z.Key == zmanKey);

        private string ResolveTestTimeText(string zmanName) =>
            ResolveTestZmanEntry(zmanName)?.Time is DateTime time ? AppTimeService.FormatZmanTime(time) : "--:--";

        private void LoadFromSettings(AppSettings s)
        {
            _isLoading = true;
            try
            {
                LoadControls(s);
            }
            finally
            {
                _isLoading = false;
            }

            RefreshHolidayPage();
        }

        private void LoadControls(AppSettings s)
        {
            // --- הוידג'ט: מיקום. מיקום גרירה מוצג כמו "מרחק מהקצה" ונשמר כמו שהוא עד שנוגעים בו. ---
            _freeDragPreserved = s.PositionMode == WidgetPositionMode.FreeDrag && s.FreeDragLeft.HasValue && s.FreeDragTop.HasValue;

            ShowWidgetCheckBox.IsOn = s.ShowWidget;
            PositionChevronRadio.IsChecked = s.PositionMode == WidgetPositionMode.ChevronAttached;
            PositionCustomEdgeRadio.IsChecked = s.PositionMode == WidgetPositionMode.CustomEdgeOffset || _freeDragPreserved;

            CustomOffsetSideComboBox.SelectedIndex = s.CustomOffsetSide == WidgetAttachSide.Left ? 1 : 0;
            CustomOffsetPixelsTextBox.Value = s.CustomOffsetPixels;
            LockWidgetPositionCheckBox.IsOn = s.LockWidgetPosition;
            LockOverlayPositionCheckBox.IsOn = s.LockOverlayPosition;
            CustomEdgeOffsetPanel.Visibility = PositionCustomEdgeRadio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

            // --- הוידג'ט: גופן וצבע ---
            UseCustomFontCheckBox.IsChecked = s.UseCustomFont;
            FontFamilyTextBox.Text = s.FontFamilyName ?? "Segoe UI";
            FontSizeTextBox.Value = s.FontSize;
            FontFamilyTextBox.IsEnabled = s.UseCustomFont;
            FontSizeTextBox.IsEnabled = s.UseCustomFont;

            UseCustomColorCheckBox.IsChecked = s.UseCustomTextColor;
            TextColorPicker.LoadSilently(s.CustomTextColorHex);
            TextColorPicker.IsEnabled = s.UseCustomTextColor;

            // הפעלה עם Windows נקראת מה-Registry עצמו, כדי לשקף גם שינוי מחוץ לתוכנה
            ZmanimPopupAlignmentComboBox.SelectedIndex = (int)s.ZmanimPopupAlignment;
            ZmanimPopupOrderComboBox.SelectedIndex = s.ZmanimPopupCalendarOnTop ? 1 : 0;
            StartWithWindowsCheckBox.IsOn = StartupService.IsEnabled();
            CheckForUpdatesCheckBox.IsOn = s.CheckForUpdates;
            RefreshUpdateUi();
            HideWindowsClockCheckBox.IsOn = s.HideWindowsClock;
            ReduceGapCheckBox.IsChecked = s.HideWindowsClockReduceGap;
            ExplorerAutoLaunchModeComboBox.SelectedIndex = (int)s.ExplorerAutoLaunchMode;
            ReduceGapPanel.IsEnabled = s.HideWindowsClock;
            ShowGregorianClockCheckBox.IsOn = s.ShowGregorianClock;
            GregorianClockSidePanel.IsEnabled = s.ShowGregorianClock;
            SelectComboItemByTag(GregorianDateFormatComboBox, s.GregorianDateFormat, fallbackIndex: 0);
            GregorianSideRightRadio.IsChecked = s.GregorianClockSide == WidgetAttachSide.Right;
            GregorianSideLeftRadio.IsChecked = s.GregorianClockSide == WidgetAttachSide.Left;
            ShowGregorianSeparatorCheckBox.IsChecked = s.ShowGregorianSeparator;
            ShowGregorianSeparatorCheckBox.IsEnabled = s.ShowGregorianClock;

            ShowHolidayPanelCheckBox.IsOn = s.ShowHolidayPanel;
            HolidayPanelSidePanel.IsEnabled = s.ShowHolidayPanel;
            ShowHolidaySeparatorCheckBox.IsEnabled = s.ShowHolidayPanel;
            HolidaySideRightRadio.IsChecked = s.HolidayPanelSide == HolidayPanelPosition.FarRight;
            HolidaySideLeftRadio.IsChecked = s.HolidayPanelSide == HolidayPanelPosition.FarLeft;
            HolidaySideBetweenRadio.IsChecked = s.HolidayPanelSide == HolidayPanelPosition.BetweenHebrewAndGregorian;
            ShowHolidaySeparatorCheckBox.IsChecked = s.ShowHolidaySeparator;

            // --- הוידג'ט: רקע וקו מתאר ---
            UseCustomBackgroundCheckBox.IsChecked = s.UseCustomBackgroundColor;
            BackgroundColorPicker.ShowOpacitySlider = true;
            BackgroundColorPicker.LoadSilently(s.WidgetBackgroundColorHex, s.WidgetBackgroundOpacity);
            BackgroundColorPicker.IsEnabled = s.UseCustomBackgroundColor;

            UseWidgetBorderCheckBox.IsChecked = s.UseWidgetBorder;
            WidgetBorderColorPicker.LoadSilently(s.WidgetBorderColorHex);
            WidgetBorderColorPicker.IsEnabled = s.UseWidgetBorder;
            WidgetBorderThicknessTextBox.Value = s.WidgetBorderThickness;
            WidgetBorderThicknessTextBox.IsEnabled = s.UseWidgetBorder;

            // --- תאריך ושעה ---
            UseManualDateTimeCheckBox.IsOn = s.UseManualDateTime;
            ManualDateTimePanel.IsEnabled = s.UseManualDateTime;
            DateTime manualBasis = AppTimeService.Now();
            ManualDatePicker.Date = new DateTimeOffset(manualBasis.Date);
            ManualTimeTextBox.Text = manualBasis.ToString("HH:mm", CultureInfo.InvariantCulture);
            _loadedManualDate = manualBasis.Date;
            _loadedManualTimeText = ManualTimeTextBox.Text;
            TimeFormat24Radio.IsChecked = !s.Use12HourFormat;
            TimeFormat12Radio.IsChecked = s.Use12HourFormat;
            ShowSecondsCheckBox.IsOn = s.ShowSecondsInTime;

            // --- מיקום וזמנים ---
            int presetIndex = Array.FindIndex(LocationPresets, p => p.Name == s.LocationName);
            LocationPresetComboBox.SelectedIndex = presetIndex >= 0 ? presetIndex : LocationPresets.Length;
            LatitudeTextBox.Value = s.Latitude;
            LongitudeTextBox.Value = s.Longitude;
            ElevationTextBox.Value = s.ElevationMeters;
            TimeZoneTextBox.Text = s.TimeZoneId;
            SetCoordinatesEditable(presetIndex < 0);

            HebrewDayChangeMidnightRadio.IsChecked = s.HebrewDayChangeMode == HebrewDayChangeMode.Midnight;
            HebrewDayChangeSunsetRadio.IsChecked = s.HebrewDayChangeMode == HebrewDayChangeMode.AtSunset;
            HebrewDayChangeTzeitRadio.IsChecked = s.HebrewDayChangeMode == HebrewDayChangeMode.AtTzeitHakochavim;

            // --- לוח עברי ומועדים ---
            BothModeLeadComboBox.SelectedIndex = s.ZmanimPopupHebrewCalendarLeads ? 0 : 1;
            HolidaySettings holidays = s.Holidays ?? new HolidaySettings();
            HolidayRegionComboBox.SelectedIndex = (int)holidays.Region;
            PurimModeComboBox.SelectedIndex = (int)holidays.Purim;
            MinhagComboBox.SelectedIndex = (int)holidays.Minhag;
            HolidayShowFastsCheckBox.IsOn = holidays.ShowFasts;
            HolidayShowRoshChodeshCheckBox.IsOn = holidays.ShowRoshChodesh;
            HolidayShowErevChagCheckBox.IsOn = holidays.ShowErevChag;
            HolidayShowMinorCheckBox.IsOn = holidays.ShowMinorHolidays;
            HolidayShowSpecialShabbatotCheckBox.IsOn = holidays.ShowSpecialShabbatot;
            HolidayShowOmerCheckBox.IsOn = holidays.ShowOmer;
            HolidayShowMevarchimCheckBox.IsOn = holidays.ShowShabbatMevarchim;
            HolidayShowIsruChagCheckBox.IsOn = holidays.ShowIsruChag;
            HolidayShowYomKippurKatanCheckBox.IsOn = holidays.ShowYomKippurKatan;
            HolidayShowSelichotCheckBox.IsOn = holidays.ShowLeilSelichot;
            HolidayShowBehabCheckBox.IsOn = holidays.ShowBehab;
            HolidayWidgetPrimaryOnlyCheckBox.IsOn = holidays.WidgetPrimaryOnly;
            HolidayDayNumbersCheckBox.IsOn = holidays.ShowDayNumbers;

            ZmanCalculationMethodComboBox.SelectedIndex = Math.Max(0, ZmanimMethods.All.ToList().IndexOf(s.DefaultZmanCalculationMethod));
            RoundZmanimLechumraCheckBox.IsOn = s.RoundZmanimLechumra;
            _candleLightingByLuach = s.CandleLightingByLuach;

            // התאמות וכפילויות נטענות לפני בניית הרשימות, כדי שיוצגו מיד
            _candleLightingMinutesBeforeSunset = s.CandleLightingMinutesBeforeSunset;
            _tzeitMinutesAfterSunsetOverride = s.TzeitHakochavimMinutesAfterSunset;

            _zmanCustomizations.Clear();
            foreach (ZmanCustomization customization in s.ZmanCustomizations)
            {
                _zmanCustomizations[customization.BaseZmanName] = new ZmanCustomization
                {
                    BaseZmanName = customization.BaseZmanName,
                    CustomName = customization.CustomName,
                    MethodOverride = customization.MethodOverride,
                };
            }

            _zmanDuplicateRows.Clear();
            foreach (ZmanDuplicateRow duplicate in s.ZmanDuplicateRows)
            {
                _zmanDuplicateRows.Add(new ZmanDuplicateRow
                {
                    Id = duplicate.Id,
                    BaseZmanName = duplicate.BaseZmanName,
                    CustomName = duplicate.CustomName,
                    Method = duplicate.Method,
                });
            }

            BuildZmanVisibilityPanel();
            foreach ((string name, CheckBox checkBox) in _zmanVisibilityCheckBoxes)
            {
                checkBox.IsChecked = s.IsZmanVisible(name);
            }

            BuildZmanRulesPanel();

            // --- התראות ---
            NotificationsEnabledCheckBox.IsOn = s.NotificationsEnabled;
            DisableNotificationsOnShabbatCheckBox.IsOn = s.DisableNotificationsOnShabbatAndChagim;
            NotificationsDetailsPanel.IsEnabled = s.NotificationsEnabled;
            NotificationShowPopupCheckBox.IsOn = s.NotificationShowPopup;
            ToastSettingsAccordionHeader.Visibility = s.NotificationShowPopup ? Visibility.Visible : Visibility.Collapsed;
            NotificationToastPositionComboBox.SelectedIndex = (int)s.NotificationToastPositionMode;
            bool toastCustom = s.NotificationToastPositionMode == ToastPositionMode.Custom;
            NotificationToastCustomPositionPanel.Visibility = toastCustom ? Visibility.Visible : Visibility.Collapsed;
            NotificationToastCustomPositionExplanationText.Visibility = toastCustom ? Visibility.Visible : Visibility.Collapsed;
            NotificationToastCustomXTextBox.Value = s.NotificationToastCustomX;
            NotificationToastCustomYTextBox.Value = s.NotificationToastCustomY;
            NotificationToastDurationTextBox.Value = s.NotificationToastDurationSeconds;
            SnoozeDurationMinutesTextBox.Value = s.SnoozeDurationMinutes;
            NotificationPlaySoundCheckBox.IsOn = s.NotificationPlaySound;
            NotificationSoundDetailsPanel.IsEnabled = s.NotificationPlaySound;
            NotificationSoundSourceComboBox.SelectedIndex = s.NotificationSoundSource switch
            {
                NotificationSoundSourceMode.Voice => 0,
                NotificationSoundSourceMode.CustomFile => 2,
                _ => 1,
            };
            int fixedSoundIndex = Array.IndexOf(FixedSoundKeys, s.NotificationFixedSoundName);
            NotificationFixedSoundComboBox.SelectedIndex = fixedSoundIndex >= 0 ? fixedSoundIndex : 0;
            NotificationCustomSoundPathTextBox.Text = s.NotificationCustomSoundPath ?? string.Empty;
            UpdateNotificationSoundSourcePanels();

            RefreshVoiceKitComboBox(NotificationVoiceKitComboBox);
            SelectVoiceKitInComboBox(NotificationVoiceKitComboBox, s.NotificationVoiceKitFolderName);

            foreach (ZmanRuleRow row in _zmanRuleRows)
            {
                ZmanNotificationRule rule = s.ZmanNotificationRules.FirstOrDefault(r => r.ZmanName == row.ZmanName)
                    ?? new ZmanNotificationRule { ZmanName = row.ZmanName, Enabled = false, MinutesBefore = 10 };

                row.EnabledCheckBox.IsChecked = rule.Enabled;
                row.MinutesTextBox.Text = FormatMinutesAsHhMm(rule.MinutesBefore);
                row.MinutesTextBox.IsEnabled = rule.Enabled;
                row.TestToggle.IsEnabled = rule.Enabled;
                SetSoundComboSelection(row.SoundComboBox, rule.SoundOverridePath, rule.SoundOverrideFixedName, rule.SoundOverrideUseVoice);
            }

            _workingAdvancedRules = s.AdvancedNotificationRules.Select(CloneAdvancedRule).ToList();
            AdvancedRuleEditorBorder.Visibility = Visibility.Collapsed;
            _editingAdvancedRuleId = null;
            RefreshAdvancedRulesList();

            // --- שולחן העבודה ---
            OverlayEnabledCheckBox.IsOn = s.OverlayEnabled;
            OverlayDetailsPanel.IsEnabled = s.OverlayEnabled;

            _workingOverlayOrder = NormalizeOverlayOrder(s.OverlayItemOrder);
            _overlayShowState = new Dictionary<string, bool>
            {
                ["Time"] = s.OverlayShowTime,
                ["DayParasha"] = s.OverlayShowDayAndParasha,
                ["HebrewDate"] = s.OverlayShowHebrewDate,
                ["GregorianDate"] = s.OverlayShowGregorianDate,
                ["Holiday"] = s.OverlayShowHoliday,
            };
            RefreshOverlayOrderPanel();

            OverlayPositionComboBox.SelectedIndex = (int)s.OverlayPositionMode;
            bool overlayCustom = s.OverlayPositionMode == OverlayPosition.Custom;
            OverlayCustomPositionGrid.Visibility = overlayCustom ? Visibility.Visible : Visibility.Collapsed;
            OverlayCustomPositionExplanationText.Visibility = overlayCustom ? Visibility.Visible : Visibility.Collapsed;
            OverlayCustomXTextBox.Value = s.OverlayCustomX;
            OverlayCustomYTextBox.Value = s.OverlayCustomY;
            OverlayFontFamilyTextBox.Text = s.OverlayFontFamilyName;
            OverlayFontSizeTextBox.Value = s.OverlayFontSize;
            OverlayColorPicker.LoadSilently(s.OverlayTextColorHex);
            OverlayAlwaysOnTopCheckBox.IsOn = s.OverlayAlwaysOnTop;

            LoadOverlayItemStyle(s.OverlayTimeStyle, OverlayTimeCustomStyleCheckBox, OverlayTimeStylePanel, OverlayTimeFontFamilyTextBox, OverlayTimeFontSizeTextBox, OverlayTimeColorPicker);
            LoadOverlayItemStyle(s.OverlayGregorianDateStyle, OverlayGregorianCustomStyleCheckBox, OverlayGregorianStylePanel, OverlayGregorianFontFamilyTextBox, OverlayGregorianFontSizeTextBox, OverlayGregorianColorPicker);
            LoadOverlayItemStyle(s.OverlayHebrewDateStyle, OverlayHebrewCustomStyleCheckBox, OverlayHebrewStylePanel, OverlayHebrewFontFamilyTextBox, OverlayHebrewFontSizeTextBox, OverlayHebrewColorPicker);
            LoadOverlayItemStyle(s.OverlayDayParashaStyle, OverlayDayParashaCustomStyleCheckBox, OverlayDayParashaStylePanel, OverlayDayParashaFontFamilyTextBox, OverlayDayParashaFontSizeTextBox, OverlayDayParashaColorPicker);
            LoadOverlayItemStyle(s.OverlayHolidayStyle, OverlayHolidayCustomStyleCheckBox, OverlayHolidayStylePanel, OverlayHolidayFontFamilyTextBox, OverlayHolidayFontSizeTextBox, OverlayHolidayColorPicker);
        }

        private void SetCoordinatesEditable(bool editable)
        {
            LatitudeTextBox.IsEnabled = editable;
            LongitudeTextBox.IsEnabled = editable;
            ElevationTextBox.IsEnabled = editable;
            TimeZoneTextBox.IsEnabled = editable;
        }

        /// <summary>כל חמשת המפתחות בדיוק פעם אחת: חסרים נוספים בסוף, לא מוכרים נזרקים.</summary>
        private static List<string> NormalizeOverlayOrder(List<string> source)
        {
            var result = source.Where(OverlayItemLabels.ContainsKey).Distinct().ToList();
            result.AddRange(OverlayItemLabels.Keys.Where(key => !result.Contains(key)));
            return result;
        }

        /// <summary>"מה להציג ובאיזה סדר": תיבת סימון וחצי סדר לכל פריט.</summary>
        private void RefreshOverlayOrderPanel()
        {
            OverlayShowOrderPanel.Children.Clear();

            for (int i = 0; i < _workingOverlayOrder.Count; i++)
            {
                string key = _workingOverlayOrder[i];
                string label = OverlayItemLabels.TryGetValue(key, out string? l) ? l : key;
                bool isChecked = _overlayShowState.TryGetValue(key, out bool v) && v;

                var row = new Grid { Margin = new Thickness(0, 1, 0, 1) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var checkBox = new CheckBox { Content = label, IsChecked = isChecked, VerticalAlignment = VerticalAlignment.Center, Tag = key };
                checkBox.Checked += OverlayShowCheckBox_CheckedChanged;
                checkBox.Unchecked += OverlayShowCheckBox_CheckedChanged;

                var upButton = new Button { Content = "", Style = AppStyle("IconActionButtonStyle"), Width = 32, Height = 32, Margin = new Thickness(4, 0, 0, 0), Tag = i, IsEnabled = i > 0 };
                AutomationProperties.SetName(upButton, $"{label}: למעלה");
                upButton.Click += OverlayOrderUpButton_Click;
                Grid.SetColumn(upButton, 1);

                var downButton = new Button { Content = "", Style = AppStyle("IconActionButtonStyle"), Width = 32, Height = 32, Margin = new Thickness(4, 0, 0, 0), Tag = i, IsEnabled = i < _workingOverlayOrder.Count - 1 };
                AutomationProperties.SetName(downButton, $"{label}: למטה");
                downButton.Click += OverlayOrderDownButton_Click;
                Grid.SetColumn(downButton, 2);

                row.Children.Add(checkBox);
                row.Children.Add(upButton);
                row.Children.Add(downButton);
                TrackChanges(checkBox);
                OverlayShowOrderPanel.Children.Add(row);
            }
        }

        private void OverlayShowCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (sender is CheckBox { Tag: string key } checkBox)
            {
                _overlayShowState[key] = checkBox.IsChecked == true;
            }
        }

        private void OverlayOrderUpButton_Click(object sender, RoutedEventArgs e) => MoveOverlayItem(sender, -1);

        private void OverlayOrderDownButton_Click(object sender, RoutedEventArgs e) => MoveOverlayItem(sender, 1);

        private void MoveOverlayItem(object sender, int step)
        {
            if (sender is not Button { Tag: int index } || index + step < 0 || index + step >= _workingOverlayOrder.Count)
            {
                return;
            }

            (_workingOverlayOrder[index + step], _workingOverlayOrder[index]) = (_workingOverlayOrder[index], _workingOverlayOrder[index + step]);
            RefreshOverlayOrderPanel();
            SetUnsavedChanges(true);
        }

        /// <summary>מזהי הצלילים הקבועים, באותו סדר כמו "צליל 1".."צליל 10" ב-XAML.</summary>
        private static readonly string[] FixedSoundKeys = { "Asterisk", "Beep", "Exclamation", "Hand", "Question", "Chime", "Alert", "Bell", "Notify", "Ding" };

        private static void LoadOverlayItemStyle(OverlayItemStyle style, CheckBox useCustomCheckBox, ContentControl panel, TextBox fontFamilyTextBox, NumberBox fontSizeBox, ColorPickerControl colorPicker)
        {
            useCustomCheckBox.IsChecked = style.UseCustomStyle;
            panel.IsEnabled = style.UseCustomStyle;
            fontFamilyTextBox.Text = style.FontFamilyName;
            fontSizeBox.Value = style.FontSize;
            colorPicker.LoadSilently(style.ColorHex);
        }

        private static OverlayItemStyle SaveOverlayItemStyle(CheckBox useCustomCheckBox, TextBox fontFamilyTextBox, NumberBox fontSizeBox, ColorPickerControl colorPicker) => new()
        {
            UseCustomStyle = useCustomCheckBox.IsChecked == true,
            FontFamilyName = string.IsNullOrWhiteSpace(fontFamilyTextBox.Text) ? "Segoe UI" : fontFamilyTextBox.Text.Trim(),
            FontSize = NumberClamped(fontSizeBox, 26.0, MinFontSize, MaxFontSize),
            ColorHex = colorPicker.SelectedColorHex,
        };

        private void PositionMode_Changed(object sender, RoutedEventArgs e)
        {
            if (_isLoading)
            {
                return;
            }

            CustomEdgeOffsetPanel.Visibility = PositionCustomEdgeRadio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            _positionTouched = true;

            // בחירה מפורשת ב"צמוד לחץ" מחליפה את מיקום הגרירה; "מרחק מהקצה" לבד עוד לא
            if (PositionChevronRadio.IsChecked == true)
            {
                _freeDragPreserved = false;
            }
        }

        /// <summary>נגיעה בצד או במרחק מבטלת את שימור מיקום הגרירה.</summary>
        private void CustomOffsetSettings_Changed()
        {
            if (_isLoading)
            {
                return;
            }

            _freeDragPreserved = false;
            _positionTouched = true;
        }

        private void CustomOffsetPixelsTextBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
        {
            // NumberBox מעדכן ערך גם כשהטקסט מפורמט מחדש; רק שינוי אמיתי נחשב
            if (args.OldValue != args.NewValue && !(double.IsNaN(args.OldValue) && double.IsNaN(args.NewValue)))
            {
                CustomOffsetSettings_Changed();
            }
        }

        private void CustomOffsetSideComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => CustomOffsetSettings_Changed();

        private void LocationPresetComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoading)
            {
                return;
            }

            int index = LocationPresetComboBox.SelectedIndex;
            bool isCustom = index < 0 || index >= LocationPresets.Length;
            SetCoordinatesEditable(isCustom);

            if (!isCustom)
            {
                (_, double lat, double lng, double elevation, string timeZoneId) = LocationPresets[index];
                LatitudeTextBox.Value = lat;
                LongitudeTextBox.Value = lng;
                ElevationTextBox.Value = elevation;
                TimeZoneTextBox.Text = timeZoneId;
            }

            // מצבי "אוטומטי" בלוח העברי תלויים במיקום, וכך גם הזמנים
            RefreshHolidayPage();
            RefreshZmanPanelsPreservingState();
        }

        private const string LocationFailedMessage =
            "לא ניתן היה לאתר את המיקום הנוכחי. יש לוודא ששירותי המיקום של Windows מופעלים (הגדרות Windows ← פרטיות ואבטחה ← מיקום), ושהמחשב מחובר (Wi-Fi יכול לשפר דיוק), ולנסות שוב.";

        /// <summary>איתור ידני: מציג הודעה בכל תוצאה (הרשאה חסרה, כישלון, או העיר שנבחרה).</summary>
        private async void DetectLocationButton_Click(object sender, RoutedEventArgs e)
        {
            DetectLocationButton.IsEnabled = false;
            try
            {
                GeolocationAccessStatus accessStatus = await Geolocator.RequestAccessAsync();
                if (_closed)
                {
                    return;
                }

                if (accessStatus != GeolocationAccessStatus.Allowed)
                {
                    await AppMessageBoxWindow.ShowAsync(
                        "אין הרשאה לשירותי המיקום של Windows. יש לאפשר גישה למיקום עבור אפליקציות שולחן עבודה ב: הגדרות Windows ← פרטיות ואבטחה ← מיקום.",
                        "שירותי מיקום", MessageBoxButton.OK, MessageBoxImage.Warning, this);
                    return;
                }

                string? matchedCityName = await DetectAndSelectNearestLocationAsync();
                if (_closed)
                {
                    return;
                }

                if (matchedCityName is not null)
                {
                    SetUnsavedChanges(true);
                    await AppMessageBoxWindow.ShowAsync(
                        $"המיקום זוהה בהצלחה - נבחרה העיר הקרובה ביותר: {matchedCityName}.",
                        "שירותי מיקום", MessageBoxButton.OK, MessageBoxImage.Information, this);
                }
                else
                {
                    await AppMessageBoxWindow.ShowAsync(LocationFailedMessage, "שירותי מיקום", MessageBoxButton.OK, MessageBoxImage.Warning, this);
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Write("DetectLocation", ex);
                if (!_closed)
                {
                    await AppMessageBoxWindow.ShowAsync(LocationFailedMessage, "שירותי מיקום", MessageBoxButton.OK, MessageBoxImage.Warning, this);
                }
            }
            finally
            {
                if (!_closed)
                {
                    DetectLocationButton.IsEnabled = true;
                }
            }
        }

        /// <summary>מאתר קואורדינטות ובוחר את העיר הקרובה (Haversine). שקט: מחזיר את שם העיר או null.</summary>
        private async Task<string?> DetectAndSelectNearestLocationAsync()
        {
            try
            {
                if (await Geolocator.RequestAccessAsync() != GeolocationAccessStatus.Allowed)
                {
                    return null;
                }

                var geolocator = new Geolocator { DesiredAccuracy = PositionAccuracy.High };
                Geoposition position = await geolocator.GetGeopositionAsync(maximumAge: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(15));
                if (_closed)
                {
                    return null;
                }

                double latitude = position.Coordinate.Point.Position.Latitude;
                double longitude = position.Coordinate.Point.Position.Longitude;

                int nearestIndex = 0;
                double nearestDistanceKm = double.MaxValue;
                for (int i = 0; i < LocationPresets.Length; i++)
                {
                    double distanceKm = HaversineDistanceKm(latitude, longitude, LocationPresets[i].Lat, LocationPresets[i].Lng);
                    if (distanceKm < nearestDistanceKm)
                    {
                        nearestDistanceKm = distanceKm;
                        nearestIndex = i;
                    }
                }

                LocationPresetComboBox.SelectedIndex = nearestIndex;
                return LocationPresets[nearestIndex].Name;
            }
            catch (Exception ex)
            {
                ErrorLog.Write("DetectLocation", ex);
                return null;
            }
        }

        private static double HaversineDistanceKm(double lat1, double lon1, double lat2, double lon2)
        {
            const double earthRadiusKm = 6371.0;
            static double ToRadians(double deg) => deg * Math.PI / 180.0;

            double dLat = ToRadians(lat2 - lat1);
            double dLon = ToRadians(lon2 - lon1);
            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                       Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) *
                       Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            return earthRadiusKm * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }

        private void UseCustomFontCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            bool isChecked = UseCustomFontCheckBox.IsChecked == true;
            FontFamilyTextBox.IsEnabled = isChecked;
            FontSizeTextBox.IsEnabled = isChecked;
        }

        private void UseCustomColorCheckBox_CheckedChanged(object sender, RoutedEventArgs e) =>
            TextColorPicker.IsEnabled = UseCustomColorCheckBox.IsChecked == true;

        private void UseCustomBackgroundCheckBox_CheckedChanged(object sender, RoutedEventArgs e) =>
            BackgroundColorPicker.IsEnabled = UseCustomBackgroundCheckBox.IsChecked == true;

        private void UseWidgetBorderCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            bool isChecked = UseWidgetBorderCheckBox.IsChecked == true;
            WidgetBorderColorPicker.IsEnabled = isChecked;
            WidgetBorderThicknessTextBox.IsEnabled = isChecked;
        }

        private void UseManualDateTimeCheckBox_CheckedChanged(object sender, RoutedEventArgs e) =>
            ManualDateTimePanel.IsEnabled = UseManualDateTimeCheckBox.IsOn;

        private void AboutGitHubLink_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo(UpdateService.RepositoryUrl) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ErrorLog.Write("OpenGitHub", ex);
            }
        }

        private void OnAvailableUpdateChanged(object? sender, EventArgs e)
        {
            // עשוי להגיע מבדיקה ברקע
            DispatcherQueue.TryEnqueue(() =>
            {
                if (!_closed)
                {
                    RefreshUpdateUi();
                }
            });
        }

        /// <summary>מצב העדכונים לפי UpdateService.AvailableUpdate (גם כשהבדיקה ברקע הסתיימה בזמן שהחלון פתוח).</summary>
        private void RefreshUpdateUi()
        {
            UpdateInfo? available = UpdateService.AvailableUpdate;

            if (available is null)
            {
                UpdateAvailablePanel.Visibility = Visibility.Collapsed;
                UpdateStatusText.Text = UpdateService.LastCheckWasNetworkFailure
                    ? "אין חיבור לרשת"
                    : SettingsService.Current.LastUpdateCheckUtc is null
                        ? "לא נבדק עדיין בסשן הזה"
                        : "התוכנה מעודכנת לגרסה האחרונה";
            }
            else
            {
                UpdateStatusText.Text = $"גרסה {available.Version} זמינה";
                UpdateAvailableText.Text = $"קיימת גרסה חדשה ({available.Version}) - לחצו \"עדכן\" כדי להוריד ולהתקין אותה. כל ההגדרות וההתאמות האישיות שלכם (כולל ערכות קול וכו') יישמרו במלואן.";
                UpdateAvailablePanel.Visibility = Visibility.Visible;
                WhatsNewButton.Visibility = string.IsNullOrWhiteSpace(available.ReleaseNotes) ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        private async void WhatsNewButton_Click(object sender, RoutedEventArgs e) =>
            await RunSafeAsync("WhatsNew", () => AboutDialogHelper.ShowWhatsNewAsync(this));

        private async void CheckUpdateNowButton_Click(object sender, RoutedEventArgs e)
        {
            CheckUpdateNowButton.IsEnabled = false;
            UpdateStatusText.Text = "בודק עדכונים...";
            try
            {
                await UpdateService.CheckForUpdateAsync();
            }
            catch (Exception ex)
            {
                ErrorLog.Write("UpdateCheck", ex);
            }

            if (!_closed)
            {
                // הטקסט הנכון לכל מצב (כולל "אין חיבור לרשת") נקבע שם
                RefreshUpdateUi();
                CheckUpdateNowButton.IsEnabled = true;
            }
        }

        private async void UpdateNowButton_Click(object sender, RoutedEventArgs e)
        {
            UpdateInfo? available = UpdateService.AvailableUpdate;
            if (available is null)
            {
                return;
            }

            UpdateNowButton.IsEnabled = false;
            CheckForUpdatesCheckBox.IsEnabled = false;
            UpdateProgressBar.Visibility = Visibility.Visible;
            UpdateProgressText.Visibility = Visibility.Visible;
            UpdateProgressBar.Value = 0;
            UpdateProgressText.Text = "מוריד עדכון... 0%";

            var progress = new Progress<double>(percent =>
            {
                if (!_closed)
                {
                    UpdateProgressBar.Value = percent;
                    UpdateProgressText.Text = $"מוריד עדכון... {percent:0}%";
                }
            });

            _updateDownloadCts = new CancellationTokenSource();
            string? downloadedPath;
            try
            {
                downloadedPath = await UpdateService.DownloadUpdateAsync(available.DownloadUrl, progress, _updateDownloadCts.Token);
            }
            catch (Exception ex)
            {
                ErrorLog.Write("UpdateDownload", ex);
                downloadedPath = null;
            }

            if (downloadedPath is null)
            {
                if (!_closed)
                {
                    UpdateProgressText.Text = "הורדת העדכון נכשלה. ניתן לנסות שוב מאוחר יותר.";
                    UpdateNowButton.IsEnabled = true;
                    CheckForUpdatesCheckBox.IsEnabled = true;
                }

                return;
            }

            if (!_closed)
            {
                UpdateProgressText.Text = "ההורדה הושלמה - התוכנה תיסגר ותתעדכן כעת...";

                // ההחלה יוצאת מהתהליך מיד, ולכן שומרים קודם שינויים פתוחים
                if (_hasUnsavedChanges)
                {
                    SaveSettings(closeAfter: false);
                }
            }

            await Task.Delay(800);
            UpdateService.ApplyUpdateAndRestart(downloadedPath);
        }

        private void ShowGregorianClockCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            bool isOn = ShowGregorianClockCheckBox.IsOn;
            GregorianClockSidePanel.IsEnabled = isOn;
            ShowGregorianSeparatorCheckBox.IsEnabled = isOn;
        }

        private void ShowHolidayPanelCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            bool isOn = ShowHolidayPanelCheckBox.IsOn;
            HolidayPanelSidePanel.IsEnabled = isOn;
            ShowHolidaySeparatorCheckBox.IsEnabled = isOn;
        }

        /// <summary>כמו "יציאה" בתפריט הוידג'ט. מהכלי העצמאי, האיתות הוא הדרך היחידה לסגור את הוידג'ט הרץ.</summary>
        private void ExitApplicationButton_Click(object sender, RoutedEventArgs e)
        {
            _skipUnsavedChangesPrompt = true;
            CrossProcessSignal.BroadcastExitRequest();
            CloseWindow();
        }

        /// <summary>צמצום הרווח והפעלת Explorer מחדש שייכים ל-Windows 10; ב-Windows 11 ישן אין דרך להסתיר את השעון.</summary>
        internal void AdaptClockCards(WindowsClockMode mode)
        {
            if (mode == WindowsClockMode.Legacy)
            {
                return;
            }

            HideWindowsClockCard.Details = null;
            LaunchExplorerCard.Visibility = Visibility.Collapsed;

            if (mode == WindowsClockMode.Unsupported)
            {
                HideWindowsClockCheckBox.IsEnabled = false;
                HideWindowsClockCard.Description = "גרסת Windows הזו לא מאפשרת להסתיר את השעון. אחרי עדכון Windows זה יעבוד.";
            }
        }

        /// <summary>חל בשמירה, דרך הוידג'ט. כשמחליפים את השעון מדליקים גם שעה לועזית, כדי שלא יישארו בלי שעה.</summary>
        private async void HideWindowsClockCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (_isLoading)
            {
                return;
            }

            bool wantHidden = HideWindowsClockCheckBox.IsOn;
            ReduceGapPanel.IsEnabled = wantHidden;

            if (wantHidden)
            {
                ShowGregorianClockCheckBox.IsOn = true;
                ShowSecondsCheckBox.IsOn = true; // כמו שעון Windows עם שניות; אפשר לכבות אחר כך
            }

            // רווח שצומצם נשאר מצומצם עד הפעלה מחדש נוספת של Explorer
            if (!wantHidden && ReduceGapCheckBox.IsChecked == true && WindowsClockVisibilityService.GetMode() == WindowsClockMode.Legacy)
            {
                MessageBoxResult confirm = await AppMessageBoxWindow.ShowAsync(
                    "'צמצם גם את הרווח הריק' עדיין מסומן, ולכן הרווח נשאר מצומצם גם אחרי ביטול ההסתרה - כדי להחזיר גם אותו לקדמותו יש להפעיל מחדש את Explorer (שולחן העבודה ושורת המשימות ייעלמו וייטענו מחדש לרגע). להפעיל מחדש עכשיו?",
                    "אישור הפעלה מחדש של Explorer",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning,
                    this);

                if (confirm == MessageBoxResult.Yes)
                {
                    WindowsClockVisibilityService.ApplyFullEffectWithRestart(false);
                }
            }
        }

        /// <summary>צמצום הרווח דורש הפעלה מחדש של Explorer, שתתבצע רק בשמירה ורק אם התיבה נשארה מסומנת.</summary>
        private async void ReduceGapCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (_isLoading)
            {
                return;
            }

            _reduceGapRestartPendingOnSave = ReduceGapCheckBox.IsChecked == true;
            if (!_reduceGapRestartPendingOnSave)
            {
                return;
            }

            await AppMessageBoxWindow.ShowAsync(
                "פעולה זו מצריכה הפעלה מחדש של Explorer (שולחן העבודה ושורת המשימות ייעלמו וייטענו מחדש לרגע). " +
                "זו הדרך היחידה הידועה לצמצם גם את הרווח הריק, אך התוצאה מובטחת ב-Windows 10 בלבד - ב-Windows 11 היא תלויה ב-build הספציפי. " +
                "ההפעלה מחדש בפועל תתבצע בעת שמירת ההגדרות, ורק אם תיבה זו תישאר מסומנת.",
                "נדרשת הפעלה מחדש של Explorer",
                MessageBoxButton.OK,
                MessageBoxImage.Information,
                this);
        }

        /// <summary>הפעלה מחדש מיידית של Explorer, בלי תלות בזיהוי אם צריך.</summary>
        private void LaunchExplorerNowButton_Click(object sender, RoutedEventArgs e) =>
            WindowsClockVisibilityService.ApplyFullEffectWithRestart(HideWindowsClockCheckBox.IsOn);

        private void NotificationsEnabledCheckBox_CheckedChanged(object sender, RoutedEventArgs e) =>
            NotificationsDetailsPanel.IsEnabled = NotificationsEnabledCheckBox.IsOn;

        /// <summary>הגדרות ההודעה הצפה מוצגות רק כשהיא פעילה; ביטול סוגר גם את החלק הפתוח.</summary>
        private void NotificationShowPopupCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            bool showPopup = NotificationShowPopupCheckBox.IsOn;
            ToastSettingsAccordionHeader.Visibility = showPopup ? Visibility.Visible : Visibility.Collapsed;
            if (!showPopup)
            {
                ToastSettingsAccordionHeader.IsExpanded = false;
            }
        }

        private void NotificationPlaySoundCheckBox_CheckedChanged(object sender, RoutedEventArgs e) =>
            NotificationSoundDetailsPanel.IsEnabled = NotificationPlaySoundCheckBox.IsOn;

        private void NotificationToastPositionComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            bool isCustom = NotificationToastPositionComboBox.SelectedIndex == (int)ToastPositionMode.Custom;
            NotificationToastCustomPositionPanel.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
            NotificationToastCustomPositionExplanationText.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
        }

        private void NotificationSoundSourceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isLoading)
            {
                UpdateNotificationSoundSourcePanels();
            }
        }

        /// <summary>מציג רק את הפקד של סוג ההתראה הקולית שנבחר.</summary>
        private void UpdateNotificationSoundSourcePanels()
        {
            NotificationSoundSourceMode selected = GetSelectedNotificationSoundSource();
            NotificationVoiceKitComboBox.Visibility = selected == NotificationSoundSourceMode.Voice ? Visibility.Visible : Visibility.Collapsed;
            NotificationFixedSoundComboBox.Visibility = selected == NotificationSoundSourceMode.Fixed ? Visibility.Visible : Visibility.Collapsed;
            NotificationCustomSoundDetailsPanel.Visibility = selected == NotificationSoundSourceMode.CustomFile ? Visibility.Visible : Visibility.Collapsed;
        }

        private static void SelectVoiceKitInComboBox(ComboBox comboBox, string? savedKitFolderName)
        {
            if (string.IsNullOrEmpty(savedKitFolderName))
            {
                return;
            }

            for (int i = 0; i < comboBox.Items.Count; i++)
            {
                if (comboBox.Items[i] is ComboBoxItem item && (string?)item.Tag == savedKitFolderName)
                {
                    comboBox.SelectedIndex = i;
                    return;
                }
            }
        }

        /// <summary>ערכות הקול (תיקיות ב-VoiceAnnouncements); נסרק בכל פתיחה, כדי לזהות תיקייה שנוספה עכשיו.</summary>
        private static void RefreshVoiceKitComboBox(ComboBox comboBox)
        {
            string? previouslySelected = (comboBox.SelectedItem as ComboBoxItem)?.Tag as string;
            comboBox.Items.Clear();

            foreach (string kitFolder in VoiceAnnouncementService.GetAvailableKitFolders())
            {
                // 'קול-א' מוצג כ'קול א'
                comboBox.Items.Add(new ComboBoxItem { Content = kitFolder.Replace('-', ' '), Tag = kitFolder });
            }

            if (comboBox.Items.Count == 0)
            {
                comboBox.Items.Add(new ComboBoxItem { Content = "(לא נמצאו תיקיות קול)", Tag = null, IsEnabled = false });
                comboBox.SelectedIndex = 0;
                return;
            }

            int matchIndex = comboBox.Items.OfType<ComboBoxItem>().ToList().FindIndex(item => (string?)item.Tag == previouslySelected);
            comboBox.SelectedIndex = matchIndex >= 0 ? matchIndex : 0;
        }

        private void NotificationVoiceKitComboBox_DropDownOpened(object sender, object e) => RefreshVoiceKitComboBox(NotificationVoiceKitComboBox);

        private void AdvancedRuleVoiceKitComboBox_DropDownOpened(object sender, object e) => RefreshVoiceKitComboBox(AdvancedRuleVoiceKitComboBox);

        private async void NotificationBrowseSoundButton_Click(object sender, RoutedEventArgs e)
        {
            string? path = await BrowseForSoundFileAsync();
            if (path is not null && !_closed)
            {
                NotificationCustomSoundPathTextBox.Text = path;
                NotificationSoundSourceComboBox.SelectedIndex = 2;
                SetUnsavedChanges(true);
            }
        }

        /// <summary>רשימת ההתראות המתקדמות: שורה לכל התראה עם כיבוי/הפעלה, עריכה ומחיקה.</summary>
        private void RefreshAdvancedRulesList()
        {
            AdvancedNotificationRulesPanel.Children.Clear();

            if (_workingAdvancedRules.Count == 0)
            {
                AdvancedNotificationRulesPanel.Children.Add(new TextBlock
                {
                    Style = LocalStyle("DescriptionText"),
                    Text = "לא נוספו התראות מתקדמות עדיין.",
                });
                return;
            }

            // השם המוצג (אחרי התאמות וכפילויות), לא המפתח הפנימי
            Dictionary<string, string> displayNameByKey = ComputeZmanEntriesForSettingsUi().ToDictionary(z => z.Key, z => z.DisplayName);

            foreach (AdvancedNotificationRule rule in _workingAdvancedRules)
            {
                var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var channelParts = new List<string>();
                if (rule.ShowPopup)
                {
                    channelParts.Add("הודעה");
                }

                if (rule.PlaySound)
                {
                    channelParts.Add("צליל");
                }

                string channels = channelParts.Count > 0 ? string.Join(" + ", channelParts) : "ללא תצוגה";
                string ruleDisplayName = displayNameByKey.TryGetValue(rule.ZmanName, out string? resolvedName) ? resolvedName : rule.ZmanName;

                var text = new TextBlock
                {
                    Text = $"{ruleDisplayName} · {FormatMinutesAsHhMm(rule.MinutesBefore)} לפני · {channels}" + (rule.Enabled ? string.Empty : " (כבוי)"),
                    VerticalAlignment = VerticalAlignment.Center,
                    Opacity = rule.Enabled ? 1.0 : 0.55,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                };

                row.Children.Add(text);
                AddRuleButton(row, 1, rule.Enabled ? "" : "", rule.Enabled ? "כיבוי" : "הפעלה", rule.Id, AdvancedRuleToggleButton_Click);
                AddRuleButton(row, 2, "", "עריכה", rule.Id, AdvancedRuleEditButton_Click);
                AddRuleButton(row, 3, "", "מחיקה", rule.Id, AdvancedRuleDeleteButton_Click);
                AdvancedNotificationRulesPanel.Children.Add(row);
            }
        }

        private static void AddRuleButton(Grid row, int column, string glyph, string label, string ruleId, RoutedEventHandler onClick)
        {
            var button = new Button { Content = new FontIcon { Glyph = glyph, FontSize = 14 }, Style = AppStyle("IconActionButtonStyle"), Width = 32, Height = 32, Tag = ruleId };
            ToolTipService.SetToolTip(button, label);
            AutomationProperties.SetName(button, label);
            button.Click += onClick;
            Grid.SetColumn(button, column);
            row.Children.Add(button);
        }

        private void AdvancedRuleToggleButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { Tag: string id } && _workingAdvancedRules.FirstOrDefault(r => r.Id == id) is { } rule)
            {
                rule.Enabled = !rule.Enabled;
                RefreshAdvancedRulesList();
                SetUnsavedChanges(true);
            }
        }

        private void AdvancedRuleEditButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button { Tag: string id } && _workingAdvancedRules.FirstOrDefault(r => r.Id == id) is { } rule)
            {
                OpenAdvancedRuleEditor(rule);
            }
        }

        private void AdvancedRuleDeleteButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { Tag: string id })
            {
                return;
            }

            _workingAdvancedRules.RemoveAll(r => r.Id == id);
            if (_editingAdvancedRuleId == id)
            {
                AdvancedRuleEditorBorder.Visibility = Visibility.Collapsed;
                _editingAdvancedRuleId = null;
            }

            RefreshAdvancedRulesList();
            SetUnsavedChanges(true);
        }

        private void AddAdvancedNotificationButton_Click(object sender, RoutedEventArgs e) => OpenAdvancedRuleEditor(null);

        /// <summary>פותח את העורך המשותף: התראה חדשה (existing==null) או עריכה של קיימת.</summary>
        private void OpenAdvancedRuleEditor(AdvancedNotificationRule? existing)
        {
            _editingAdvancedRuleId = existing?.Id;
            AdvancedRuleEditorTitle.Text = existing is null ? "התראה חדשה" : "עריכת התראה";

            AdvancedRuleZmanComboBox.Items.Clear();
            IReadOnlyList<ZmanEntry> entries = ComputeZmanEntriesForSettingsUi();
            foreach (ZmanEntry entry in entries)
            {
                AdvancedRuleZmanComboBox.Items.Add(new ComboBoxItem { Content = entry.DisplayName, Tag = entry.Key });
            }

            int zmanIndex = existing is null ? -1 : entries.ToList().FindIndex(entry => entry.Key == existing.ZmanName);
            AdvancedRuleZmanComboBox.SelectedIndex = entries.Count == 0 ? -1 : Math.Max(0, zmanIndex);

            AdvancedRuleMinutesTextBox.Text = FormatMinutesAsHhMm(existing?.MinutesBefore ?? 10);

            AdvancedRuleShowPopupCheckBox.IsChecked = existing?.ShowPopup ?? true;
            AdvancedRuleToastDurationTextBox.Value = existing?.ToastDurationSeconds ?? 15.0;
            AdvancedRuleToastDurationPanel.IsEnabled = AdvancedRuleShowPopupCheckBox.IsChecked == true;

            AdvancedRulePlaySoundCheckBox.IsChecked = existing?.PlaySound ?? false;
            AdvancedRuleSoundDetailsPanel.IsEnabled = AdvancedRulePlaySoundCheckBox.IsChecked == true;

            AdvancedRuleSoundSourceComboBox.SelectedIndex = (existing?.SoundSource ?? NotificationSoundSourceMode.Fixed) switch
            {
                NotificationSoundSourceMode.Voice => 0,
                NotificationSoundSourceMode.CustomFile => 2,
                _ => 1,
            };

            AdvancedRuleCustomSoundPathTextBox.Text = existing?.SoundPath ?? string.Empty;

            int fixedIndex = existing is null ? -1 : Array.IndexOf(FixedSoundKeys, existing.FixedSoundName);
            AdvancedRuleFixedSoundComboBox.SelectedIndex = fixedIndex >= 0 ? fixedIndex : 0;

            RefreshVoiceKitComboBox(AdvancedRuleVoiceKitComboBox);
            SelectVoiceKitInComboBox(AdvancedRuleVoiceKitComboBox, existing?.VoiceKitFolderName);

            UpdateAdvancedRuleSoundSourcePanels();

            AdvancedRuleTestToggle.IsChecked = false;
            AdvancedRuleEditorBorder.Visibility = Visibility.Visible;
            ScrollElementIntoViewWhenReady(AdvancedRuleEditorBorder);
        }

        private void AdvancedRuleShowPopupCheckBox_CheckedChanged(object sender, RoutedEventArgs e) =>
            AdvancedRuleToastDurationPanel.IsEnabled = AdvancedRuleShowPopupCheckBox.IsChecked == true;

        private void AdvancedRulePlaySoundCheckBox_CheckedChanged(object sender, RoutedEventArgs e) =>
            AdvancedRuleSoundDetailsPanel.IsEnabled = AdvancedRulePlaySoundCheckBox.IsChecked == true;

        private void AdvancedRuleSoundSourceComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
            UpdateAdvancedRuleSoundSourcePanels();

        private NotificationSoundSourceMode GetSelectedAdvancedRuleSoundSource() => AdvancedRuleSoundSourceComboBox.SelectedIndex switch
        {
            0 => NotificationSoundSourceMode.Voice,
            2 => NotificationSoundSourceMode.CustomFile,
            _ => NotificationSoundSourceMode.Fixed,
        };

        private void UpdateAdvancedRuleSoundSourcePanels()
        {
            NotificationSoundSourceMode selected = GetSelectedAdvancedRuleSoundSource();
            AdvancedRuleVoiceKitComboBox.Visibility = selected == NotificationSoundSourceMode.Voice ? Visibility.Visible : Visibility.Collapsed;
            AdvancedRuleFixedSoundComboBox.Visibility = selected == NotificationSoundSourceMode.Fixed ? Visibility.Visible : Visibility.Collapsed;
            AdvancedRuleCustomSoundDetailsPanel.Visibility = selected == NotificationSoundSourceMode.CustomFile ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void AdvancedRuleBrowseSoundButton_Click(object sender, RoutedEventArgs e)
        {
            string? path = await BrowseForSoundFileAsync();
            if (path is not null && !_closed)
            {
                AdvancedRuleCustomSoundPathTextBox.Text = path;
                AdvancedRuleSoundSourceComboBox.SelectedIndex = 2;
            }
        }

        private string SelectedAdvancedRuleZman() =>
            (AdvancedRuleZmanComboBox.SelectedItem as ComboBoxItem)?.Tag as string ?? ZmanimCalendar.AllZmanNames[0];

        /// <summary>"נסוי" בעורך: מציג את ההתראה לפי מה שבעורך, גם לפני שמירה.</summary>
        private void AdvancedRuleTestToggle_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (AdvancedRuleTestToggle.IsChecked != true)
            {
                return;
            }

            string zmanName = SelectedAdvancedRuleZman();
            int minutesBefore = ParseHhMmToMinutes(AdvancedRuleMinutesTextBox.Text, 10);
            ZmanEntry? testEntry = ResolveTestZmanEntry(zmanName);
            string testDisplayName = testEntry is not null ? ZmanimCalendar.GetPopupDisplayName(testEntry) : zmanName;

            Action? replaySound = null;
            if (AdvancedRulePlaySoundCheckBox.IsChecked == true)
            {
                NotificationSoundSourceMode selectedSource = GetSelectedAdvancedRuleSoundSource();
                var testRule = new AdvancedNotificationRule
                {
                    PlaySound = true,
                    SoundSource = selectedSource,
                    SoundPath = selectedSource == NotificationSoundSourceMode.CustomFile ? AdvancedRuleCustomSoundPathTextBox.Text : null,
                    FixedSoundName = FixedSoundKeys[Math.Clamp(AdvancedRuleFixedSoundComboBox.SelectedIndex, 0, FixedSoundKeys.Length - 1)],
                    VoiceKitFolderName = (AdvancedRuleVoiceKitComboBox.SelectedItem as ComboBoxItem)?.Tag as string,
                    ZmanName = zmanName,
                    MinutesBefore = minutesBefore,
                };
                replaySound = () => NotificationSoundService.PlayForAdvancedRule(testRule, testEntry?.Time, testEntry?.VoiceKey);
            }

            if (AdvancedRuleShowPopupCheckBox.IsChecked == true)
            {
                double previewDuration = Math.Max(1, NumberOrDefault(AdvancedRuleToastDurationTextBox, 15.0));
                ToastNotificationWindow.Show(testDisplayName, minutesBefore, ResolveTestTimeText(zmanName), isTest: true, previewDuration, testEntry?.Time, replaySound);
            }

            replaySound?.Invoke();
            AdvancedRuleTestToggle.IsChecked = false;
        }

        private void AdvancedRuleEditorCancelButton_Click(object sender, RoutedEventArgs e)
        {
            AdvancedRuleEditorBorder.Visibility = Visibility.Collapsed;
            _editingAdvancedRuleId = null;
        }

        private void AdvancedRuleEditorSaveButton_Click(object sender, RoutedEventArgs e)
        {
            AdvancedNotificationRule? existing = _editingAdvancedRuleId is null ? null : _workingAdvancedRules.FirstOrDefault(r => r.Id == _editingAdvancedRuleId);
            NotificationSoundSourceMode selectedSource = GetSelectedAdvancedRuleSoundSource();

            var rule = new AdvancedNotificationRule
            {
                Id = _editingAdvancedRuleId ?? Guid.NewGuid().ToString("N"),
                ZmanName = SelectedAdvancedRuleZman(),
                MinutesBefore = ParseHhMmToMinutes(AdvancedRuleMinutesTextBox.Text, 10),
                Enabled = existing?.Enabled ?? true,
                ShowPopup = AdvancedRuleShowPopupCheckBox.IsChecked == true,
                ToastDurationSeconds = Math.Max(1, NumberOrDefault(AdvancedRuleToastDurationTextBox, 15.0)),
                PlaySound = AdvancedRulePlaySoundCheckBox.IsChecked == true,
                SoundSource = selectedSource,
                SoundPath = selectedSource == NotificationSoundSourceMode.CustomFile && !string.IsNullOrWhiteSpace(AdvancedRuleCustomSoundPathTextBox.Text)
                    ? AdvancedRuleCustomSoundPathTextBox.Text
                    : null,
                FixedSoundName = FixedSoundKeys[Math.Clamp(AdvancedRuleFixedSoundComboBox.SelectedIndex, 0, FixedSoundKeys.Length - 1)],
                VoiceKitFolderName = (AdvancedRuleVoiceKitComboBox.SelectedItem as ComboBoxItem)?.Tag as string,
            };

            int existingIndex = existing is null ? -1 : _workingAdvancedRules.IndexOf(existing);
            if (existingIndex >= 0)
            {
                _workingAdvancedRules[existingIndex] = rule;
            }
            else
            {
                _workingAdvancedRules.Add(rule);
            }

            AdvancedRuleEditorBorder.Visibility = Visibility.Collapsed;
            _editingAdvancedRuleId = null;
            RefreshAdvancedRulesList();
            SetUnsavedChanges(true);
        }

        /// <summary>גולל לאלמנט אחרי סבב הפריסה הבא, כשהגודל והמיקום שלו כבר ידועים.</summary>
        private void ScrollElementIntoViewWhenReady(FrameworkElement element, Rect? targetRect = null)
        {
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                if (_closed || element.XamlRoot is null)
                {
                    return;
                }

                var options = new BringIntoViewOptions { AnimationDesired = true };
                if (targetRect is Rect rect)
                {
                    options.TargetRect = rect;
                }

                element.StartBringIntoView(options);
            });
        }

        // ===================== חלקים נפתחים =====================

        private readonly List<List<Expander>> _accordionGroups = new();
        private readonly Dictionary<Expander, string> _accordionTitles = new();

        /// <summary>קבוצת חלקים נפתחים שרק אחד מהם פתוח בכל רגע.</summary>
        private void ConfigureAccordionGroup(params Expander[] items)
        {
            _accordionGroups.Add(items.ToList());
            foreach (Expander expander in items)
            {
                BuildAccordionHeader(expander);
                expander.Expanding += (sender, _) =>
                {
                    foreach (Expander other in items.Where(other => other != sender && other.IsExpanded))
                    {
                        other.IsExpanded = false;
                    }

                    ScrollElementIntoViewWhenReady(sender);
                };
            }
        }

        /// <summary>כותרת בסגנון כרטיס: סמליל (מ-Tag) וטקסט (מ-Header).</summary>
        private void BuildAccordionHeader(Expander expander)
        {
            string title = expander.Header as string ?? string.Empty;
            var header = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (expander.Tag is string glyph)
            {
                header.Children.Add(new FontIcon { Glyph = glyph, FontSize = 20, Margin = new Thickness(2, 0, 20, 0) });
            }

            header.Children.Add(new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center, Style = AppStyle("BodyTextBlockStyle") });
            expander.Header = header;
            AutomationProperties.SetName(expander, title);
            _accordionTitles[expander] = title;
        }

        private void ConfigureAccordionGroups()
        {
            ConfigureAccordionGroup(FontColorAccordionHeader, BackgroundAccordionHeader, BorderAccordionHeader);
            ConfigureAccordionGroup(OverlayTimeAccordionHeader, OverlayDayParashaAccordionHeader, OverlayHebrewAccordionHeader, OverlayGregorianAccordionHeader, OverlayHolidayAccordionHeader);
            ConfigureAccordionGroup(ToastSettingsAccordionHeader);
        }

        /// <summary>במעבר עמוד כל החלקים הפתוחים נסגרים, כדי שהעמוד ייפתח נקי.</summary>
        private void CollapseAllAccordionSections()
        {
            foreach (Expander expander in _accordionGroups.SelectMany(group => group).Where(e => e.IsExpanded))
            {
                expander.IsExpanded = false;
            }
        }

        private void OverlayItemCustomStyleCheckBox_CheckedChanged(object sender, RoutedEventArgs e)
        {
            if (sender is not CheckBox cb)
            {
                return;
            }

            ContentControl? panel = cb == OverlayTimeCustomStyleCheckBox ? OverlayTimeStylePanel
                : cb == OverlayGregorianCustomStyleCheckBox ? OverlayGregorianStylePanel
                : cb == OverlayHebrewCustomStyleCheckBox ? OverlayHebrewStylePanel
                : cb == OverlayDayParashaCustomStyleCheckBox ? OverlayDayParashaStylePanel
                : cb == OverlayHolidayCustomStyleCheckBox ? OverlayHolidayStylePanel
                : null;

            if (panel is not null)
            {
                panel.IsEnabled = cb.IsChecked == true;
            }
        }

        private void OverlayEnabledCheckBox_CheckedChanged(object sender, RoutedEventArgs e) =>
            OverlayDetailsPanel.IsEnabled = OverlayEnabledCheckBox.IsOn;

        private void OverlayPositionComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoading)
            {
                return;
            }

            bool isCustom = OverlayPositionComboBox.SelectedIndex == (int)OverlayPosition.Custom;
            OverlayCustomPositionGrid.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
            OverlayCustomPositionExplanationText.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>מקבל גם פסיק עשרוני ("40,71"); ערך לא תקין או NaN/אינסוף מחזיר את ברירת המחדל.</summary>
        internal static double ParseDoubleOrDefault(string text, double fallback)
        {
            string normalized = (text ?? string.Empty).Trim().Replace(',', '.');
            return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value)
                ? value
                : fallback;
        }

        /// <summary>כמו ParseDoubleOrDefault, ומגביל לטווח (גודל גופן 0 למשל מפיל את הוידג'ט).</summary>
        internal static double ParseClamped(string text, double fallback, double min, double max) =>
            Math.Clamp(ParseDoubleOrDefault(text, fallback), min, max);

        /// <summary>ערך NumberBox; שדה ריק או לא תקין (NaN) מחזיר את ברירת המחדל.</summary>
        internal static double NumberOrDefault(NumberBox box, double fallback) =>
            double.IsFinite(box.Value) ? box.Value : fallback;

        internal static double NumberClamped(NumberBox box, double fallback, double min, double max) =>
            Math.Clamp(NumberOrDefault(box, fallback), min, max);

        private const double MinFontSize = 6;
        private const double MaxFontSize = 200;

        private static void SelectComboItemByTag(ComboBox combo, string? tag, int fallbackIndex)
        {
            int index = combo.Items.OfType<ComboBoxItem>().ToList().FindIndex(item => (string?)item.Tag == tag);
            combo.SelectedIndex = index >= 0 ? index : fallbackIndex;
        }

        /// <summary>"1:15" = 75 דקות; בלי נקודתיים, כל הטקסט הוא דקות. קלט לא תקין מחזיר את ברירת המחדל.</summary>
        private static int ParseHhMmToMinutes(string text, int fallbackMinutes)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return fallbackMinutes;
            }

            string trimmed = text.Trim();
            int colonIndex = trimmed.IndexOf(':');
            if (colonIndex < 0)
            {
                return int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int plainMinutes)
                    ? Math.Max(0, plainMinutes)
                    : fallbackMinutes;
            }

            _ = int.TryParse(trimmed[..colonIndex], NumberStyles.Integer, CultureInfo.InvariantCulture, out int hours);
            _ = int.TryParse(trimmed[(colonIndex + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int minutes);
            return Math.Max(0, (hours * 60) + minutes);
        }

        private static string FormatMinutesAsHhMm(int totalMinutes)
        {
            int safeMinutes = Math.Max(0, totalMinutes);
            return $"{safeMinutes / 60}:{safeMinutes % 60:00}";
        }

        private WidgetPositionMode ResolvePositionMode()
        {
            if (PositionChevronRadio.IsChecked == true)
            {
                return WidgetPositionMode.ChevronAttached;
            }

            // מיקום הגרירה נשמר כל עוד לא נגעו בהגדרות המרחק מאז הטעינה
            return _freeDragPreserved && HasCurrentFreeDragPosition() ? WidgetPositionMode.FreeDrag : WidgetPositionMode.CustomEdgeOffset;
        }

        /// <summary>גרירה שקרתה בזמן שהחלון פתוח נשמרת, אלא אם המיקום נערך כאן.</summary>
        private WidgetPositionMode ResolvePositionModeForSave() =>
            !_positionTouched && HasCurrentFreeDragPosition() ? WidgetPositionMode.FreeDrag : ResolvePositionMode();

        private static bool HasCurrentFreeDragPosition()
        {
            AppSettings current = SettingsService.Current;
            return current.PositionMode == WidgetPositionMode.FreeDrag && current.FreeDragLeft.HasValue && current.FreeDragTop.HasValue;
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e) => SaveSettings(closeAfter: true);

        /// <summary>"החלה": שומר ומשאיר את החלון פתוח.</summary>
        private void ApplyButton_Click(object sender, RoutedEventArgs e) => SaveSettings(closeAfter: false);

        private void SaveSettings(bool closeAfter)
        {
            AppSettings current = SettingsService.Current;

            // השעון הידני מעוגן מחדש רק אם נערך או הופעל עכשיו; אחרת כל שמירה הייתה מחזירה אותו אחורה
            bool manualFieldsEdited = ManualDatePicker.Date?.Date != _loadedManualDate || ManualTimeTextBox.Text != _loadedManualTimeText;
            bool manualTurnedOn = UseManualDateTimeCheckBox.IsOn && !current.UseManualDateTime;
            long manualBaseTicks = current.ManualDateTimeBaseTicks;
            long manualSetAtUtcTicks = current.ManualDateTimeSetAtUtcTicks;
            if (manualFieldsEdited || manualTurnedOn)
            {
                DateTime manualDate = ManualDatePicker.Date?.Date ?? DateTime.Today;
                TimeSpan manualTime = TimeSpan.TryParse(ManualTimeTextBox.Text, CultureInfo.InvariantCulture, out TimeSpan parsedTime) ? parsedTime : DateTime.Now.TimeOfDay;
                manualBaseTicks = (manualDate + manualTime).Ticks;
                manualSetAtUtcTicks = DateTime.UtcNow.Ticks;
            }

            // "הכל מסומן" נשמר כ-null, כדי שזמנים שיתווספו בעתיד יוצגו אוטומטית
            List<string> checkedZmanNames = _zmanVisibilityCheckBoxes.Where(kvp => kvp.Value.IsChecked == true).Select(kvp => kvp.Key).ToList();
            List<string>? visibleZmanNames = _zmanVisibilityCheckBoxes.Count == 0
                ? current.VisibleZmanNames // הרשימה לא נבנתה (שגיאת חישוב) - לא מוחקים
                : checkedZmanNames.Count == _zmanVisibilityCheckBoxes.Count ? null : checkedZmanNames;

            // כללים של זמנים מוסתרים (בלי שורה בעמוד) נשמרים כמו שהם
            var rowZmanNames = new HashSet<string>(_zmanRuleRows.Select(row => row.ZmanName));
            List<ZmanNotificationRule> hiddenZmanRules = current.ZmanNotificationRules.Where(rule => !rowZmanNames.Contains(rule.ZmanName)).ToList();

            int locationIndex = LocationPresetComboBox.SelectedIndex;
            string locationName = locationIndex >= 0 && locationIndex < LocationPresets.Length
                ? LocationPresets[locationIndex].Name
                : !string.IsNullOrWhiteSpace(_working.LocationName) && !LocationPresets.Any(p => p.Name == _working.LocationName)
                    ? _working.LocationName // שם מותאם אישית קיים נשמר
                    : "מיקום מותאם אישית";

            var s = new AppSettings
            {

                // --- הוידג'ט: מיקום ---
                ShowWidget = ShowWidgetCheckBox.IsOn,
                PositionMode = ResolvePositionModeForSave(),
                CustomOffsetSide = CustomOffsetSideComboBox.SelectedIndex == 1 ? WidgetAttachSide.Left : WidgetAttachSide.Right,
                CustomOffsetPixels = NumberOrDefault(CustomOffsetPixelsTextBox, 250.0),
                LockWidgetPosition = LockWidgetPositionCheckBox.IsOn,
                LockOverlayPosition = LockOverlayPositionCheckBox.IsOn,
                FreeDragLeft = current.FreeDragLeft,
                FreeDragTop = current.FreeDragTop,

                // אין להם פקד; נשמרים כמו שהם
                ShowTopLine = _working.ShowTopLine,
                ShowBottomLine = _working.ShowBottomLine,
                SwapLineOrder = _working.SwapLineOrder,

                // --- הוידג'ט: גופן וצבע ---
                UseCustomFont = UseCustomFontCheckBox.IsChecked == true,
                FontFamilyName = string.IsNullOrWhiteSpace(FontFamilyTextBox.Text) ? "Segoe UI" : FontFamilyTextBox.Text.Trim(),
                FontSize = NumberClamped(FontSizeTextBox, 12.0, MinFontSize, MaxFontSize),
                UseCustomTextColor = UseCustomColorCheckBox.IsChecked == true,
                CustomTextColorHex = TextColorPicker.SelectedColorHex,

                ZmanimPopupAlignment = (ZmanimPopupAlignment)Math.Max(0, ZmanimPopupAlignmentComboBox.SelectedIndex),
                ZmanimPopupCalendarOnTop = ZmanimPopupOrderComboBox.SelectedIndex == 1,
                ZmanimPopupHebrewCalendarLeads = BothModeLeadComboBox.SelectedIndex != 1,
                StartWithWindows = StartWithWindowsCheckBox.IsOn,
                CheckForUpdates = CheckForUpdatesCheckBox.IsOn,
                HideWindowsClock = HideWindowsClockCheckBox.IsOn,
                HideWindowsClockReduceGap = ReduceGapCheckBox.IsChecked == true,
                ExplorerAutoLaunchMode = (ExplorerAutoLaunchMode)Math.Max(0, ExplorerAutoLaunchModeComboBox.SelectedIndex),
                ShowGregorianClock = ShowGregorianClockCheckBox.IsOn,
                GregorianClockSide = GregorianSideLeftRadio.IsChecked == true ? WidgetAttachSide.Left : WidgetAttachSide.Right,
                ShowGregorianSeparator = ShowGregorianSeparatorCheckBox.IsChecked == true,
                GregorianDateFormat = (GregorianDateFormatComboBox.SelectedItem as ComboBoxItem)?.Tag as string ?? "dd/MM/yyyy",
                ShowHolidayPanel = ShowHolidayPanelCheckBox.IsOn,
                HolidayPanelSide = HolidaySideBetweenRadio.IsChecked == true ? HolidayPanelPosition.BetweenHebrewAndGregorian
                    : HolidaySideLeftRadio.IsChecked == true ? HolidayPanelPosition.FarLeft
                    : HolidayPanelPosition.FarRight,
                ShowHolidaySeparator = ShowHolidaySeparatorCheckBox.IsChecked == true,
                Holidays = ReadHolidaySettingsFromControls(),

                // --- הוידג'ט: רקע וקו מתאר ---
                UseCustomBackgroundColor = UseCustomBackgroundCheckBox.IsChecked == true,
                WidgetBackgroundColorHex = BackgroundColorPicker.SelectedColorHex,
                WidgetBackgroundOpacity = BackgroundColorPicker.OpacityValue,
                UseWidgetBorder = UseWidgetBorderCheckBox.IsChecked == true,
                WidgetBorderColorHex = WidgetBorderColorPicker.SelectedColorHex,
                WidgetBorderThickness = NumberClamped(WidgetBorderThicknessTextBox, 1.0, 0, 20),

                // --- מיקום וזמנים; ערך לא תקין משאיר את הקודם ---
                LocationName = locationName,
                Latitude = NumberClamped(LatitudeTextBox, _working.Latitude, -90, 90),
                Longitude = NumberClamped(LongitudeTextBox, _working.Longitude, -180, 180),
                ElevationMeters = NumberClamped(ElevationTextBox, _working.ElevationMeters, -500, 9000),
                TimeZoneId = string.IsNullOrWhiteSpace(TimeZoneTextBox.Text) ? "Israel Standard Time" : TimeZoneTextBox.Text.Trim(),
                HebrewDayChangeMode = HebrewDayChangeTzeitRadio.IsChecked == true
                    ? HebrewDayChangeMode.AtTzeitHakochavim
                    : HebrewDayChangeSunsetRadio.IsChecked == true
                        ? HebrewDayChangeMode.AtSunset
                        : HebrewDayChangeMode.Midnight,
                CandleLightingMinutesBeforeSunset = _candleLightingMinutesBeforeSunset,
                TzeitHakochavimMinutesAfterSunset = _tzeitMinutesAfterSunsetOverride,
                ZmanCustomizations = _zmanCustomizations.Values.Select(c => new ZmanCustomization
                {
                    BaseZmanName = c.BaseZmanName,
                    CustomName = c.CustomName,
                    MethodOverride = c.MethodOverride,
                }).ToList(),
                ZmanDuplicateRows = _zmanDuplicateRows.Select(d => new ZmanDuplicateRow
                {
                    Id = d.Id,
                    BaseZmanName = d.BaseZmanName,
                    CustomName = d.CustomName,
                    Method = d.Method,
                }).ToList(),
                DefaultZmanCalculationMethod = SelectedGlobalMethod(),
                CandleLightingByLuach = _candleLightingByLuach,
                RoundZmanimLechumra = RoundZmanimLechumraCheckBox.IsOn,
                VisibleZmanNames = visibleZmanNames,

                // --- תאריך ושעה ---
                UseManualDateTime = UseManualDateTimeCheckBox.IsOn,
                ManualDateTimeBaseTicks = manualBaseTicks,
                ManualDateTimeSetAtUtcTicks = manualSetAtUtcTicks,
                Use12HourFormat = TimeFormat12Radio.IsChecked == true,
                ShowSecondsInTime = ShowSecondsCheckBox.IsOn,

                // --- התראות ---
                NotificationsEnabled = NotificationsEnabledCheckBox.IsOn,
                DisableNotificationsOnShabbatAndChagim = DisableNotificationsOnShabbatCheckBox.IsOn,
                NotificationShowPopup = NotificationShowPopupCheckBox.IsOn,
                NotificationToastDurationSeconds = Math.Max(1, NumberOrDefault(NotificationToastDurationTextBox, 15.0)),
                SnoozeDurationMinutes = Math.Max(1, (int)NumberOrDefault(SnoozeDurationMinutesTextBox, 2)),
                NotificationToastPositionMode = (ToastPositionMode)Math.Clamp(NotificationToastPositionComboBox.SelectedIndex, 0, Enum.GetValues<ToastPositionMode>().Length - 1),
                NotificationToastCustomX = NumberOrDefault(NotificationToastCustomXTextBox, 100),
                NotificationToastCustomY = NumberOrDefault(NotificationToastCustomYTextBox, 100),
                NotificationPlaySound = NotificationPlaySoundCheckBox.IsOn,
                NotificationSoundSource = GetSelectedNotificationSoundSource(),
                NotificationFixedSoundName = FixedSoundKeys[Math.Clamp(NotificationFixedSoundComboBox.SelectedIndex, 0, FixedSoundKeys.Length - 1)],
                NotificationCustomSoundPath = string.IsNullOrWhiteSpace(NotificationCustomSoundPathTextBox.Text) ? null : NotificationCustomSoundPathTextBox.Text,
                NotificationVoiceKitFolderName = (NotificationVoiceKitComboBox.SelectedItem as ComboBoxItem)?.Tag as string,
                ZmanNotificationRules = _zmanRuleRows.Select(row =>
                {
                    (string? path, string? fixedName, bool useVoice) = ReadSoundComboSelection(row.SoundComboBox);
                    return new ZmanNotificationRule
                    {
                        ZmanName = row.ZmanName,
                        Enabled = row.EnabledCheckBox.IsChecked == true,
                        MinutesBefore = ParseHhMmToMinutes(row.MinutesTextBox.Text, 10),
                        SoundOverridePath = path,
                        SoundOverrideFixedName = fixedName,
                        SoundOverrideUseVoice = useVoice,
                    };
                }).Concat(hiddenZmanRules).ToList(),
                AdvancedNotificationRules = _workingAdvancedRules.Select(CloneAdvancedRule).ToList(),
                // נקבעים בכפתורי לוח הזמנים, ולכן נלקחים מהערך העדכני
                ZmanimPopupCalendarMode = current.ZmanimPopupCalendarMode,
                ZmanimPopupZmanimExpanded = current.ZmanimPopupZmanimExpanded,

                // --- שולחן העבודה ---
                OverlayEnabled = OverlayEnabledCheckBox.IsOn,
                OverlayShowTime = _overlayShowState.GetValueOrDefault("Time"),
                OverlayShowGregorianDate = _overlayShowState.GetValueOrDefault("GregorianDate"),
                OverlayShowHebrewDate = _overlayShowState.GetValueOrDefault("HebrewDate"),
                OverlayShowDayAndParasha = _overlayShowState.GetValueOrDefault("DayParasha"),
                OverlayShowHoliday = _overlayShowState.GetValueOrDefault("Holiday"),
                OverlayPositionMode = (OverlayPosition)Math.Max(0, OverlayPositionComboBox.SelectedIndex),
                OverlayCustomX = NumberOrDefault(OverlayCustomXTextBox, 100),
                OverlayCustomY = NumberOrDefault(OverlayCustomYTextBox, 100),
                OverlayFontFamilyName = string.IsNullOrWhiteSpace(OverlayFontFamilyTextBox.Text) ? "Segoe UI" : OverlayFontFamilyTextBox.Text.Trim(),
                OverlayFontSize = NumberClamped(OverlayFontSizeTextBox, 26.0, MinFontSize, MaxFontSize),
                OverlayTextColorHex = OverlayColorPicker.SelectedColorHex,
                OverlayAlwaysOnTop = OverlayAlwaysOnTopCheckBox.IsOn,

                OverlayTimeStyle = SaveOverlayItemStyle(OverlayTimeCustomStyleCheckBox, OverlayTimeFontFamilyTextBox, OverlayTimeFontSizeTextBox, OverlayTimeColorPicker),
                OverlayGregorianDateStyle = SaveOverlayItemStyle(OverlayGregorianCustomStyleCheckBox, OverlayGregorianFontFamilyTextBox, OverlayGregorianFontSizeTextBox, OverlayGregorianColorPicker),
                OverlayHebrewDateStyle = SaveOverlayItemStyle(OverlayHebrewCustomStyleCheckBox, OverlayHebrewFontFamilyTextBox, OverlayHebrewFontSizeTextBox, OverlayHebrewColorPicker),
                OverlayDayParashaStyle = SaveOverlayItemStyle(OverlayDayParashaCustomStyleCheckBox, OverlayDayParashaFontFamilyTextBox, OverlayDayParashaFontSizeTextBox, OverlayDayParashaColorPicker),
                OverlayHolidayStyle = SaveOverlayItemStyle(OverlayHolidayCustomStyleCheckBox, OverlayHolidayFontFamilyTextBox, OverlayHolidayFontSizeTextBox, OverlayHolidayColorPicker),
                OverlayItemOrder = new List<string>(_workingOverlayOrder),
            };

            // הפעלה מחדש של Explorer שנדחתה מסימון "צמצום הרווח" (ראו ReduceGapCheckBox_CheckedChanged)
            if (_reduceGapRestartPendingOnSave && s.HideWindowsClock && s.HideWindowsClockReduceGap)
            {
                WindowsClockVisibilityService.ApplyFullEffectWithRestart(true);
            }

            _reduceGapRestartPendingOnSave = false;

            // נתונים פנימיים בלי פקד; אחרי ההפעלה מחדש של Explorer, שמעדכנת את זמן ההפעלה
            s.LastUpdateCheckUtc = SettingsService.Current.LastUpdateCheckUtc;
            s.LastKnownExplorerStartTimeUtc = SettingsService.Current.LastKnownExplorerStartTimeUtc;
            s.AutoRestartExplorerOnLaunch = SettingsService.Current.AutoRestartExplorerOnLaunch;

            bool clockHiddenChanged = s.HideWindowsClock != SettingsService.Current.HideWindowsClock;

            SettingsService.Save(s);
            if (clockHiddenChanged && WindowsClockVisibilityService.GetMode() == WindowsClockMode.Legacy)
            {
                WindowsClockVisibilityService.SetPolicyValue(s.HideWindowsClock);
            }

            // רק הוידג'ט מסתיר. החזרה נעשית גם מכאן, למקרה שהוידג'ט נסגר בכוח והשעון נשאר מוסתר.
            if (!s.HideWindowsClock)
            {
                WindowsClockVisibilityService.ClearLegacyPolicyOnNative();
                WindowsClockVisibilityService.RestoreNow();
            }

            if (s.StartWithWindows != StartupService.IsEnabled())
            {
                StartupService.SetEnabled(s.StartWithWindows);
            }

            SetUnsavedChanges(false);

            if (closeAfter)
            {
                CloseWindow();
            }
        }

        private async void CancelButton_Click(object sender, RoutedEventArgs e) =>
            await RunSafeAsync("CloseSettings", RequestCloseAsync);

        /// <summary>ממלא את כל הפקדים בברירות המחדל (עדיין בלי לשמור).</summary>
        internal void ResetControlsToDefaults()
        {
            _working = new AppSettings();
            LoadFromSettings(_working);
            _positionTouched = true;

            // בטעינה רגילה המצב נקרא מה-Registry; בשחזור - ברירת המחדל
            StartWithWindowsCheckBox.IsOn = _working.StartWithWindows;
            SetUnsavedChanges(true);
        }

        private async void RestoreDefaultsButton_Click(object sender, RoutedEventArgs e)
        {
            MessageBoxResult result = await AppMessageBoxWindow.ShowAsync(
                "לשחזר את כל ההגדרות לברירת המחדל? פעולה זו תמחק את כל ההתאמות האישיות.",
                "שחזור ברירות מחדל",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                this);

            if (result != MessageBoxResult.Yes || _closed)
            {
                return;
            }

            // רווח שצומצם בפועל נשאר מצומצם גם אחרי השחזור, עד הפעלה מחדש של Explorer
            bool wasReducingGap = SettingsService.Current.HideWindowsClockReduceGap &&
                WindowsClockVisibilityService.GetMode() == WindowsClockMode.Legacy;
            ResetControlsToDefaults();

            if (wasReducingGap)
            {
                MessageBoxResult restoreConfirm = await AppMessageBoxWindow.ShowAsync(
                    "'צמצם גם את הרווח הריק' היה מסומן - הרווח נשאר מצומצם גם אחרי שחזור ברירות המחדל, כדי להחזיר אותו לקדמותו יש להפעיל מחדש את Explorer (שולחן העבודה ושורת המשימות ייעלמו וייטענו מחדש לרגע). להפעיל מחדש עכשיו?",
                    "אישור הפעלה מחדש של Explorer",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning,
                    this);

                if (restoreConfirm == MessageBoxResult.Yes)
                {
                    WindowsClockVisibilityService.ApplyFullEffectWithRestart(false);
                }
            }
        }

        /// <summary>מריץ פעולה אסינכרונית מאירוע UI ורושם חריגה ל-errors.log.</summary>
        private static async Task RunSafeAsync(string source, Func<Task> action)
        {
            try
            {
                await action();
            }
            catch (Exception ex)
            {
                ErrorLog.Write(source, ex);
            }
        }

        private Style LocalStyle(string key) =>
            (Style)(RootGrid.Resources.TryGetValue(key, out object? value) ? value : Application.Current.Resources[key]);

        private static Style AppStyle(string key) => (Style)Application.Current.Resources[key];
    }
}
