using HebrewTaskbarWidget.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace HebrewTaskbarWidget.Controls
{
    /// <summary>בורר צבע משותף: מתג "בחר צבע" וקוביית תצוגה, ובחלונית קופצת לוח הצבעים של WinUI,
    /// שקיפות (לרקעים) ודוגמיות ערכה.</summary>
    public partial class ColorPickerControl : UserControl
    {
        // ערכת צבעים מובנית קבועה - גיוון נייטרלי + מבחר צבעים נפוצים, כולל
        // לבן/שחור עבור טקסט על רקעים בהירים/כהים.
        private static readonly string[] PaletteHex =
        {
            "#FFFFFF", "#000000", "#1B1C1F", "#25262A", "#8F8F8F", "#C9AA5E",
            "#9ECBFF", "#4A90E2", "#2ECC71", "#27AE60", "#F1C40F", "#E67E22",
            "#E74C3C", "#C0392B", "#9B59B6", "#8E44AD", "#1ABC9C", "#16A085",
            "#ECF0F1", "#95A5A6",
        };

        private readonly List<Border> _swatchBorders = new();
        private string _selectedHex = "#FFFFFF";

        // LoadSilently: שום שינוי לא מפעיל את ColorChanged
        private bool _suppressEvents;

        // הקוד עצמו מעדכן את לוח הצבעים - לא לפרש את זה כבחירה של המשתמש
        private bool _isUpdatingProgrammatically;

        /// <summary>מופעל בכל פעם שהצבע ו/או השקיפות משתנים (בחירה מהלוח/מהמחוונים/מהערכה, או הקלדת קוד/RGB תקין).</summary>
        public event EventHandler? ColorChanged;

        public ColorPickerControl()
        {
            _isUpdatingProgrammatically = true;
            InitializeComponent();
            _isUpdatingProgrammatically = false;

            BuildSwatches();
            SetColorFromHex("#FFFFFF", raiseEvent: false);

            // Windows עבר בין בהיר לכהה בזמן שהחלונית פתוחה
            ActualThemeChanged += (_, _) => ApplyThemeToFlyout();

            // בקרה מושבתת לא משאירה חלונית פתוחה
            IsEnabledChanged += (_, _) =>
            {
                if (!IsEnabled)
                {
                    PickerFlyout.Hide();
                }
            };
        }

        /// <summary>האם להציג גם מחוון שקיפות (Alpha) - רלוונטי לבחירת צבעי רקע.</summary>
        public bool ShowOpacitySlider
        {
            get => OpacityRow.Visibility == Visibility.Visible;
            set => OpacityRow.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>ערך השקיפות הנוכחי (0 עד 1). רלוונטי רק כאשר <see cref="ShowOpacitySlider"/> מופעל.</summary>
        public double OpacityValue
        {
            get => OpacitySlider.Value;
            set => OpacitySlider.Value = value;
        }

        /// <summary>קוד הצבע הנבחר, בפורמט ‎#RRGGBB.</summary>
        public string SelectedColorHex
        {
            get => _selectedHex;
            set => SetColorFromHex(value, raiseEvent: false);
        }

        /// <summary>טוען צבע ושקיפות בלי להפעיל את אירוע <see cref="ColorChanged"/> (למשל בעת טעינת הגדרות).</summary>
        public void LoadSilently(string hex, double? opacity = null)
        {
            _suppressEvents = true;
            try
            {
                SetColorFromHex(hex, raiseEvent: false);
                if (opacity.HasValue)
                {
                    OpacitySlider.Value = opacity.Value;
                }
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private void BuildSwatches()
        {
            var swatchStyle = (Style)Resources["SwatchStyle"];
            foreach (string hex in PaletteHex)
            {
                var swatch = new Border
                {
                    Style = swatchStyle,
                    Background = new SolidColorBrush(AppTheme.ParseColor(hex)),
                };
                var button = new Button
                {
                    Style = (Style)Application.Current.Resources["SubtleButtonStyle"],
                    Padding = new Thickness(2),
                    Content = swatch,
                    Tag = hex,
                };
                ToolTipService.SetToolTip(button, "‎" + hex); // בלי LRM ה-# קופץ לסוף
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, hex);
                button.Click += (_, _) => SetColorFromHex(hex, raiseEvent: true);

                _swatchBorders.Add(swatch);
                SwatchesPanel.Children.Add(button);
            }
        }

        // ===================== מתג "בחר צבע" + חלונית קופצת =====================

        private void PickerToggleButton_Click(object sender, RoutedEventArgs e)
        {
            // ה-ToggleButton כבר הפך את IsChecked; החלונית בהתאם
            if (PickerToggleButton.IsChecked == true)
            {
                FlyoutBase.ShowAttachedFlyout(PickerToggleButton);
            }
            else
            {
                PickerFlyout.Hide();
            }
        }

        // בזמן שהחלונית פתוחה לחיצה מחוצה לה רק סוגרת אותה, ולכן כאן היא תמיד סגורה
        private void PreviewSwatchButton_Click(object sender, RoutedEventArgs e) =>
            FlyoutBase.ShowAttachedFlyout(PickerToggleButton);

        /// <summary>חלונית קופצת יורשת את ערכת הנושא של האפליקציה, לא של החלון - מעבירים אליה ידנית.</summary>
        private void PickerFlyout_Opening(object? sender, object e) => ApplyThemeToFlyout();

        private void PickerFlyout_Opened(object? sender, object e)
        {
            PickerToggleButton.IsChecked = true;
            ApplyThemeToFlyout();
        }

        private void PickerFlyout_Closed(object? sender, object e) => PickerToggleButton.IsChecked = false;

        private void ApplyThemeToFlyout()
        {
            ElementTheme theme = ActualTheme;
            PopupContentRoot.RequestedTheme = theme;

            DependencyObject? node = VisualTreeHelper.GetParent(PopupContentRoot);
            while (node is not null && node is not FlyoutPresenter)
            {
                node = VisualTreeHelper.GetParent(node);
            }

            if (node is FlyoutPresenter presenter)
            {
                presenter.RequestedTheme = theme;
            }
        }

        // ===================== שינויים מתוך החלונית =====================

        private void NativeColorPicker_ColorChanged(ColorPicker sender, ColorChangedEventArgs args)
        {
            if (_isUpdatingProgrammatically)
            {
                return;
            }

            string hex = ToHex(args.NewColor);
            if (string.Equals(hex, _selectedHex, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _selectedHex = hex;
            UpdateVisuals(updatePicker: false);
            RaiseColorChanged();
        }

        private void OpacitySlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e) => RaiseColorChanged();

        // ===================== ליבת עדכון הצבע =====================

        private void SetColorFromHex(string hex, bool raiseEvent)
        {
            if (!TryNormalizeHex(hex, out string normalized))
            {
                normalized = "#FFFFFF";
            }

            _selectedHex = normalized;
            UpdateVisuals(updatePicker: true);

            if (raiseEvent)
            {
                RaiseColorChanged();
            }
        }

        private void RaiseColorChanged()
        {
            if (!_suppressEvents && !_isUpdatingProgrammatically)
            {
                ColorChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>מרענן את התצוגה המקדימה, סימון הדוגמית התואמת, ואם צריך גם את לוח הצבעים.</summary>
        private void UpdateVisuals(bool updatePicker)
        {
            Color rgb = AppTheme.ParseColor(_selectedHex);
            PreviewBrush.Color = rgb;

            if (updatePicker)
            {
                _isUpdatingProgrammatically = true;
                try
                {
                    NativeColorPicker.Color = rgb;
                }
                finally
                {
                    _isUpdatingProgrammatically = false;
                }
            }

            var normal = (Style)Resources["SwatchStyle"];
            var selected = (Style)Resources["SelectedSwatchStyle"];
            for (int i = 0; i < _swatchBorders.Count; i++)
            {
                bool isMatch = string.Equals(PaletteHex[i], _selectedHex, StringComparison.OrdinalIgnoreCase);
                _swatchBorders[i].Style = isMatch ? selected : normal;
            }
        }

        // ===================== המרות צבע ועזרים =====================

        private static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

        /// <summary>קוד צבע #RRGGBB (ה-# לא חובה, בדיוק 6 ספרות). השקיפות בנפרד. התוצאה באותיות גדולות.</summary>
        private static bool TryNormalizeHex(string? input, out string normalized)
        {
            normalized = string.Empty;

            if (string.IsNullOrWhiteSpace(input))
            {
                return false;
            }

            string candidate = input.Trim();
            if (!candidate.StartsWith('#'))
            {
                candidate = "#" + candidate;
            }

            if (candidate.Length != 7)
            {
                return false;
            }

            for (int i = 1; i < candidate.Length; i++)
            {
                if (!Uri.IsHexDigit(candidate[i]))
                {
                    return false;
                }
            }

            normalized = candidate.ToUpperInvariant();
            return true;
        }
    }
}
