using System.Numerics;
using HebrewTaskbarWidget.Interop;
using HebrewTaskbarWidget.Services;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.Graphics;
using Windows.System;

namespace HebrewTaskbarWidget
{
    /// <summary>חלונית הודעה בעיצוב התוכנה במקום MessageBox של Windows.
    /// חלון צף מודאלי לבעלים, בגודל התוכן ובתוך אזור העבודה.</summary>
    public sealed partial class AppMessageBoxWindow : Window
    {
        // גודל "בינוני" למצב גלילה גדולה - קטן מעט מפאנל ההגדרות עצמו,
        // כדי שיהיה ברור חזותית שזו חלונית משנית.
        private const double LargeModeWidth = 560.0;
        private const double LargeModeScrollMaxHeight = 460.0;
        private const double NormalMaxWidth = 460.0;

        private readonly Window? _owner;
        private readonly double _preferredWidth;
        private MessageBoxResult _result = MessageBoxResult.None;
        private MessageBoxResult _defaultResult = MessageBoxResult.OK;
        private Button? _defaultButton;
        private bool _closed;
        private double _fittedScale;

        private AppMessageBoxWindow(string text, string caption, MessageBoxButton button, MessageBoxImage icon, Window? owner, bool largeScrollable, string? extraButtonText = null)
        {
            InitializeComponent();
            _owner = owner;

            Title = caption;
            WindowHelper.ConfigureFloating(this, transparent: true, topmost: true);
            WindowHelper.SetAppIcon(this);

            TitleText.Text = caption;
            IconText.Glyph = IconGlyphFor(icon);
            IconText.Visibility = icon == MessageBoxImage.None ? Visibility.Collapsed : Visibility.Visible;
            if (icon is MessageBoxImage.Error or MessageBoxImage.Warning)
            {
                IconText.Style = (Style)RootGrid.Resources["DangerIconStyle"];
            }

            if (largeScrollable)
            {
                // "מה חדש": רוחב קבוע, ורק אזור ה-Markdown נגלל
                _preferredWidth = LargeModeWidth;
                RootBorder.Width = LargeModeWidth;
                MessageScrollViewer.MaxHeight = LargeModeScrollMaxHeight;
                MessageScrollViewer.IsTabStop = true; // גלילה במקלדת

                FrameworkElement notes = MarkdownRenderer.Render(text);
                notes.Margin = new Thickness(0, 0, 10, 0); // מרווח מפס הגלילה (משמאל, בחלון מימין לשמאל)
                MessageScrollViewer.Content = notes;
            }
            else
            {
                _preferredWidth = NormalMaxWidth;
                MessageTextBlock.Text = text;
            }

            BuildButtons(button, extraButtonText);
            AppTheme.Attach(this);
            AttachShadow(ShadowHost, RootBorder);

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
        }

        /// <summary>הודעה מודאלית; בלי owner גלוי - במרכז המסך. extraButtonText (ב-YesNo) מחזיר Cancel.
        /// Escape או Alt+F4 מחזירים None.</summary>
        public static async Task<MessageBoxResult> ShowAsync(
            string text,
            string caption,
            MessageBoxButton button = MessageBoxButton.OK,
            MessageBoxImage icon = MessageBoxImage.None,
            Window? owner = null,
            bool largeScrollable = false,
            string? extraButtonText = null)
        {
            var dialog = new AppMessageBoxWindow(text, caption, button, icon, owner, largeScrollable, extraButtonText);

            // ממקמים כבר עכשיו על המסך של הבעלים, כדי שקנה המידה במדידה יהיה של המסך הנכון
            WindowHelper.CenterOn(dialog, owner);
            await WindowHelper.ShowModalAsync(dialog, owner);
            return dialog._result;
        }

        private void RootGrid_Loaded(object sender, RoutedEventArgs e)
        {
            RootGrid.Loaded -= RootGrid_Loaded;
            _fittedScale = RootGrid.XamlRoot.RasterizationScale;
            FitDialogToContent(this, _owner, RootBorder, _preferredWidth, recenter: true);
            RootGrid.Opacity = 1;
            RootGrid.XamlRoot.Changed += XamlRoot_Changed;
            _defaultButton?.Focus(FocusState.Programmatic);
        }

        /// <summary>מעבר למסך עם DPI אחר: מחשבים מחדש את הגודל בפיקסלים.</summary>
        private void XamlRoot_Changed(XamlRoot sender, XamlRootChangedEventArgs args)
        {
            if (_closed || sender.RasterizationScale == _fittedScale)
            {
                return;
            }

            _fittedScale = sender.RasterizationScale;
            FitDialogToContent(this, _owner, RootBorder, _preferredWidth, recenter: false);
        }

        /// <summary>גודל החלון לפי התוכן, עד אזור העבודה (בכל DPI). recenter: מרכוז על הבעלים,
        /// אחרת רק החזרה לתוך המסך. רוחב המשטח מוגבל ל-preferredWidth.</summary>
        internal static void FitDialogToContent(Window window, Window? owner, FrameworkElement surface, double preferredWidth, bool recenter)
        {
            if (window.Content is not FrameworkElement root || root.XamlRoot is null)
            {
                return;
            }

            double scale = root.XamlRoot.RasterizationScale;
            RectInt32 area = WindowHelper.GetWorkArea(window);
            double maxWidth = area.Width / scale;
            double maxHeight = area.Height / scale;

            double width = Math.Max(0, Math.Min(preferredWidth, maxWidth - surface.Margin.Left - surface.Margin.Right));
            if (!double.IsNaN(surface.Width))
            {
                surface.Width = width;
            }

            surface.MaxWidth = width;
            surface.MinWidth = Math.Min(surface.MinWidth, width);

            Size desired = WindowHelper.MeasureContent(window, maxWidth, maxHeight);
            WindowHelper.ResizeClientDip(window, Math.Min(desired.Width, maxWidth), Math.Min(desired.Height, maxHeight));

            if (recenter)
            {
                WindowHelper.CenterOn(window, owner);
                return;
            }

            PointInt32 pos = window.AppWindow.Position;
            SizeInt32 size = window.AppWindow.Size;
            int x = Math.Clamp(pos.X, area.X, Math.Max(area.X, area.X + area.Width - size.Width));
            int y = Math.Clamp(pos.Y, area.Y, Math.Max(area.Y, area.Y + area.Height - size.Height));
            if (x != pos.X || y != pos.Y)
            {
                window.AppWindow.Move(new PointInt32(x, y));
            }
        }

