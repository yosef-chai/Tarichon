#if DEBUG
using System.Diagnostics;
using System.Runtime.InteropServices.WindowsRuntime;
using HebrewTaskbarWidget.Interop;
using HebrewTaskbarWidget.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Windows.UI;

namespace HebrewTaskbarWidget.SelfTests
{
    /// <summary>בדיקות ממשק בתוך התוכנה, כי WinUI לא נטען בתהליך של xUnit (רק ב-Debug).
    /// --ui-selftest &lt;dir&gt;: צילומים ו-results.txt ל-dir, הגדרות מבודדות, קוד יציאה = מספר הכישלונות.</summary>
    internal static partial class SelfTestRunner
    {
        private static readonly List<(string Name, Func<Task> Run)> Checks = new();
        private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(60);

        public static string OutputDirectory { get; private set; } = "";

        private static void Add(string name, Func<Task> run) => Checks.Add((name, run));

        public static async Task<int> RunAsync(string outputDirectory, string? filter)
        {
            OutputDirectory = outputDirectory;
            Directory.CreateDirectory(outputDirectory);
            string settingsDir = Path.Combine(outputDirectory, "settings");
            Directory.CreateDirectory(settingsDir);
            SettingsService.IsolateForTests(settingsDir);
            StartupService.RunKeyPathOverride = @"Software\TarichonTests\Run";
            // מפתח נפרד מזה של בדיקות היחידה: הן רצות במקביל ומוחקות את שלהן, והבדיקה כאן נכשלה לפעמים
            WindowsClockVisibilityService.KeyPathOverride = @"Software\TarichonUiTests\Clock";
            Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\TarichonUiTests\Clock\Advanced").Dispose();

            RegisterChecks();

            var lines = new List<string>();
            int failures = 0;
            foreach ((string name, Func<Task> run) in Checks)
            {
                if (filter is not null && !name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                ResetSettings();
                var sw = Stopwatch.StartNew();
                try
                {
                    Task task = run();
                    if (await Task.WhenAny(task, Task.Delay(CheckTimeout)) != task)
                    {
                        throw new TimeoutException($"הבדיקה לא הסתיימה תוך {CheckTimeout.TotalSeconds} שניות");
                    }

                    await task;
                    lines.Add($"PASS {name} ({sw.ElapsedMilliseconds}ms)");
                }
                catch (Exception ex)
                {
                    failures++;
                    lines.Add($"FAIL {name}: {ex.GetType().Name}: {ex.Message.ReplaceLineEndings(" ")}");
                    ErrorLog.Write("SelfTest " + name, ex);
                }
                finally
                {
                    CloseStrayWindows();
                }

                await File.WriteAllLinesAsync(Path.Combine(outputDirectory, "results.txt"), lines);
            }

            lines.Add($"DONE {Checks.Count - failures}/{Checks.Count}");
            await File.WriteAllLinesAsync(Path.Combine(outputDirectory, "results.txt"), lines);
            return failures;
        }

        /// <summary>הרשמה של כל קבוצות הבדיקות (מוגדרות בקבצים החלקיים בתיקייה הזו).</summary>
        static partial void RegisterChecks();

        private static readonly List<Window> OpenedWindows = new();

        /// <summary>חלון שנפתח בבדיקה נסגר בסופה גם אם הבדיקה נכשלה.</summary>
        public static T Track<T>(T window) where T : Window
        {
            OpenedWindows.Add(window);
            return window;
        }

        private static void CloseStrayWindows()
        {
            foreach (Window w in OpenedWindows)
            {
                try
                {
                    w.Close();
                }
                catch (Exception)
                {
                    // כבר נסגר
                }
            }

            OpenedWindows.Clear();
        }

        public static void ResetSettings()
        {
            SettingsService.Save(new Models.AppSettings());
            StartupService.SetEnabled(false);
        }

        /// <summary>נותן ל-XAML לסיים טעינה, סידור ורינדור.</summary>
        public static async Task WaitIdleAsync(int ms = 150)
        {
            await Task.Delay(ms);
            var done = new TaskCompletionSource();
            if (!App.UiQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => done.TrySetResult()))
            {
                throw new InvalidOperationException("תור ה-UI כבר לא פעיל");
            }

            await done.Task;
        }

