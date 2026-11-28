using System.Numerics;
using HebrewTaskbarWidget.Interop;
using HebrewTaskbarWidget.Models;
using HebrewTaskbarWidget.Services;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Text;
using Windows.Foundation;
using Windows.Graphics;
using Color = Windows.UI.Color;

namespace HebrewTaskbarWidget
{
    /// <summary>
    /// תצוגת פרטי היום על שולחן העבודה. כל השטח קולט לחיצות (רקע כמעט שקוף); רק Ctrl+גרירה מזיזה,
    /// ולחיצה ימנית פותחת תפריט. המיקום השמור ב-DIP.
    /// </summary>
    public sealed partial class DesktopOverlayWindow : Window
    {
        private static readonly TimeSpan ContentInterval = TimeSpan.FromSeconds(1);
        private const int DragThresholdPhysicalPixels = 4;

        private readonly DispatcherTimer _contentTimer;
        private readonly IntPtr _hwnd;

        private bool _isCtrlDragging;
        private bool _dragMoved;
        private NativeMethods.POINT _dragStartScreenPhysical;
        private PointInt32 _dragStartWindowPhysical;

        private bool _loaded;
        private bool _closed;
        private double _lastRasterizationScale;

        // צל לכל שורה (DropShadow עם מסכת האלפא של הטקסט), במקום DropShadowEffect של WPF
        private readonly Dictionary<TextBlock, SpriteVisual> _shadows = new();

        /// <summary>נקרא כשנבחר "הגדרות..." בתפריט ההקשר של התצוגה - פותח את פאנל ההגדרות ישירות ללשונית "שולחן עבודה".</summary>
        private readonly Action _openSettingsToDesktopTab;

        public DesktopOverlayWindow(Action openSettingsToDesktopTab)
        {
            InitializeComponent();

            _openSettingsToDesktopTab = openSettingsToDesktopTab;
            _hwnd = WindowHelper.GetHwnd(this);

            // לא ב-Alt+Tab ולא "גונב" מיקוד מחלונות אחרים בשולחן העבודה - אך עדיין קולטת לחיצות
            // עכבר כרגיל (ראו הערה מפורטת במחלקה למעלה).
            WindowHelper.ConfigureFloating(this, transparent: true, topmost: SettingsService.Current.OverlayAlwaysOnTop, noActivate: true);
            WindowHelper.SetAppIcon(this);

            _contentTimer = new DispatcherTimer { Interval = ContentInterval };
            _contentTimer.Tick += (_, _) =>
            {
                RefreshContent();
                ResizeToContent();
            };

            RootGrid.PointerPressed += RootGrid_PointerPressed;
            RootGrid.PointerMoved += RootGrid_PointerMoved;
            RootGrid.PointerReleased += RootGrid_PointerReleased;
            RootGrid.PointerCaptureLost += (_, _) => EndCtrlDrag();
            RootGrid.RightTapped += RootGrid_RightTapped;
            RootGrid.Loaded += RootGrid_Loaded;
            RootGrid.PointerEntered += (_, _) => HoverSurface.Opacity = 1;
            RootGrid.PointerExited += (_, _) => HoverSurface.Opacity = _isCtrlDragging ? 1 : 0;

            SettingsService.SettingsChanged += SettingsService_SettingsChanged;
            AppTheme.Attach(this);
            Closed += DesktopOverlayWindow_Closed;
        }

        /// <summary>מציג את התצוגה בלי להפעיל אותה. הגודל והמיקום נקבעים מיד כשהתוכן נטען.</summary>
        public void Show()
        {
            AppWindow.ResizeClient(new SizeInt32(1, 1));
            WindowHelper.ShowWithoutActivating(this);
        }

        private void RootGrid_Loaded(object sender, RoutedEventArgs e)
        {
            if (_loaded || _closed)
            {
                return;
            }

            _loaded = true;

            if (RootGrid.XamlRoot is { } xamlRoot)
            {
                _lastRasterizationScale = xamlRoot.RasterizationScale;
                xamlRoot.Changed += XamlRoot_Changed;
            }

            SetupShadows();
            RefreshContent();
            ApplyPosition();
            _contentTimer.Start();
        }