        /// <summary>צל רך מתחת למשטח, כמו דיאלוג של Windows 11 (בחלון שקוף אין צל של המערכת).
        /// ThemeShadow לא מתאים: Translation מונע צילום של העץ ב-RenderTargetBitmap.</summary>
        internal static void AttachShadow(Canvas host, FrameworkElement surface, float blurRadius = 32, float offsetY = 8)
        {
            Compositor compositor = ElementCompositionPreview.GetElementVisual(host).Compositor;
            DropShadow shadow = compositor.CreateDropShadow();
            shadow.BlurRadius = blurRadius;
            shadow.Opacity = 0.32f;
            shadow.Offset = new Vector3(0, offsetY, 0);
            shadow.Color = Colors.Black;

            // נכנס פנימה מעבר לעיגול הפינות, כדי שהמלבן עצמו מוסתר תמיד מאחורי המשטח
            const float inset = 6;
            SpriteVisual sprite = compositor.CreateSpriteVisual();
            sprite.Brush = compositor.CreateColorBrush(Colors.Black);
            sprite.Shadow = shadow;
            ElementCompositionPreview.SetElementChildVisual(host, sprite);

            surface.SizeChanged += (_, _) =>
            {
                Windows.Foundation.Point p = surface.TransformToVisual(host).TransformPoint(default);
                sprite.Offset = new Vector3((float)p.X + inset, (float)p.Y + inset, 0);
                sprite.Size = new Vector2(
                    Math.Max(0, (float)surface.ActualWidth - 2 * inset),
                    Math.Max(0, (float)surface.ActualHeight - 2 * inset));
            };
        }

        private static string IconGlyphFor(MessageBoxImage icon)
        {
            // סמלילי Segoe Fluent Icons, כמו בשאר הממשק
            return icon switch
            {
                MessageBoxImage.Error => "",
                MessageBoxImage.Question => "",
                MessageBoxImage.Warning => "",
                MessageBoxImage.Information => "",
                _ => string.Empty,
            };
        }

        private void BuildButtons(MessageBoxButton button, string? extraButtonText = null)
        {
            ButtonsPanel.Children.Clear();
            ButtonsPanel.ColumnDefinitions.Clear();

            switch (button)
            {
                case MessageBoxButton.OKCancel:
                    AddButton("אישור", MessageBoxResult.OK, primary: true);
                    AddButton("ביטול", MessageBoxResult.Cancel, primary: false);
                    break;

                case MessageBoxButton.YesNo:
                    AddButton("כן", MessageBoxResult.Yes, primary: true);
                    AddButton("לא", MessageBoxResult.No, primary: false);

                    // כפתור שלישי אופציונלי ("מה חדש") מחזיר Cancel, שאינו בשימוש ב-YesNo
                    if (!string.IsNullOrWhiteSpace(extraButtonText))
                    {
                        AddButton(extraButtonText, MessageBoxResult.Cancel, primary: false);
                    }

                    break;

                case MessageBoxButton.YesNoCancel:
                    AddButton("כן", MessageBoxResult.Yes, primary: true);
                    AddButton("לא", MessageBoxResult.No, primary: false);
                    AddButton("ביטול", MessageBoxResult.Cancel, primary: false);
                    break;

                default:
                    AddButton("אישור", MessageBoxResult.OK, primary: true);
                    break;
            }
        }

        private void AddButton(string content, MessageBoxResult result, bool primary)
        {
            // כמו ב-ContentDialog: כל כפתור בעמודה ברוחב שווה, הראשי (בצבע ההדגשה) ראשון
            var button = new Button
            {
                Content = content,
                Style = (Style)Application.Current.Resources[primary ? "PrimaryActionButtonStyle" : "ActionButtonStyle"],
                Margin = new Thickness(0),
                MinWidth = 110,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            Grid.SetColumn(button, ButtonsPanel.ColumnDefinitions.Count);
            ButtonsPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            button.Click += (_, _) => Finish(result);

            if (primary)
            {
                // כפתור ברירת המחדל: מקבל את המיקוד, ו-Enter מפעיל אותו
                _defaultButton = button;
                _defaultResult = result;
            }

            ButtonsPanel.Children.Add(button);
        }

        private void Finish(MessageBoxResult result)
        {
            if (_closed)
            {
                return;
            }

            _result = result;
            Close();
        }

        private void Root_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Escape && !e.Handled)
            {
                e.Handled = true;
                Finish(MessageBoxResult.None);
            }
            else if (e.Key == VirtualKey.Enter && _defaultButton is not null &&
                     FocusManager.GetFocusedElement(RootGrid.XamlRoot) is not (ButtonBase or Hyperlink))
            {
                // כפתור או קישור במיקוד מטפלים ב-Enter בעצמם
                e.Handled = true;
                Finish(_defaultResult);
            }
        }
    }
}
