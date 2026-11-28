using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace HebrewTaskbarWidget.Controls
{
    /// <summary>
    /// כרטיס הגדרה בסגנון Windows 11: סמליל, כותרת ותיאור, הפקד (Content) בצד ופרטים (Details) מתחת.
    /// התבנית ב-SettingsWindow.xaml. בכרטיס צר הפקד יורד מתחת לכותרת.
    /// </summary>
    public class SettingsCard : ContentControl
    {
        private const double NarrowWidth = 460;

        public static readonly DependencyProperty HeaderProperty =
            DependencyProperty.Register(nameof(Header), typeof(string), typeof(SettingsCard), new PropertyMetadata(null, OnPartChanged));

        public static readonly DependencyProperty DescriptionProperty =
            DependencyProperty.Register(nameof(Description), typeof(string), typeof(SettingsCard), new PropertyMetadata(null, OnPartChanged));

        public static readonly DependencyProperty GlyphProperty =
            DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(SettingsCard), new PropertyMetadata(null, OnPartChanged));

        public static readonly DependencyProperty DetailsProperty =
            DependencyProperty.Register(nameof(Details), typeof(object), typeof(SettingsCard), new PropertyMetadata(null, OnPartChanged));

        /// <summary>מילות חיפוש נוספות שלא מופיעות בכותרת או בתיאור.</summary>
        public static readonly DependencyProperty KeywordsProperty =
            DependencyProperty.Register(nameof(Keywords), typeof(string), typeof(SettingsCard), new PropertyMetadata(null));

        private FrameworkElement? _icon, _description, _content, _details;
        private bool _pointerOver;

        public SettingsCard()
        {
            IsEnabledChanged += (_, _) => UpdateState();
            SizeChanged += (_, _) => UpdateLayoutMode();
        }

        public string? Header
        {
            get => (string?)GetValue(HeaderProperty);
            set => SetValue(HeaderProperty, value);
        }

        public string? Description
        {
            get => (string?)GetValue(DescriptionProperty);
            set => SetValue(DescriptionProperty, value);
        }

        /// <summary>תו מהגופן Segoe Fluent Icons.</summary>
        public string? Glyph
        {
            get => (string?)GetValue(GlyphProperty);
            set => SetValue(GlyphProperty, value);
        }

        /// <summary>סמליל עם כיוון (למשל חץ) שמתהפך מימין לשמאל.</summary>
        public bool MirrorGlyph { get; set; }

        public object? Details
        {
            get => GetValue(DetailsProperty);
            set => SetValue(DetailsProperty, value);
        }

        public string? Keywords
        {
            get => (string?)GetValue(KeywordsProperty);
            set => SetValue(KeywordsProperty, value);
        }

        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            _icon = GetTemplateChild("PART_Icon") as FrameworkElement;
            _description = GetTemplateChild("PART_Description") as FrameworkElement;
            _content = GetTemplateChild("PART_Content") as FrameworkElement;
            _details = GetTemplateChild("PART_Details") as FrameworkElement;
            UpdateParts();
            UpdateLayoutMode();
            UpdateState();
        }

        protected override void OnContentChanged(object oldContent, object newContent)
        {
            base.OnContentChanged(oldContent, newContent);
            UpdateParts();
        }

        protected override void OnPointerEntered(PointerRoutedEventArgs e)
        {
            base.OnPointerEntered(e);
            _pointerOver = true;
            UpdateState();
        }

        protected override void OnPointerExited(PointerRoutedEventArgs e)
        {
            base.OnPointerExited(e);
            _pointerOver = false;
            UpdateState();
        }

        protected override void OnPointerCaptureLost(PointerRoutedEventArgs e)
        {
            base.OnPointerCaptureLost(e);
            _pointerOver = false;
            UpdateState();
        }

        private static void OnPartChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((SettingsCard)d).UpdateParts();

        private void UpdateParts()
        {
            if (_icon is null)
            {
                return;
            }

            _icon.Visibility = Show(!string.IsNullOrEmpty(Glyph));
            if (_icon is FontIcon icon)
            {
                icon.MirroredWhenRightToLeft = MirrorGlyph;
            }

            _description!.Visibility = Show(!string.IsNullOrEmpty(Description));
            _content!.Visibility = Show(Content is not null);
            _details!.Visibility = Show(Details is not null);
            _details.Margin = new Thickness(string.IsNullOrEmpty(Glyph) ? 0 : 42, 12, 0, 4);
        }

        // בכרטיס צר הפקד עובר לשורה שמתחת לכותרת, כדי שהטקסט לא יידחס
        private void UpdateLayoutMode()
        {
            if (_content is null)
            {
                return;
            }

            bool narrow = ActualWidth > 0 && ActualWidth < NarrowWidth;
            Grid.SetRow(_content, narrow ? 1 : 0);
            Grid.SetColumn(_content, narrow ? 1 : 2);
            Grid.SetColumnSpan(_content, narrow ? 2 : 1);
            _content.HorizontalAlignment = narrow ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
            _content.Margin = narrow ? new Thickness(0, 10, 0, 0) : new Thickness(24, 0, 0, 0);

            // עמודת Auto נמדדת בלי גבול, ובלי זה תוכן רחב לא יורד שורה ונחתך
            double inner = ActualWidth - Padding.Left - Padding.Right - (string.IsNullOrEmpty(Glyph) ? 0 : 42);
            _content.MaxWidth = ActualWidth > 0 ? Math.Max(0, narrow ? inner : inner * 0.65) : double.PositiveInfinity;
        }

        private void UpdateState()
        {
            string state = !IsEnabled ? "Disabled" : _pointerOver ? "PointerOver" : "Normal";
            VisualStateManager.GoToState(this, state, true);
        }

        private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
    }
}
