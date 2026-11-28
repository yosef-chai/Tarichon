#if DEBUG
using System.Reflection;
using HebrewTaskbarWidget.Interop;
using HebrewTaskbarWidget.Models;
using HebrewTaskbarWidget.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace HebrewTaskbarWidget.SelfTests
{
    /// <summary>הודעות, עריכת זמן, התראה צפה ותפריט ההקשר של הוידג'ט: תוכן, כפתורים וערכת נושא.</summary>
    internal static partial class SelfTestRunner
    {
        private static void RegisterDialogChecks()
        {
            foreach (bool dark in BothThemes)
            {
                Add($"Dialogs: הודעה עם כפתורים משותפים ({ThemeName(dark)})", () => MessageBoxUsesSharedButtons(dark));
                Add($"Dialogs: עריכת זמן בערכה המשותפת ({ThemeName(dark)})", () => ZmanEditDialogUsesSharedTheme(dark));
                Add($"Dialogs: התראה צפה בערכה המשותפת ({ThemeName(dark)})", () => ToastUsesSharedTheme(dark));
            }

            Add("Dialogs: שורה כפולה מציעה רק שיטות אחרות", ZmanEditDuplicateOffersOtherMethods);
            Add("Dialogs: הדלקת נרות לפי הלוח", ZmanEditCandleLightingByLuach);
        }

        private static void RegisterWidgetChecks()
        {
            Add("Widget: מתחת לחלון במסך מלא ומעל שורת המשימות", WidgetFollowsTaskbarZOrder);
            foreach (bool dark in BothThemes)
            {
                Add($"Widget: תפריט ההקשר במשטח ובטקסט של הערכה ({ThemeName(dark)})", () => ContextMenuUsesThemedSurface(dark));
            }
        }

        /// <summary>שורת משימות מדומה (בשולחן העבודה הנסתר אין Explorer) וחלון במסך מלא, רגיל ועליון.</summary>
        private static async Task WidgetFollowsTaskbarZOrder()
        {
            if (NativeMethods.FindWindow("Shell_TrayWnd", null) != IntPtr.Zero)
            {
                return; // שולחן העבודה האמיתי - לא נוגעים בשורת המשימות
            }

            const uint noMove = NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE;
            IntPtr tray = FakeWindow.Create("Shell_TrayWnd", topmost: true, 0, 700, 1000, 40);
            IntPtr full = IntPtr.Zero;
            var widget = Track(new Window());
            WindowHelper.ConfigureFloating(widget, transparent: false, topmost: true, noActivate: true);
            widget.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(100, 700, 80, 30));
            WindowHelper.ShowWithoutActivating(widget);
            IntPtr hwnd = WindowHelper.GetHwnd(widget);
            var guard = new TaskbarZOrderGuard(hwnd, App.UiQueue);
            try
            {
                guard.Start();
                Windows.Graphics.RectInt32 screen = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(widget.AppWindow.Id, Microsoft.UI.Windowing.DisplayAreaFallback.Primary).OuterBounds;
                foreach (bool topmostWindow in BothThemes)
                {
                    // כמו Explorer: חלון במסך מלא עולה, ושורת המשימות יורדת מ"עליון"
                    full = FakeWindow.Create("TarichonFullScreen", topmostWindow, screen.X, screen.Y, screen.Width, screen.Height);
                    NativeMethods.SetWindowPos(tray, NativeMethods.HWND_NOTOPMOST, 0, 0, 0, 0, noMove | NativeMethods.SWP_NOOWNERZORDER);
                    NativeMethods.SetWindowPos(full, topmostWindow ? NativeMethods.HWND_TOPMOST : IntPtr.Zero, 0, 0, 0, 0, noMove);
                    NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0, noMove | NativeMethods.SWP_NOOWNERZORDER);
                    await WaitIdleAsync(600);
                    Check(FakeWindow.IsAbove(full, hwnd), $"הוידג'ט מעל חלון במסך מלא (עליון: {topmostWindow})");
                    Check(FakeWindow.IsAbove(hwnd, tray), "הוידג'ט מתחת לשורת המשימות במסך מלא");

                    // שורת המשימות נשארת "עליונה" מתחת לחלון עליון
                    if (topmostWindow)
                    {
                        NativeMethods.SetWindowPos(tray, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0, noMove);
                        NativeMethods.SetWindowPos(full, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0, noMove);
                        NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0, noMove | NativeMethods.SWP_NOOWNERZORDER);
                        await WaitIdleAsync(600);
                        Check(FakeWindow.IsAbove(full, hwnd) && FakeWindow.IsAbove(hwnd, tray), "סדר שגוי כששורת המשימות עליונה מתחת לחלון עליון");
                    }

                    FakeWindow.DestroyWindow(full);
                    full = IntPtr.Zero;
                    NativeMethods.SetWindowPos(tray, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0, noMove | NativeMethods.SWP_NOOWNERZORDER);
                    await WaitIdleAsync(600);
                    Check(FakeWindow.IsAbove(hwnd, tray), "אחרי יציאה ממסך מלא הוידג'ט לא חזר מעל שורת המשימות");
                    Check((NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE) & NativeMethods.WS_EX_TOPMOST) != 0, "הוידג'ט לא חזר להיות עליון");
                }
            }
            finally
            {
                guard.Dispose();
                widget.Close();
                FakeWindow.DestroyWindow(full);
                FakeWindow.DestroyWindow(tray);
            }
        }

        private static class FakeWindow
        {
            [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
            private struct WNDCLASS
            {
                public uint style;
                public IntPtr lpfnWndProc;
                public int cbClsExtra, cbWndExtra;
                public IntPtr hInstance, hIcon, hCursor, hbrBackground;
                public string? lpszMenuName;
                public string lpszClassName;
            }

            [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
            private static extern ushort RegisterClassW(ref WNDCLASS c);

            [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
            private static extern IntPtr CreateWindowExW(int ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);

            [System.Runtime.InteropServices.DllImport("user32.dll")]
            public static extern bool DestroyWindow(IntPtr hwnd);

            [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
            private static extern IntPtr GetModuleHandleW(string? name);

            [System.Runtime.InteropServices.DllImport("kernel32.dll")]
            private static extern IntPtr GetProcAddress(IntPtr module, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPStr)] string name);

            public static IntPtr Create(string className, bool topmost, int x, int y, int w, int h)
            {
                var c = new WNDCLASS { lpfnWndProc = GetProcAddress(GetModuleHandleW("user32.dll"), "DefWindowProcW"), lpszClassName = className };
                RegisterClassW(ref c);
                const uint popupVisible = 0x90000000;
                int ex = NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW | (topmost ? NativeMethods.WS_EX_TOPMOST : 0);
                IntPtr hwnd = CreateWindowExW(ex, className, "", popupVisible, x, y, w, h, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                Check(hwnd != IntPtr.Zero, "חלון מדומה לא נוצר");
                return hwnd;
            }

            public static bool IsAbove(IntPtr upper, IntPtr lower)
            {
                for (IntPtr w = lower; w != IntPtr.Zero; w = NativeMethods.GetWindow(w, NativeMethods.GW_HWNDPREV))
                {
                    if (w == upper)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        // ===================== הודעה =====================

        private static AppMessageBoxWindow CreateMessageBox(string text, string caption, MessageBoxButton button, MessageBoxImage icon, bool large = false)
        {
            ConstructorInfo ctor = typeof(AppMessageBoxWindow).GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance).Single();
            return Track((AppMessageBoxWindow)ctor.Invoke(new object?[] { text, caption, button, icon, null, large, null }));
        }

        private static async Task MessageBoxUsesSharedButtons(bool dark)
        {
            AppMessageBoxWindow window = CreateMessageBox("לשמור את השינויים לפני היציאה?", "תאריכון", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            AppTheme.Apply(window, dark);
            WindowHelper.CenterOn(window, null);
            Task modal = WindowHelper.ShowModalAsync(window, null);
            var root = (FrameworkElement)window.Content;
            Check(await WaitUntilAsync(() => root.Opacity == 1), "ההודעה לא הוצגה");
            await WaitIdleAsync(200);

            await SnapshotFlatAsync(root, $"message-box-{ThemeName(dark)}");
            CheckEqual(dark ? ElementTheme.Dark : ElementTheme.Light, root.ActualTheme, "ערכת הנושא");
            CheckTextContrast(root, dark, "הודעה");

            List<Button> buttons = window.ButtonsPanel.Children.OfType<Button>().ToList();
            CheckEqual("כן|לא|ביטול", string.Join("|", buttons.Select(b => (string)b.Content)), "הכפתורים");
            Check(ReferenceEquals(Application.Current.Resources["PrimaryActionButtonStyle"], buttons[0].Style), "\"כן\" לא בסגנון הראשי");
            Check(ReferenceEquals(Application.Current.Resources["ActionButtonStyle"], buttons[1].Style), "\"לא\" לא בסגנון הרגיל");
            object? defaultButton = typeof(AppMessageBoxWindow).GetField("_defaultButton", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window);
            Check(ReferenceEquals(buttons[0], defaultButton), "\"כן\" אינו ברירת המחדל");

            // המשטח בצבע של הערכה
            Border surface = FindDescendants<Border>(root).First(b => b.Name == "RootBorder");
            CheckColorClose(PaletteColor(dark, "FlyoutBackgroundBrush"), ColorOf(surface.Background)!.Value, "רקע ההודעה");

            Click(buttons[1]);
            Check(await Task.WhenAny(modal, Task.Delay(3000)) == modal, "ההודעה לא נסגרה בלחיצה");
            var result = (MessageBoxResult)typeof(AppMessageBoxWindow).GetField("_result", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(window)!;
            CheckEqual(MessageBoxResult.No, result, "התוצאה");
        }

        // ===================== עריכת זמן =====================

        private static async Task<(ZmanEditDialog Dialog, Task<bool> Shown)> ShowZmanEditAsync(ZmanEditDialog dialog, bool dark = false)
        {
            Track(dialog);
            AppTheme.Apply(dialog, dark);
            Task<bool> shown = dialog.ShowAsync(null!);
            var root = (FrameworkElement)dialog.Content;
            Check(await WaitUntilAsync(() => root.Opacity == 1), "חלון העריכה לא הוצג");
            await WaitIdleAsync(200);
            return (dialog, shown);
        }

        private static async Task ZmanEditDialogUsesSharedTheme(bool dark)
        {
            (ZmanEditDialog dialog, Task<bool> shown) = await ShowZmanEditAsync(new ZmanEditDialog(
                ZmanimCalendar.NameTzeitHakochavim, null, null, 18, true, null, null, null,
                ZmanCalculationMethod.OrHaChaim, _ => new DateTime(2026, 10, 5, 18, 32, 0)), dark);
            var root = (FrameworkElement)dialog.Content;
            await SnapshotFlatAsync(root, $"zman-edit-dialog-{ThemeName(dark)}");

            CheckEqual("שמירה", dialog.SaveButton.Content as string, "כפתור השמירה");
            Check(ReferenceEquals(Application.Current.Resources["PrimaryActionButtonStyle"], dialog.SaveButton.Style), "השמירה לא בסגנון הראשי");
            CheckEqual(dark ? ElementTheme.Dark : ElementTheme.Light, root.ActualTheme, "ערכת הנושא");
            CheckTextContrast(root, dark, "עריכת זמן");

            // הפעלת שורה כפולה מגדילה את החלון לפי התוכן, ושמירה מחזירה true עם השורה
            int before = dialog.AppWindow.Size.Height;
            dialog.DuplicateToggle.IsOn = true;
            Check(await WaitUntilAsync(() => dialog.AppWindow.Size.Height > before), "החלון לא גדל עם השורה הכפולה");
            await SnapshotFlatAsync(root, $"zman-edit-dialog-duplicate-on-{ThemeName(dark)}");
            Click(dialog.SaveButton);
            Check(await Task.WhenAny(shown, Task.Delay(3000)) == shown && shown.Result, "השמירה לא סגרה עם true");
            Check(dialog.ResultDuplicateRow is not null, "השורה הכפולה לא הוחזרה");
        }

        private static async Task ZmanEditDuplicateOffersOtherMethods()
        {
            var duplicate = new ZmanDuplicateRow { Id = "d", BaseZmanName = ZmanimCalendar.NameAlotHaShachar, CustomName = "עלות השחר (עתים לבינה)", Method = ZmanCalculationMethod.ItimLeBina };
            (ZmanEditDialog dialog, Task<bool> shown) = await ShowZmanEditAsync(new ZmanEditDialog(
                ZmanimCalendar.NameAlotHaShachar, null, null, 40, true, null, null, duplicate,
                ZmanCalculationMethod.OrHaChaim, _ => new DateTime(2026, 10, 5, 5, 18, 0)));
            await SnapshotFlatAsync((FrameworkElement)dialog.Content, "zman-edit-dialog-duplicate");

            // השיטה הכללית ושני הלוחות; לשורה הכפולה - שני הלוחות.
            List<ZmanCalculationMethod> all = ZmanimMethods.All.ToList();
            CheckEqual(all.Count + 1, dialog.MethodComboBox.Items.Count, "שיטות לשורה הראשית");
            CheckEqual(all.Count, dialog.DuplicateMethodComboBox.Items.Count, "שיטות לשורה הכפולה");
            CheckEqual(all.IndexOf(ZmanCalculationMethod.ItimLeBina), dialog.DuplicateMethodComboBox.SelectedIndex, "השיטה של השורה הכפולה");

            // אי אפשר לבחור לשורה הכפולה את השיטה של השורה הראשית.
            dialog.DuplicateMethodComboBox.SelectedIndex = all.IndexOf(ZmanCalculationMethod.OrHaChaim);
            await WaitIdleAsync();
            CheckEqual(all.IndexOf(ZmanCalculationMethod.ItimLeBina), dialog.DuplicateMethodComboBox.SelectedIndex, "בחירה של השיטה הראשית");

            dialog.Close();
            Check(!await shown, "סגירה בלי שמירה החזירה true");
        }

        private static async Task ZmanEditCandleLightingByLuach()
        {
            (ZmanEditDialog dialog, Task<bool> shown) = await ShowZmanEditAsync(new ZmanEditDialog(
                ZmanimCalendar.NameCandleLighting, null, null, 30, true, 40, null, null,
                ZmanCalculationMethod.ItimLeBina, _ => new DateTime(2026, 10, 9, 17, 38, 0)));
            await SnapshotFlatAsync((FrameworkElement)dialog.Content, "zman-edit-dialog-candles");

            CheckEqual(Visibility.Visible, dialog.CandleLightingByLuachCheckBox.Visibility, "\"לפי הלוח\"");
            Check(dialog.CandleLightingByLuachText.Text.Contains("40", StringComparison.Ordinal), "מספר הדקות של הלוח לא מוצג");
            Check(!dialog.CandleLightingMinutesTextBox.IsEnabled, "הדקות הידניות פעילות כשנבחר הלוח");

            dialog.CandleLightingByLuachCheckBox.IsOn = false;
            await WaitIdleAsync();
            Check(dialog.CandleLightingMinutesTextBox.IsEnabled, "הדקות הידניות מושבתות בלי הלוח");
            dialog.Close();
            await shown;
        }

        // ===================== התראה צפה =====================

        private static async Task ToastUsesSharedTheme(bool dark)
        {
            var toast = Track(new ToastNotificationWindow("שקיעת החמה", 10, "18:12", isTest: true, durationSecondsOverride: 60));
            AppTheme.Apply(toast, dark);
            WindowHelper.ShowWithoutActivating(toast);
            Check(await WaitUntilAsync(() => toast.Root.Opacity > 0.99), "ההתראה לא הופיעה");
            await WaitIdleAsync(200);

            CheckEqual(dark ? ElementTheme.Dark : ElementTheme.Light, toast.Root.ActualTheme, "ערכת הנושא");
            CheckColorClose(PaletteColor(dark, "FlyoutBackgroundBrush"), ColorOf(toast.ToastBorder.Background)!.Value, "רקע ההתראה");
            Snapshot snapshot = await SnapshotFlatAsync(toast.ToastBorder, $"toast-{ThemeName(dark)}");
            CheckColorClose(PaletteColor(dark, "FlyoutBackgroundBrush"), snapshot.PixelAt(snapshot.Width / 2, 6), "רקע ההתראה בצילום");
            CheckTextContrast(toast.Root, dark, "התראה");
            Check(toast.MessageText.ActualWidth > 0 && toast.SnoozeButton.ActualWidth > 0, "התוכן או הנודניק לא מוצגים");
        }

        // ===================== תפריט ההקשר =====================

        /// <summary>התפריט מ-MainWindow.xaml עצמו (בלי האירועים), נפתח כמו בוידג'ט.</summary>
        private static MenuFlyout LoadWidgetMenu()
        {
            string xaml = File.ReadAllText(FindSourceFile("MainWindow.xaml"));
            int start = xaml.IndexOf("<MenuFlyout ", StringComparison.Ordinal);
            int end = xaml.IndexOf("</MenuFlyout>", StringComparison.Ordinal) + "</MenuFlyout>".Length;
            string menu = System.Text.RegularExpressions.Regex.Replace(xaml[start..end], @"\s(Click|Opened|Closed)=""[^""]*""", "");
            menu = menu.Replace("<MenuFlyout ", "<MenuFlyout xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" ");
            return (MenuFlyout)XamlReader.Load(menu);
        }

        private static string FindSourceFile(string name)
        {
            for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            {
                string candidate = Path.Combine(dir.FullName, name);
                if (File.Exists(candidate) && File.Exists(Path.Combine(dir.FullName, "HebrewTaskbarWidget.csproj")))
                {
                    return candidate;
                }
            }

            throw new FileNotFoundException(name);
        }

        private static async Task ContextMenuUsesThemedSurface(bool dark)
        {
            var anchor = new Border { Width = 160, Height = 32, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
            Window host = await HostAsync(anchor, 420, 420, dark);
            MenuFlyout menu = LoadWidgetMenu();
            Check(!menu.ShouldConstrainToRootBounds, "התפריט מוגבל לגבולות החלון הזעיר של הוידג'ט");
            menu.MenuFlyoutPresenterStyle = MainWindow.BuildMenuPresenterStyle(dark);
            menu.ShowAt(anchor, new FlyoutShowOptions { Position = new Point(20, 8) });
            try
            {
                MenuFlyoutPresenter? presenter = null;
                Check(await WaitUntilAsync(() =>
                {
                    presenter = VisualTreeHelper.GetOpenPopupsForXamlRoot(anchor.XamlRoot)
                        .Select(p => p.Child).OfType<FrameworkElement>()
                        .SelectMany(c => FindDescendants<MenuFlyoutPresenter>(c).Prepend(c as MenuFlyoutPresenter))
                        .FirstOrDefault(p => p is not null);
                    return presenter is { ActualHeight: > 0 };
                }), "התפריט לא נפתח");
                await WaitIdleAsync(400);

                CheckEqual(dark ? ElementTheme.Dark : ElementTheme.Light, presenter!.ActualTheme, "ערכת הנושא של התפריט");
                CheckEqual(FlowDirection.RightToLeft, presenter.FlowDirection, "כיוון התפריט");
                Check(presenter.CornerRadius.TopLeft > 0, "לתפריט אין פינות מעוגלות");

                List<MenuFlyoutItem> items = FindDescendants<MenuFlyoutItem>(presenter).ToList();
                CheckEqual("זמני היום|הגדרות|התראות|אודות|יציאה", string.Join("|", items.Select(i => i.Text)), "פריטי התפריט");
                Check(items.All(i => i.Icon is FontIcon { Glyph.Length: > 0 }), "לפריט חסר סמליל");

                Snapshot snapshot = await SnapshotFlatAsync(presenter, $"context-menu-{ThemeName(dark)}", BaseBackground(dark));
                Windows.UI.Color surface = DominantColor(snapshot, new Rect(4, 4, snapshot.Width - 8, snapshot.Height - 8));
                double toBlack = Contrast(surface, Microsoft.UI.Colors.Black);
                Check(dark ? toBlack < 2.5 : toBlack > 15, $"משטח התפריט לא בצבע הערכה: {Services.AppTheme.ToHex(surface)}");
                foreach (MenuFlyoutItem item in items)
                {
                    TextBlock label = FindDescendants<TextBlock>(item).First(t => t.Text == item.Text);
                    double ratio = Contrast(Blend(ColorOf(label.Foreground)!.Value, surface), surface);
                    Check(ratio >= 7, $"ניגודיות '{item.Text}': {ratio:0.0}");
                }
            }
            finally
            {
                menu.Hide();
                host.Close();
            }
        }
    }
}
#endif
