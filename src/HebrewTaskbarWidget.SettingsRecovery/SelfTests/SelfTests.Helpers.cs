#if DEBUG
using System.Numerics;
using HebrewTaskbarWidget.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;

namespace HebrewTaskbarWidget.SelfTests
{
    internal static partial class SelfTestRunner
    {
        static partial void RegisterChecks()
        {
            RegisterSettingsChecks();
            RegisterDialogChecks();
            RegisterWidgetChecks();
            RegisterMarkdownChecks();
            RegisterPopupChecks();
        }

        private static readonly bool[] BothThemes = { false, true };

        private static string ThemeName(bool dark) => dark ? "dark" : "light";

        /// <summary>לחיצה כמו של משתמש (דרך נגישות), כולל האירוע Click.</summary>
        private static void Click(Button button)
        {
            Check(button.IsEnabled, $"הכפתור '{button.Content}' מושבת");
            new ButtonAutomationPeer(button).Invoke();
        }

        private static Color PaletteColor(bool dark, string key) => AppTheme.ParseColor(AppTheme.GetPalette(dark)[key]);

        /// <summary>צבע אטום של מברשת (Acrylic: צבע הגיבוי), או null אם אין צבע אחד.</summary>
        private static Color? ColorOf(Brush? brush) => brush switch
        {
            SolidColorBrush solid => WithOpacity(solid.Color, solid.Opacity),
            AcrylicBrush acrylic => acrylic.FallbackColor,
            _ => null,
        };

        private static Color WithOpacity(Color c, double opacity) => Color.FromArgb((byte)Math.Round(c.A * opacity), c.R, c.G, c.B);

        private static Color Blend(Color over, Color under)
        {
            double a = over.A / 255.0;
            byte Mix(byte f, byte b) => (byte)Math.Round(f * a + b * (1 - a));
            return Color.FromArgb(255, Mix(over.R, under.R), Mix(over.G, under.G), Mix(over.B, under.B));
        }

        private static double Contrast(Color a, Color b) => AppTheme.ContrastRatio(AppTheme.ToHex(a), AppTheme.ToHex(b));

        /// <summary>רקע הבסיס כשהחלון שקוף (Mica): הצבע של Windows 11 לבהיר ולכהה.</summary>
        private static Color BaseBackground(bool dark) => dark ? Color.FromArgb(255, 0x20, 0x20, 0x20) : Color.FromArgb(255, 0xF3, 0xF3, 0xF3);

        /// <summary>
        /// כל טקסט גלוי ופעיל מתחת ל-root קריא: צבע הטקסט (כולל שקיפות) מול הרקעים שמאחוריו, לפחות 4.5:1.
        /// </summary>
        private static void CheckTextContrast(FrameworkElement root, bool dark, string what, Func<TextBlock, bool>? exempt = null, double minimum = 4.5)
        {
            var failures = new List<string>();
            int checkedCount = 0;
            foreach (TextBlock text in FindDescendants<TextBlock>(root))
            {
                // סמלילים (תווים פרטיים של גופן הסמלים) נמדדים בכלל של רכיבים גרפיים, לא כאן
                if (string.IsNullOrWhiteSpace(text.Text) || text.Text.All(c => c is >= '\uE000' and <= '\uF8FF')
                    || text.ActualWidth < 1 || ColorOf(text.Foreground) is not { } fg || exempt?.Invoke(text) == true)
                {
                    continue;
                }

                var chain = new List<DependencyObject>();
                for (DependencyObject? node = text; node is not null && node != root; node = VisualTreeHelper.GetParent(node))
                {
                    chain.Add(node);
                }

                chain.Add(root);
                if (chain.OfType<UIElement>().Any(e => e.Visibility != Visibility.Visible) || chain.OfType<Control>().Any(c => !c.IsEnabled))
                {
                    continue;
                }

                double opacity = chain.OfType<UIElement>().Aggregate(1.0, (o, e) => o * e.Opacity);
                if (opacity < 0.05)
                {
                    continue;
                }

                Color background = BaseBackground(dark);
                for (int i = chain.Count - 1; i > 0; i--)
                {
                    Brush? brush = chain[i] switch
                    {
                        Panel p => p.Background,
                        Border b => b.Background,
                        ContentPresenter c => c.Background,
                        _ => null,
                    };
                    if (ColorOf(brush) is { } bg && chain[i] is UIElement { Opacity: > 0.05 })
                    {
                        background = Blend(bg, background);
                    }

                    // שכבות אחיות שמתחת לטקסט (למשל מילוי של היום הנוכחי בלוח)
                    if (chain[i] is Panel panel)
                    {
                        Point center = text.TransformToVisual(panel).TransformPoint(new Point(text.ActualWidth / 2, text.ActualHeight / 2));
                        foreach (UIElement layer in panel.Children.TakeWhile(c => c != chain[i - 1]))
                        {
                            Brush? layerBrush = layer switch { Border b => b.Background, Panel p => p.Background, _ => null };
                            if (layer is FrameworkElement { Visibility: Visibility.Visible, Opacity: > 0.05 } fe && ColorOf(layerBrush) is { } lc
                                && BoundsIn(fe, panel).Contains(center))
                            {
                                background = Blend(WithOpacity(lc, fe.Opacity), background);
                            }
                        }
                    }
                }

                Color effective = Blend(WithOpacity(fg, opacity), background);
                double ratio = Contrast(effective, background);
                checkedCount++;
                if (ratio < minimum)
                {
                    failures.Add($"'{Shorten(text.Text)}' {AppTheme.ToHex(effective)} על {AppTheme.ToHex(background)} = {ratio:0.0}");
                }
            }

            Check(checkedCount > 0, $"{what}: לא נמצא טקסט לבדיקת ניגודיות");
            Check(failures.Count == 0, $"{what} ({ThemeName(dark)}): ניגודיות נמוכה: " + string.Join("; ", failures.Distinct().Take(8)));
        }