        private void XamlRoot_Changed(XamlRoot sender, XamlRootChangedEventArgs args)
        {
            if (_closed || sender.RasterizationScale == _lastRasterizationScale)
            {
                return;
            }

            _lastRasterizationScale = sender.RasterizationScale;
            ApplyPosition();
        }

        private void SettingsService_SettingsChanged(object? sender, EventArgs e)
        {
            void Apply()
            {
                if (_closed)
                {
                    return;
                }

                ApplyTopmost();
                RefreshContent();
                ApplyPosition();
            }

            if (DispatcherQueue.HasThreadAccess)
            {
                Apply();
            }
            else
            {
                // false = התור כבר נסגר (התוכנה בדרך החוצה), ואין מה לעדכן
                _ = DispatcherQueue.TryEnqueue(Apply);
            }
        }

        /// <summary>בונה ומציגה את תפריט ההקשר של התצוגה החופשית - זהה ברוחו לתפריט ההקשר של הוידג'ט בשורת המשימות (הגדרות/אודות), עם "כיבוי" ייעודי לתצוגה הזו בלבד.</summary>
        private void RootGrid_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            e.Handled = true;
            EndCtrlDrag();

            // נבנה מחדש בכל פתיחה, ולכן תמיד בערכה הנוכחית של Windows
            var menu = new MenuFlyout
            {
                ShouldConstrainToRootBounds = false,
                MenuFlyoutPresenterStyle = MainWindow.BuildMenuPresenterStyle(AppTheme.IsDark),
            };

            var settingsItem = new MenuFlyoutItem { Text = "הגדרות...", Icon = new FontIcon { Glyph = "" } };
            settingsItem.Click += (_, _) => _openSettingsToDesktopTab();
            menu.Items.Add(settingsItem);

            var disableItem = new MenuFlyoutItem { Text = "כיבוי", Icon = new FontIcon { Glyph = "" } };
            disableItem.Click += (_, _) =>
            {
                AppSettings settings = SettingsService.Current;
                settings.OverlayEnabled = false;
                SettingsService.Save(settings);
            };
            menu.Items.Add(disableItem);

            menu.Items.Add(new MenuFlyoutSeparator());

            var aboutItem = new MenuFlyoutItem { Text = "אודות", Icon = new FontIcon { Glyph = "" } };
            aboutItem.Click += async (_, _) =>
            {
                try
                {
                    await AboutDialogHelper.ShowAsync(this);
                }
                catch (Exception ex)
                {
                    ErrorLog.Write("About", ex);
                }
            };
            menu.Items.Add(aboutItem);

            // תפריט על חלון NOACTIVATE לא תמיד נסגר בלחיצה בחוץ; GlobalClickWatcher הוא רשת ביטחון.
            GlobalClickWatcher? menuClickWatcher = null;
            menu.Opened += (_, _) =>
            {
                menuClickWatcher?.Dispose();
                menuClickWatcher = new GlobalClickWatcher(
                    onClickOutside: () => DispatcherQueue.TryEnqueue(() => menu.Hide()),
                    getProtectedRootHandles: MainWindow.GetUiThreadWindows);
            };
            menu.Closed += (_, _) =>
            {
                menuClickWatcher?.Dispose();
                menuClickWatcher = null;
            };

            // נפתח בדיוק במיקום הסמן
            menu.ShowAt(RootGrid, new FlyoutShowOptions { Position = e.GetPosition(RootGrid) });
        }

        private void RootGrid_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            if (!e.GetCurrentPoint(RootGrid).Properties.IsLeftButtonPressed)
            {
                return;
            }

            e.Handled = true;

            if (NativeMethods.GetKeyState(NativeMethods.VK_CONTROL) >= 0 || SettingsService.Current.LockOverlayPosition)
            {
                return;
            }

