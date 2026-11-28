using HebrewTaskbarWidget.Interop;
using HebrewTaskbarWidget.Models;
using HebrewTaskbarWidget.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace HebrewTaskbarWidget
{
    /// <summary>עריכת זמן בודד: שם, שיטת חישוב, הדלקת נרות/צאת הכוכבים ושורה כפולה בשיטה אחרת.
    /// מחיקת אחת משתי השורות משאירה את השנייה כהגדרה היחידה.</summary>
    public sealed partial class ZmanEditDialog : Window
    {
        private const double DialogWidth = 400.0;

        private readonly string _baseZmanName;
        private readonly bool _isCandleLighting;
        private readonly bool _isTzeit;
        private readonly ZmanCalculationMethod _globalDefaultMethod;
        private readonly Func<ZmanCalculationMethod, DateTime?> _computeTimeForMethod;

        private ZmanDuplicateRow? _duplicate;

        /// <summary>כמה דקות מדליקים לפי הלוח שנבחר כשיטה הכללית, או null אם השיטה הכללית אינה לוח.</summary>
        private readonly int? _luachCandleLightingMinutes;

        /// <summary>השם שמוצג כשאין שם מותאם אישית - שמירה בלי לשנותו אינה יוצרת שם מותאם.</summary>
        private readonly string _defaultDisplayName;

        private Window? _owner;
        private bool _dialogResult;
        private bool _closed;
        private double _fittedScale;

        public string? ResultCustomName { get; private set; }
        public ZmanCalculationMethod? ResultMethodOverride { get; private set; }
        public int ResultCandleLightingMinutes { get; private set; }
        public bool ResultCandleLightingByLuach { get; private set; }
        public int? ResultTzeitMinutesOverride { get; private set; }
        public ZmanDuplicateRow? ResultDuplicateRow { get; private set; }

        public ZmanEditDialog(
            string baseZmanName,
            string? currentCustomName,
            ZmanCalculationMethod? currentMethodOverride,
            int currentCandleLightingMinutes,
            bool currentCandleLightingByLuach,
            int? luachCandleLightingMinutes,
            int? currentTzeitMinutesOverride,
            ZmanDuplicateRow? existingDuplicate,
            ZmanCalculationMethod globalDefaultMethod,
            Func<ZmanCalculationMethod, DateTime?> computeTimeForMethod)
        {
            InitializeComponent();

            WindowHelper.ConfigureFloating(this, transparent: true, topmost: true);
            WindowHelper.SetAppIcon(this);
            AppTheme.Attach(this);
            AppMessageBoxWindow.AttachShadow(ShadowHost, RootBorder);

            // שקוף עד שהגודל נקבע לפי התוכן, כדי שלא ייראה הבהוב בגודל ברירת המחדל
            RootGrid.Opacity = 0;
            RootGrid.Loaded += RootGrid_Loaded;
            RootGrid.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(Root_KeyDown), handledEventsToo: true);
            Closed += (_, _) =>
            {
                _closed = true;
                if (RootGrid.XamlRoot is { } root)
                {
                    root.Changed -= XamlRoot_Changed;
                }
            };

            _baseZmanName = baseZmanName;
            _isCandleLighting = baseZmanName == ZmanimCalendar.NameCandleLighting;
            _isTzeit = baseZmanName == ZmanimCalendar.NameTzeitHakochavim;
            _globalDefaultMethod = globalDefaultMethod;
            _computeTimeForMethod = computeTimeForMethod;
            _luachCandleLightingMinutes = luachCandleLightingMinutes;
            _duplicate = existingDuplicate is null ? null : new ZmanDuplicateRow
            {
                Id = existingDuplicate.Id,
                BaseZmanName = existingDuplicate.BaseZmanName,
                CustomName = existingDuplicate.CustomName,
                Method = existingDuplicate.Method,
            };

            _defaultDisplayName = ZmanimCalendar.GetPopupDisplayName(baseZmanName);
            string displayNameForTitle = string.IsNullOrWhiteSpace(currentCustomName) ? _defaultDisplayName : currentCustomName!;
            TitleText.Text = $"עריכת \"{displayNameForTitle}\"";
            CustomNameTextBox.Text = currentCustomName ?? _defaultDisplayName;

            if (_isCandleLighting)
            {
                MethodPanel.Visibility = Visibility.Collapsed;
                TzeitMinutesPanel.Visibility = Visibility.Collapsed;
                DuplicateSectionPanel.Visibility = Visibility.Collapsed;
                PrimaryMethodText.Visibility = Visibility.Collapsed;
                PrimaryDeleteButton.Visibility = Visibility.Collapsed;
                CandleLightingMinutesPanel.Visibility = Visibility.Visible;
                CandleLightingMinutesTextBox.Text = currentCandleLightingMinutes.ToString(System.Globalization.CultureInfo.InvariantCulture);

                // האפשרות "לפי הלוח" רלוונטית רק כשהשיטה הכללית היא לוח.
                bool luachSelected = luachCandleLightingMinutes is not null;
                CandleLightingByLuachCheckBox.Visibility = luachSelected ? Visibility.Visible : Visibility.Collapsed;
                CandleLightingByLuachText.Visibility = luachSelected ? Visibility.Visible : Visibility.Collapsed;
                CandleLightingByLuachText.Text = luachSelected
                    ? $"ב{ZmanimMethods.Label(globalDefaultMethod)} מדליקים כאן {luachCandleLightingMinutes} דקות לפני השקיעה."
                    : string.Empty;
                CandleLightingByLuachCheckBox.IsOn = currentCandleLightingByLuach;
                UpdateCandleLightingManualPanel();
                PrimaryTimeText.Text = FormatTimeOrDash(_computeTimeForMethod(_globalDefaultMethod));
            }
            else
            {
                CandleLightingMinutesPanel.Visibility = Visibility.Collapsed;
                MethodPanel.Visibility = Visibility.Visible;

                MethodComboBox.Items.Add(new ComboBoxItem { Content = $"השיטה הכללית ({ZmanimMethods.Label(globalDefaultMethod)})" });
                foreach (ZmanCalculationMethod method in ZmanimMethods.All)
                {
                    MethodComboBox.Items.Add(new ComboBoxItem { Content = ZmanimMethods.Label(method) });
                    DuplicateMethodComboBox.Items.Add(new ComboBoxItem { Content = ZmanimMethods.Label(method) });
                }

                MethodComboBox.SelectedIndex = currentMethodOverride is ZmanCalculationMethod overrideMethod
                    ? 1 + IndexOfMethod(overrideMethod)
                    : 0;

                TzeitMinutesPanel.Visibility = _isTzeit ? Visibility.Visible : Visibility.Collapsed;
                if (_isTzeit)
                {
                    TzeitMinutesTextBox.Text = currentTzeitMinutesOverride?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
                }

                RefreshDuplicateUi();
            }
        }

        /// <summary>מציג את החלונית כמודאלית לחלון הבעלים. true אם נלחץ "שמירה".</summary>
        public async Task<bool> ShowAsync(Window owner)
        {
            _owner = owner;
            WindowHelper.CenterOn(this, owner);
            await WindowHelper.ShowModalAsync(this, owner);
            return _dialogResult;
        }

        private void RootGrid_Loaded(object sender, RoutedEventArgs e)
        {
            RootGrid.Loaded -= RootGrid_Loaded;
            _fittedScale = RootGrid.XamlRoot.RasterizationScale;
            AppMessageBoxWindow.FitDialogToContent(this, _owner, RootBorder, DialogWidth, recenter: true);
            RootGrid.Opacity = 1;
            RootGrid.XamlRoot.Changed += XamlRoot_Changed;

            // הצגת/הסתרת שורה כפולה משנה את גובה התוכן - החלון גדל או קטן איתו
            ContentPanel.SizeChanged += (_, args) =>
            {
                if (!_closed && Math.Abs(args.NewSize.Height - args.PreviousSize.Height) >= 1)
                {
                    AppMessageBoxWindow.FitDialogToContent(this, _owner, RootBorder, DialogWidth, recenter: false);
                }
            };

            CustomNameTextBox.Focus(FocusState.Programmatic);
        }

        /// <summary>מעבר למסך עם DPI אחר: מחשבים מחדש את הגודל בפיקסלים.</summary>
        private void XamlRoot_Changed(XamlRoot sender, XamlRootChangedEventArgs args)
        {
            if (_closed || sender.RasterizationScale == _fittedScale)
            {
                return;
            }

            _fittedScale = sender.RasterizationScale;
            AppMessageBoxWindow.FitDialogToContent(this, _owner, RootBorder, DialogWidth, recenter: false);
        }

        private static string FormatTimeOrDash(DateTime? time) =>
            "זמן נוכחי: " + (time.HasValue ? AppTimeService.FormatZmanTime(time.Value) : "—");

        private static int IndexOfMethod(ZmanCalculationMethod method) =>
            Math.Max(0, ZmanimMethods.All.ToList().IndexOf(method));

        /// <summary>מתרגם את הבחירה ב-MethodComboBox (0 = השיטה הכללית, אחריה כל השיטות לפי הסדר) לשיטה בפועל.</summary>
        private ZmanCalculationMethod EffectivePrimaryMethod()
        {
            int index = MethodComboBox.SelectedIndex - 1;
            return index >= 0 && index < ZmanimMethods.All.Count ? ZmanimMethods.All[index] : _globalDefaultMethod;
        }

        /// <summary>השיטה שמוצעת לשורה כפולה: הראשונה ברשימה שאינה השיטה של השורה הראשית.</summary>
        private static ZmanCalculationMethod FirstOtherMethod(ZmanCalculationMethod primary)
        {
            foreach (ZmanCalculationMethod method in ZmanimMethods.All)
            {
                if (method != primary)
                {
                    return method;
                }
            }

            return primary;
        }

        private static string MethodLabel(ZmanCalculationMethod method) => ZmanimMethods.Label(method);

        /// <summary>"לפי הלוח" מבטל את הקלדת הדקות הידנית.</summary>
        private void UpdateCandleLightingManualPanel()
        {
            bool byLuach = _luachCandleLightingMinutes is not null && CandleLightingByLuachCheckBox.IsOn;
            CandleLightingMinutesTextBox.IsEnabled = !byLuach;
            CandleLightingManualLabel.Opacity = byLuach ? 0.5 : 1.0;
        }

        private void CandleLightingByLuachCheckBox_Toggled(object sender, RoutedEventArgs e) => UpdateCandleLightingManualPanel();

        // מונע תגובה של DuplicateToggle_Toggled לעדכון מתוך RefreshDuplicateUi
        private bool _suppressToggleEvent;

        private void RefreshDuplicateUi()
        {
            _suppressToggleEvent = true;
            DuplicateToggle.IsOn = _duplicate is not null;
            _suppressToggleEvent = false;

            bool hasDuplicate = _duplicate is not null;
            DuplicateDetailsPanel.Visibility = hasDuplicate ? Visibility.Visible : Visibility.Collapsed;

            // תווית שיטה וסמליל מחיקה לשורה הראשית רק כשיש שורה כפולה
            PrimaryMethodText.Visibility = hasDuplicate ? Visibility.Visible : Visibility.Collapsed;
            PrimaryDeleteButton.Visibility = hasDuplicate ? Visibility.Visible : Visibility.Collapsed;

            PrimaryMethodText.Text = "שיטת חישוב: " + MethodLabel(EffectivePrimaryMethod());
            PrimaryTimeText.Text = FormatTimeOrDash(_computeTimeForMethod(EffectivePrimaryMethod()));

            if (hasDuplicate)
            {
                DuplicateNameTextBox.Text = _duplicate!.CustomName;
                _suppressDuplicateMethodEvent = true;
                DuplicateMethodComboBox.SelectedIndex = IndexOfMethod(_duplicate.Method);
                _suppressDuplicateMethodEvent = false;
                DuplicateTimeText.Text = FormatTimeOrDash(_computeTimeForMethod(_duplicate.Method));
            }
        }

        /// <summary>אם השורה הראשית עוברת לשיטה של הכפולה, הכפולה עוברת לשיטה אחרת - כדי שלא יהיו שתי שורות זהות.</summary>
        private void MethodComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_duplicate is not null && _duplicate.Method == EffectivePrimaryMethod())
            {
                _duplicate.Method = FirstOtherMethod(EffectivePrimaryMethod());
                _suppressDuplicateMethodEvent = true;
                DuplicateMethodComboBox.SelectedIndex = IndexOfMethod(_duplicate.Method);
                _suppressDuplicateMethodEvent = false;
            }

            // זמן השורה הראשית מוצג תמיד, גם בלי כפילה
            PrimaryTimeText.Text = FormatTimeOrDash(_computeTimeForMethod(EffectivePrimaryMethod()));

            if (_duplicate is not null)
            {
                DuplicateTimeText.Text = FormatTimeOrDash(_computeTimeForMethod(_duplicate.Method));
                PrimaryMethodText.Text = "שיטת חישוב: " + MethodLabel(EffectivePrimaryMethod());
            }
        }

        private bool _suppressDuplicateMethodEvent;

        /// <summary>בחירת שיטה לשורה הכפולה. שיטה זהה לזו של השורה הראשית נדחית (חוזרים לבחירה הקודמת).</summary>
        private void DuplicateMethodComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressDuplicateMethodEvent || _duplicate is null || DuplicateMethodComboBox.SelectedIndex < 0)
            {
                return;
            }

            ZmanCalculationMethod selected = ZmanimMethods.All[DuplicateMethodComboBox.SelectedIndex];
            if (selected == EffectivePrimaryMethod())
            {
                _suppressDuplicateMethodEvent = true;
                DuplicateMethodComboBox.SelectedIndex = IndexOfMethod(_duplicate.Method);
                _suppressDuplicateMethodEvent = false;
                return;
            }

            // שם שהוצע אוטומטית מתעדכן לשיטה החדשה; שם שהמשתמש כתב נשאר.
            string oldSuggestion = SuggestedDuplicateName(_duplicate.Method);
            _duplicate.Method = selected;
            if (DuplicateNameTextBox.Text.Trim() == oldSuggestion)
            {
                DuplicateNameTextBox.Text = SuggestedDuplicateName(selected);
            }

            DuplicateTimeText.Text = FormatTimeOrDash(_computeTimeForMethod(selected));
        }

        private string SuggestedDuplicateName(ZmanCalculationMethod method)
        {
            string baseDisplayName = string.IsNullOrWhiteSpace(CustomNameTextBox.Text) ? _baseZmanName : CustomNameTextBox.Text.Trim();
            return $"{ZmanimCalendar.GetPopupDisplayName(baseDisplayName)} ({ZmanimMethods.ShortLabel(method)})";
        }

        /// <summary>הפעלת/כיבוי המתג "הוסף שורת זמן כפולה" - ראו הערה מפורטת ב-AppSettings.ZmanDuplicateRow.</summary>
        private void DuplicateToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (_suppressToggleEvent)
            {
                return;
            }

            if (DuplicateToggle.IsOn)
            {
                ZmanCalculationMethod otherMethod = FirstOtherMethod(EffectivePrimaryMethod());

                _duplicate = new ZmanDuplicateRow
                {
                    BaseZmanName = _baseZmanName,
                    CustomName = SuggestedDuplicateName(otherMethod),
                    Method = otherMethod,
                };
            }
            else
            {
                _duplicate = null;
            }

            RefreshDuplicateUi();
        }

        /// <summary>מוחקת את השורה ה"כפולה" (השנייה) - השורה הראשית נשארת כפי שהיא, ללא שינוי.</summary>
        private void DeleteDuplicateButton_Click(object sender, RoutedEventArgs e)
        {
            _duplicate = null;
            RefreshDuplicateUi();
        }

        /// <summary>מחיקת השורה הראשית: השורה הכפולה (שם ושיטה) הופכת לשורה היחידה.</summary>
        private void PrimaryDeleteButton_Click(object sender, RoutedEventArgs e)
        {
            if (_duplicate is null)
            {
                return;
            }

            CustomNameTextBox.Text = _duplicate.CustomName;
            ZmanCalculationMethod promotedMethod = _duplicate.Method;
            _duplicate = null;
            MethodComboBox.SelectedIndex = 1 + IndexOfMethod(promotedMethod);
            RefreshDuplicateUi();
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            string customName = CustomNameTextBox.Text.Trim();
            ResultCustomName = (string.IsNullOrWhiteSpace(customName) || customName == _baseZmanName || customName == _defaultDisplayName) ? null : customName;

            if (_isCandleLighting)
            {
                int minutes = ParseClampedInt(CandleLightingMinutesTextBox.Text, fallback: 40, min: 0, max: 60);
                ResultCandleLightingMinutes = minutes;
                ResultCandleLightingByLuach = CandleLightingByLuachCheckBox.IsOn;
            }
            else
            {
                ResultMethodOverride = MethodComboBox.SelectedIndex > 0 ? EffectivePrimaryMethod() : null;

                if (_isTzeit)
                {
                    string tzeitText = TzeitMinutesTextBox.Text.Trim();
                    ResultTzeitMinutesOverride = string.IsNullOrEmpty(tzeitText)
                        ? null
                        : ParseClampedInt(tzeitText, fallback: 0, min: 0, max: 999);
                }

                if (_duplicate is not null)
                {
                    _duplicate.CustomName = string.IsNullOrWhiteSpace(DuplicateNameTextBox.Text)
                        ? _duplicate.CustomName
                        : DuplicateNameTextBox.Text.Trim();
                }

                ResultDuplicateRow = _duplicate;
            }

            Finish(true);
        }

        private static int ParseClampedInt(string text, int fallback, int min, int max)
        {
            if (!int.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int value))
            {
                return fallback;
            }

            return Math.Clamp(value, min, max);
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e) => Finish(false);

        private void Finish(bool result)
        {
            if (_closed)
            {
                return;
            }

            _dialogResult = result;
            Close();
        }

        /// <summary>Escape מבטל; Enter (מחוץ לכפתורים ולרשימות) שומר, כמו כפתור ברירת מחדל.</summary>
        private void Root_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Escape && !e.Handled)
            {
                e.Handled = true;
                Finish(false);
            }
            else if (e.Key == VirtualKey.Enter &&
                     FocusManager.GetFocusedElement(RootGrid.XamlRoot) is not (ButtonBase or ComboBox or ToggleSwitch))
            {
                e.Handled = true;
                SaveButton_Click(SaveButton, new RoutedEventArgs());
            }
        }
    }
}