        /// <summary>
        /// מציג רכיב בחלון מארח מחוץ למסך (בלי מיקוד), בגודל נתון, בערכת הנושא הנתונה, ומחכה לסידור.
        /// </summary>
        public static async Task<Window> HostAsync(FrameworkElement element, double width, double height, bool dark)
        {
            var host = Track(new Window());
            // ThemeResource ולא Resources[...]: אחרת המברשת נשארת של ערכת האפליקציה (בהיר)
            var root = (Microsoft.UI.Xaml.Controls.Grid)Microsoft.UI.Xaml.Markup.XamlReader.Load(
                "<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" FlowDirection=\"RightToLeft\" Background=\"{ThemeResource WindowBackgroundBrush}\" />");
            root.Children.Add(element);
            host.Content = root;
            WindowHelper.ConfigureFloating(host, transparent: false, topmost: false, noActivate: true);
            AppTheme.Apply(host, dark);
            host.AppWindow.Move(new Windows.Graphics.PointInt32(-32000, -32000));
            WindowHelper.ShowWithoutActivating(host);
            WindowHelper.ResizeClientDip(host, width, height);
            await WaitIdleAsync(300);
            return host;
        }

        /// <summary>צילום של רכיב חי (בתוך חלון גלוי) כ-PNG לתיקיית הפלט, ומחזיר את הפיקסלים לבדיקה.
        /// underlay: רקע אטום מתחת לפיקסלים השקופים (Mica ו-Acrylic לא נכללים בצילום).</summary>
        public static async Task<Snapshot> SnapshotAsync(UIElement element, string name, Color? underlay = null)
        {
            var rtb = new RenderTargetBitmap();
            await rtb.RenderAsync(element);
            IBuffer buffer = await rtb.GetPixelsAsync();
            byte[] pixels = buffer.ToArray();
            if (underlay is { } u)
            {
                // BGRA מוכפל באלפא: הרקע נכנס לפי מה שחסר לאטימות
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    int rest = 255 - pixels[i + 3];
                    pixels[i] = (byte)(pixels[i] + u.B * rest / 255);
                    pixels[i + 1] = (byte)(pixels[i + 1] + u.G * rest / 255);
                    pixels[i + 2] = (byte)(pixels[i + 2] + u.R * rest / 255);
                    pixels[i + 3] = 255;
                }
            }

            var snapshot = new Snapshot(pixels, rtb.PixelWidth, rtb.PixelHeight);

            string path = Path.Combine(OutputDirectory, name + ".png");
            using (var stream = new InMemoryRandomAccessStream())
            {
                BitmapEncoder encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
                encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
                    (uint)rtb.PixelWidth, (uint)rtb.PixelHeight, 96, 96, pixels);
                await encoder.FlushAsync();
                stream.Seek(0);
                using FileStream file = File.Create(path);
                await stream.AsStreamForRead().CopyToAsync(file);
            }

            return snapshot;
        }

        public static IEnumerable<T> FindDescendants<T>(DependencyObject root) where T : DependencyObject
        {
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, i);
                if (child is T match)
                {
                    yield return match;
                }

                foreach (T nested in FindDescendants<T>(child))
                {
                    yield return nested;
                }
            }
        }

        public static void Check(bool condition, string message)
        {
            if (!condition)
            {
                throw new SelfTestFailure(message);
            }
        }

        public static void CheckEqual<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new SelfTestFailure($"{what}: צפוי '{expected}', התקבל '{actual}'");
            }
        }

        /// <summary>שני צבעים כמעט זהים (החלקת קצוות ושקיפות קלה מזיזות ערוץ בכמה יחידות).</summary>
        public static void CheckColorClose(Color expected, Color actual, string what, int tolerance = 6)
        {
            bool close = Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance
                && Math.Abs(expected.B - actual.B) <= tolerance;
            Check(close, $"{what}: צפוי {AppTheme.ToHex(expected)}, התקבל {AppTheme.ToHex(actual)}");
        }
    }

    internal sealed class SelfTestFailure(string message) : Exception(message);

    internal readonly record struct Snapshot(byte[] Bgra, int Width, int Height)
    {
        public Color PixelAt(int x, int y)
        {
            x = Math.Clamp(x, 0, Width - 1);
            y = Math.Clamp(y, 0, Height - 1);
            int i = (y * Width + x) * 4;
            return Color.FromArgb(Bgra[i + 3], Bgra[i + 2], Bgra[i + 1], Bgra[i]);
        }
    }
}
#endif