        private static string Shorten(string text) => text.Length > 24 ? text[..24] + "…" : text;

        /// <summary>
        /// צילום בלי Translation (של ThemeShadow): עם Translation הצילום יוצא ריק. מחזיר את הערכים אחר כך.
        /// </summary>
        private static async Task<Snapshot> SnapshotFlatAsync(FrameworkElement element, string name, Color? underlay = null)
        {
            var lifted = FindDescendants<UIElement>(element).Prepend(element).Where(e => e.Translation != Vector3.Zero)
                .Select(e => (Element: e, e.Translation)).ToList();
            foreach (var (e, _) in lifted)
            {
                e.Translation = Vector3.Zero;
            }

            try
            {
                await WaitIdleAsync(100);
                Snapshot snapshot = await SnapshotAsync(element, name, underlay);
                Check(snapshot.Width > 0 && snapshot.Height > 0, $"הצילום {name} ריק");
                return snapshot;
            }
            finally
            {
                foreach (var (e, t) in lifted)
                {
                    e.Translation = t;
                }
            }
        }

        /// <summary>הצבע ברוב הפיקסלים של שורה במרכז הצילום - הרקע של המשטח.</summary>
        private static Color DominantColor(Snapshot snapshot, Rect area)
        {
            var counts = new Dictionary<uint, int>();
            for (int y = (int)area.Top; y < (int)area.Bottom; y += 3)
            {
                for (int x = (int)area.Left; x < (int)area.Right; x += 3)
                {
                    Color c = snapshot.PixelAt(x, y);
                    if (c.A < 250)
                    {
                        continue;
                    }

                    uint key = (uint)(c.R << 16 | c.G << 8 | c.B);
                    counts[key] = counts.GetValueOrDefault(key) + 1;
                }
            }

            Check(counts.Count > 0, "אין פיקסלים אטומים באזור");
            uint top = counts.MaxBy(kv => kv.Value).Key;
            return Color.FromArgb(255, (byte)(top >> 16), (byte)(top >> 8), (byte)top);
        }

        /// <summary>הגבולות של רכיב ביחס לרכיב אחר.</summary>
        private static Rect BoundsIn(FrameworkElement element, UIElement relativeTo) =>
            element.TransformToVisual(relativeTo).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));

        /// <summary>מחכה עד שהתנאי מתקיים (טעינה, אנימציה), עד זמן מוגבל.</summary>
        private static async Task<bool> WaitUntilAsync(Func<bool> condition, int timeoutMs = 3000)
        {
            for (int waited = 0; waited < timeoutMs; waited += 50)
            {
                if (condition())
                {
                    return true;
                }

                await WaitIdleAsync(50);
            }

            return condition();
        }
    }
}
#endif