            _isCtrlDragging = true;
            _dragMoved = false;
            NativeMethods.GetCursorPos(out _dragStartScreenPhysical);
            _dragStartWindowPhysical = AppWindow.Position;
            RootGrid.CapturePointer(e.Pointer);
        }

        private void RootGrid_PointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (!_isCtrlDragging)
            {
                return;
            }

            NativeMethods.GetCursorPos(out NativeMethods.POINT current);
            int deltaX = current.X - _dragStartScreenPhysical.X;
            int deltaY = current.Y - _dragStartScreenPhysical.Y;

            if (!_dragMoved && (Math.Abs(deltaX) > DragThresholdPhysicalPixels || Math.Abs(deltaY) > DragThresholdPhysicalPixels))
            {
                _dragMoved = true;
            }

            if (_dragMoved)
            {
                MoveWindowPhysical(_dragStartWindowPhysical.X + deltaX, _dragStartWindowPhysical.Y + deltaY);
            }
        }

        private void RootGrid_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (!_isCtrlDragging ||
                e.GetCurrentPoint(RootGrid).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonReleased)
            {
                return;
            }

            e.Handled = true;
            EndCtrlDrag();
            RootGrid.ReleasePointerCapture(e.Pointer);
        }

        /// <summary>
        /// מסיים גרירה. אם התצוגה זזה, שומרים את המיקום החדש כ"מיקום מותאם אישית" - בדיוק כמו
        /// הגרירה החופשית בוידג'ט בשורת המשימות.
        /// </summary>
        private void EndCtrlDrag()
        {
            if (!_isCtrlDragging)
            {
                return;
            }

            _isCtrlDragging = false;

            if (_dragMoved)
            {
                double scale = WindowHelper.GetScale(this);
                PointInt32 position = AppWindow.Position;
                AppSettings settings = SettingsService.Current;
                settings.OverlayPositionMode = OverlayPosition.Custom;
                settings.OverlayCustomX = position.X / scale;
                settings.OverlayCustomY = position.Y / scale;
                SettingsService.Save(settings);
            }

            _dragMoved = false;
        }

        private void ApplyTopmost()
        {
            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsAlwaysOnTop = SettingsService.Current.OverlayAlwaysOnTop;
            }
        }

        /// <summary>מיפוי מפתח פריט (כפי שמופיע ב-AppSettings.OverlayItemOrder) ל-TextBlock המתאים לו.</summary>
        private Dictionary<string, TextBlock> ItemTextBlocks => new()
        {
            ["DayParasha"] = DayParashaText,
            ["Holiday"] = HolidayText,
            ["HebrewDate"] = HebrewDateText,
            ["GregorianDate"] = GregorianDateText,
            ["Time"] = TimeText,
        };

        private void RefreshContent()
        {
            AppSettings settings = SettingsService.Current;
            DateTime now = AppTimeService.Now();

            FontFamily defaultFont = new(string.IsNullOrWhiteSpace(settings.OverlayFontFamilyName) ? "Segoe UI" : settings.OverlayFontFamilyName);
            Brush defaultBrush = new SolidColorBrush(TryParseColor(settings.OverlayTextColorHex, out Color color) ? color : Colors.White);

            DateTime hebrewDisplayDate = HebrewDayRolloverService.GetEffectiveHebrewDate(now, settings, SettingsService.BuildLocation());
            HebrewDateDisplay hebrewDisplay = HebrewDateFormatter.Format(hebrewDisplayDate);
            string? holidayName = HolidayCalendar.GetDisplayText(hebrewDisplayDate, HolidayDisplayContext.Overlay);

            DayParashaText.Visibility = settings.OverlayShowDayAndParasha ? Visibility.Visible : Visibility.Collapsed;
            DayParashaText.Text = hebrewDisplay.TopLine;
            ApplyItemStyle(DayParashaText, settings.OverlayDayParashaStyle, defaultFont, defaultBrush, settings.OverlayFontSize * 0.55);

            HolidayText.Visibility = settings.OverlayShowHoliday && holidayName is not null ? Visibility.Visible : Visibility.Collapsed;
            HolidayText.Text = holidayName ?? string.Empty;
            ApplyItemStyle(HolidayText, settings.OverlayHolidayStyle, defaultFont, defaultBrush, settings.OverlayFontSize * 0.5);

            HebrewDateText.Visibility = settings.OverlayShowHebrewDate ? Visibility.Visible : Visibility.Collapsed;
            HebrewDateText.Text = hebrewDisplay.BottomLine;
            ApplyItemStyle(HebrewDateText, settings.OverlayHebrewDateStyle, defaultFont, defaultBrush, settings.OverlayFontSize * 0.7);

            GregorianDateText.Visibility = settings.OverlayShowGregorianDate ? Visibility.Visible : Visibility.Collapsed;
            // GregorianDisplayCulture: תאריך לועזי גם כשלוח השנה של Windows מוגדר לעברי.
            GregorianDateText.Text = now.ToString("dd/MM/yyyy", AppTimeService.GregorianDisplayCulture);
            ApplyItemStyle(GregorianDateText, settings.OverlayGregorianDateStyle, defaultFont, defaultBrush, settings.OverlayFontSize * 0.5);

            TimeText.Visibility = settings.OverlayShowTime ? Visibility.Visible : Visibility.Collapsed;
            TimeText.Text = AppTimeService.FormatClockTime(now);
            TimeText.FontWeight = FontWeights.SemiBold;
            ApplyItemStyle(TimeText, settings.OverlayTimeStyle, defaultFont, defaultBrush, settings.OverlayFontSize);

            ApplyItemOrder(settings.OverlayItemOrder);
        }

        /// <summary>מסדרת מחדש את סדר הילדים ב-LinesPanel לפי רשימת המפתחות הנתונה (מלמעלה למטה). מפתחות לא-מוכרים או חסרים מתעלמים בשקט.</summary>
        private void ApplyItemOrder(List<string> order)
        {
            Dictionary<string, TextBlock> map = ItemTextBlocks;
            var wanted = new List<TextBlock>();

            foreach (string key in order)
            {
                if (map.TryGetValue(key, out TextBlock? block))
                {
                    wanted.Add(block);
                    map.Remove(key);
                }
            }

            // כל פריט שלא הוזכר ברשימה (מקרה קצה - הגדרות פגומות/ישנות) מתווסף בסוף, כדי לא "לאבד" אותו.
            wanted.AddRange(map.Values);

            // סידור מחדש רק כשהסדר באמת השתנה - נקרא כל שנייה
            if (LinesPanel.Children.Cast<UIElement>().SequenceEqual(wanted))
            {
                return;
            }

            LinesPanel.Children.Clear();
            foreach (TextBlock block in wanted)
            {
                LinesPanel.Children.Add(block);
            }
        }

        private static void ApplyItemStyle(TextBlock block, OverlayItemStyle itemStyle, FontFamily defaultFont, Brush defaultBrush, double defaultSize)
        {
            if (itemStyle.UseCustomStyle)
            {
                block.FontFamily = new FontFamily(string.IsNullOrWhiteSpace(itemStyle.FontFamilyName) ? "Segoe UI" : itemStyle.FontFamilyName);
                block.FontSize = ValidFontSize(itemStyle.FontSize);
                block.Foreground = TryParseColor(itemStyle.ColorHex, out Color color) ? new SolidColorBrush(color) : defaultBrush;
            }
            else
            {
                block.FontFamily = defaultFont;
                block.FontSize = ValidFontSize(defaultSize);
                block.Foreground = defaultBrush;
            }
        }

        // FontSize לא חיובי זורק חריגה ב-XAML; ערך פגום בהגדרות לא יפיל את התצוגה
        private static double ValidFontSize(double size) => size > 0 && double.IsFinite(size) ? size : 12.0;

        /// <summary>מודד את התוכן ומתאים אליו את גודל החלון (כמו SizeToContent ב-WPF). המיקום (פינה שמאלית עליונה) נשאר.</summary>
        private void ResizeToContent()
        {
            if (_closed)
            {
                return;
            }

            Size desired = WindowHelper.MeasureContent(this);
            if (desired.Width <= 0 || desired.Height <= 0)
            {
                return;
            }

            double scale = WindowHelper.GetScale(this);
            SizeInt32 current = AppWindow.ClientSize;
            if (current.Width != Math.Max(1, (int)Math.Ceiling(desired.Width * scale)) ||
                current.Height != Math.Max(1, (int)Math.Ceiling(desired.Height * scale)))
            {
                WindowHelper.ResizeClientDip(this, desired.Width, desired.Height);
            }
        }

        /// <summary>
        /// ממקם את התצוגה לפי ההגדרות: פינות/מרכז של אזור העבודה של המסך הראשי (כמו
        /// SystemParameters.WorkArea ב-WPF), או המיקום המותאם אישית (DIP, מומר לפיקסלים).
        /// </summary>
        internal void ApplyPosition()
        {
            ResizeToContent();

            // בזמן גרירה פעילה לא "מתקנים" את המיקום מחדש ביחס להגדרות - אחרת
            // הגרירה "תילחם" בעדכון האוטומטי. המיקום נשמר בפועל רק בשחרור.
            if (_isCtrlDragging || _closed)
            {
                return;
            }

            AppSettings settings = SettingsService.Current;
            RectInt32 workArea = DisplayArea.Primary.WorkArea;
            double scale = WindowHelper.GetScale(this);

            SizeInt32 size = AppWindow.Size;
            double width = size.Width;
            double height = size.Height;
            double margin = 40.0 * scale;
            double right = workArea.X + workArea.Width;
            double bottom = workArea.Y + workArea.Height;

            (double left, double top) = settings.OverlayPositionMode switch
            {
                OverlayPosition.TopLeft => (workArea.X + margin, workArea.Y + margin),
                OverlayPosition.TopRight => (right - width - margin, workArea.Y + margin),
                OverlayPosition.BottomLeft => (workArea.X + margin, bottom - height - margin),
                OverlayPosition.BottomRight => (right - width - margin, bottom - height - margin),
                OverlayPosition.Custom => (settings.OverlayCustomX * scale, settings.OverlayCustomY * scale),
                _ => (workArea.X + (workArea.Width - width) / 2.0, workArea.Y + (workArea.Height - height) / 2.0),
            };

            MoveWindowPhysical((int)Math.Round(left), (int)Math.Round(top));
        }

        private void MoveWindowPhysical(int left, int top) =>
            NativeMethods.SetWindowPos(_hwnd, IntPtr.Zero, left, top, 0, 0,
                NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);

        /// <summary>
        /// צל רך מתחת לטקסט (כמו DropShadowEffect: טשטוש 8, הסטה 1, אטימות 0.6, שחור). לכל שורה
        /// SpriteVisual עם DropShadow שהמסכה שלו היא צורת הטקסט עצמו, מאחורי השורות.
        /// </summary>
        private void SetupShadows()
        {
            Compositor compositor = ElementCompositionPreview.GetElementVisual(ShadowHost).Compositor;
            ContainerVisual container = compositor.CreateContainerVisual();
            ElementCompositionPreview.SetElementChildVisual(ShadowHost, container);

            foreach (TextBlock block in ItemTextBlocks.Values)
            {
                DropShadow shadow = compositor.CreateDropShadow();
                shadow.BlurRadius = 8f;
                shadow.Opacity = 0.6f;
                shadow.Color = Colors.Black;
                shadow.Offset = new Vector3(0.7f, 0.7f, 0f); // ShadowDepth=1 בכיוון ברירת המחדל (315°)
                shadow.Mask = block.GetAlphaMask();

                SpriteVisual sprite = compositor.CreateSpriteVisual();
                sprite.Shadow = shadow;
                container.Children.InsertAtTop(sprite);
                _shadows[block] = sprite;
            }

            LinesPanel.LayoutUpdated += (_, _) => SyncShadows();
        }

        /// <summary>מיישר כל צל לגבולות השורה שלו (אחרי כל שינוי פריסה: טקסט, גופן, סדר, הסתרה).</summary>
        private void SyncShadows()
        {
            if (_closed)
            {
                return;
            }

            foreach ((TextBlock block, SpriteVisual sprite) in _shadows)
            {
                if (block.Visibility != Visibility.Visible || block.ActualWidth <= 0 || block.Parent is null)
                {
                    sprite.Size = Vector2.Zero;
                    continue;
                }

                Point origin = block.TransformToVisual(ShadowHost).TransformPoint(new Point(0, 0));
                sprite.Offset = new Vector3((float)origin.X, (float)origin.Y, 0f);
                sprite.Size = new Vector2((float)block.ActualWidth, (float)block.ActualHeight);
            }
        }

        private static bool TryParseColor(string hex, out Color color)
        {
            try
            {
                color = AppTheme.ParseColor(hex);
                return true;
            }
            catch (Exception ex) when (ex is FormatException or ArgumentException or NullReferenceException)
            {
                color = Colors.White;
                return false;
            }
        }

        private void DesktopOverlayWindow_Closed(object sender, WindowEventArgs args)
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            _contentTimer.Stop();
            SettingsService.SettingsChanged -= SettingsService_SettingsChanged;

            if (RootGrid.XamlRoot is { } xamlRoot)
            {
                xamlRoot.Changed -= XamlRoot_Changed;
            }
        }
    }
}
