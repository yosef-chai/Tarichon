#if DEBUG
using System.Collections;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using HebrewTaskbarWidget.Controls;
using HebrewTaskbarWidget.Interop;
using HebrewTaskbarWidget.Models;
using HebrewTaskbarWidget.Services;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace HebrewTaskbarWidget.SelfTests
{
    /// <summary>חלון ההגדרות האמיתי: טעינה ושמירה של כל ההגדרות, שינויים מחוץ לחלון, הפעלה עם Windows,
    /// חיפוש, ומראה ופריסה בבהיר ובכהה ובכמה גדלים.</summary>
    internal static partial class SelfTestRunner
    {
        private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

        // ערכים "ריקים" שהחלון ממלא בערך המקביל שמוצג בו - שקולים בפועל
        private static readonly Dictionary<string, string> EquivalentFill = new()
        {
            [nameof(AppSettings.FontFamilyName)] = "\"Segoe UI\"",
        };

        private static void RegisterSettingsChecks()
        {
            Add("Settings: שמירה בלי שינוי שומרת כל ברירת מחדל", () => CheckRoundTrip(new AppSettings()));
            Add("Settings: שמירה בלי שינוי שומרת כל ערך מותאם", () => CheckRoundTrip(BuildCustomizedSettings()));
            Add("Settings: שמירה לא דורסת העדפות של לוח הזמנים שהשתנו בזמן שהחלון פתוח", SavesPopupPreferencesChangedMeanwhile);
            Add("Settings: סדר לוח הזמנים חל על לוח פתוח בשמירה", PopupOrderAppliesOnSave);
            Add("Settings: שמירה לא דורסת גרירה של הוידג'ט בזמן שהחלון פתוח", SavesWidgetDraggedMeanwhile);
            Add("Settings: מיקום שנבחר בחלון גובר על גרירה קודמת", PositionChosenInWindowWins);
            Add("Settings: הפעלה עם Windows רושמת את הוידג'ט ולא את כלי ההגדרות", StartWithWindowsRegistersWidget);
            Add("Settings: שמירה מנקה את סימון השינויים ושינוי סדר מסמן אותו", UnsavedIndicatorFollowsChanges);
            Add("Settings: כפתורי החלון משמאל, הניווט והשם מימין, והסגירה שואלת על שינויים", CaptionButtonsOnLeft);
            foreach ((string typed, double expected) in new[] { ("0", 6.0), ("-5", 6), ("NaN", 12), ("abc", 12), ("14,5", 14.5), ("14.5", 14.5), ("5000", 200) })
            {
                Add($"Settings: גודל הגופן תמיד תקין ({typed})", () => FontSizeIsAlwaysValid(typed, expected));
            }

            Add("Settings: קואורדינטות לא תקינות שומרות את הערך הקודם", InvalidCoordinatesKeepPrevious);
            Add("Settings: שמירה לא מעגנת מחדש את השעון הידני אם לא נערך", ManualClockNotReanchored);
            Add("Settings: קווים מפרידים מושבתים עם המתג שלהם", SeparatorsFollowParentToggle);
            Add("Settings: החלפת השעון של Windows מדליקה שעה לועזית וכיבוי מחזיר את השעון", ReplacingClockTurnsOnGregorianTime);
            Add("Settings: כרטיסי השעון של Windows לפי הגרסה", ClockCardsFollowMode);
            Add("Settings: החיפוש מדלג על כרטיסים מוסתרים", SearchSkipsHiddenCards);
            foreach (CommunityMinhag minhag in new[] { CommunityMinhag.Ashkenaz, CommunityMinhag.Sephardi })
            {
                Add($"Settings: כרטיסי מנהג לפי המנהג ({minhag})", () => MinhagCardsFollowMinhag(minhag));
            }

            Add("Settings: שחזור ברירות מחדל מאפס הכל כולל הפעלה עם Windows", RestoreDefaultsResetsEverything);
            Add("Settings: הטקסט בחיפוש מתחיל באותה נקודה כמו טקסט הרמז", SearchTextStartsWithPlaceholder);
            foreach ((string query, int tab) in new[] { ("שבתות מיוחדות", 1), ("השתקה בשבתות", 3), ("עומר", 1), ("נודניק", 3), ("Explorer", 0), ("איפוס", 5) })
            {
                Add($"Settings: חיפוש '{query}' עובר לעמוד {tab}", () => SearchNavigatesToPage(query, tab));
            }

            Add("Settings: עמוד הזמנים מציג את שיטות הלוחות", ZmanimPageShowsLuachMethods);
            foreach (bool dark in BothThemes)
            {
                Add($"Settings: כל העמודים בערכת הנושא ובניגודיות תקינה ({ThemeName(dark)})", () => PagesUseThemeAndReadableText(dark));
            }

            foreach ((double w, double h, NavigationViewDisplayMode mode) in new[]
                     {
                         (480.0, 460.0, NavigationViewDisplayMode.Minimal), (800, 600, NavigationViewDisplayMode.Compact),
                         (1040, 740, NavigationViewDisplayMode.Expanded), (1600, 1000, NavigationViewDisplayMode.Expanded),
                     })
            {
                Add($"Settings: פריסה ב-{w}x{h} בלי גלישה לרוחב", () => LayoutFitsAt(w, h, mode));
            }
        }

        // ===================== עזרים =====================

        private static async Task WithSettingsWindowAsync(Func<SettingsWindow, Task> action, int tab = 0)
        {
            var window = Track(new SettingsWindow(tab));
            window.Activate();
            await WaitIdleAsync(600);
            try
            {
                await action(window);
            }
            finally
            {
                // סגירה בלי שאלת "לשמור שינויים?"
                typeof(SettingsWindow).GetMethod("SetUnsavedChanges", BindingFlags.NonPublic | BindingFlags.Instance)!
                    .Invoke(window, new object[] { false });
                window.Close();
            }
        }

        private static Task WithSettingsWindowAsync(Action<SettingsWindow> action, int tab = 0) =>
            WithSettingsWindowAsync(w =>
            {
                action(w);
                return Task.CompletedTask;
            }, tab);

        /// <summary>הקלדה בשדה מספרי ויציאה ממנו, כמו משתמש (הערך נקבע ביציאה מהשדה).</summary>
        private static async Task TypeAsync(SettingsWindow window, NumberBox box, string text)
        {
            // שדה בתוך חלק סגור נפתח קודם, כמו שמשתמש היה פותח אותו
            foreach (Expander expander in FindDescendants<Expander>(window.Content).Where(e => ContainsLogical(e.Content, box)))
            {
                expander.IsExpanded = true;
            }

            await WaitIdleAsync(300);
            TextBox? input = FindDescendants<TextBox>(box).FirstOrDefault();
            if (input is null)
            {
                var chain = new List<string>();
                for (DependencyObject? n = box; n is not null; n = (n as FrameworkElement)?.Parent ?? Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(n))
                {
                    chain.Add($"{n.GetType().Name}:{(n as FrameworkElement)?.Name}:{(n as UIElement)?.Visibility}");
                }

                Check(false, $"אין תיבת טקסט ב-{box.Name}: loaded={box.IsLoaded} w={box.ActualWidth} {string.Join(" > ", chain.Take(12))}");
            }

            Check(input!.Focus(FocusState.Keyboard), "אין פוקוס לשדה");
            input.Text = text;
            await WaitIdleAsync(50);
            window.ApplyButton.Focus(FocusState.Keyboard);
            await WaitIdleAsync(100);
        }

        /// <summary>האם target נמצא בתוכן (גם כשהתוכן עוד לא בעץ החזותי, כמו בחלק סגור).</summary>
        private static bool ContainsLogical(object? root, DependencyObject target) => root switch
        {
            _ when ReferenceEquals(root, target) => true,
            Panel p => p.Children.Any(c => ContainsLogical(c, target)),
            Border b => ContainsLogical(b.Child, target),
            ContentControl c => ContainsLogical(c.Content, target) || (c is SettingsCard card && ContainsLogical(card.Details, target)),
            _ => false,
        };

        private static async Task ApplyAsync(SettingsWindow window)
        {
            Click(window.ApplyButton);
            await WaitIdleAsync(100);
        }

        // ===================== שמירה וטעינה =====================

        private static async Task CheckRoundTrip(AppSettings original)
        {
            StartupService.SetEnabled(original.StartWithWindows);
            SettingsService.Save(original);
            JsonObject expected = ToJson(original);

            await WithSettingsWindowAsync(ApplyAsync);

            AppSettings saved = SettingsService.Current;
            JsonObject actual = ToJson(saved);
            List<string> differences = expected
                .Where(p => p.Key is not nameof(AppSettings.ZmanNotificationRules) and not nameof(AppSettings.NotificationVoiceKitFolderName))
                .Where(p => !JsonNode.DeepEquals(p.Value, actual[p.Key]))
                .Where(p => !(EquivalentFill.TryGetValue(p.Key, out string? fill) && p.Value is null && actual[p.Key]?.ToJsonString() == fill))
                .Select(p => $"{p.Key}: {p.Value?.ToJsonString()} → {actual[p.Key]?.ToJsonString()}")
                .ToList();
            Check(differences.Count == 0, "שמירה בלי שינוי שינתה ערכים: " + string.Join(" | ", differences));

            // כללי ההתראה: החלון משלים כלל כבוי לכל זמן שאין לו כלל, אבל כל כלל קיים נשמר כמו שהוא
            foreach (ZmanNotificationRule rule in original.ZmanNotificationRules)
            {
                List<ZmanNotificationRule> matches = saved.ZmanNotificationRules.Where(r => r.ZmanName == rule.ZmanName).ToList();
                CheckEqual(1, matches.Count, $"כללים עבור {rule.ZmanName}");
                CheckEqual(JsonSerializer.Serialize(rule, Json), JsonSerializer.Serialize(matches[0], Json), $"כלל {rule.ZmanName}");
            }

            Check(saved.ZmanNotificationRules.Where(r => original.ZmanNotificationRules.All(o => o.ZmanName != r.ZmanName)).All(r => !r.Enabled),
                "כלל שהושלם לא כבוי");

            // חבילת הקול: אם לא נבחרה, נבחרת הראשונה שמותקנת
            if (original.NotificationVoiceKitFolderName is not null)
            {
                CheckEqual(original.NotificationVoiceKitFolderName, saved.NotificationVoiceKitFolderName, "חבילת הקול");
            }
        }

        private static JsonObject ToJson(AppSettings settings) => JsonNode.Parse(JsonSerializer.Serialize(settings, Json))!.AsObject();

        private static Task SavesPopupPreferencesChangedMeanwhile()
        {
            SettingsService.Save(new AppSettings { ZmanimPopupZmanimExpanded = true, ZmanimPopupCalendarMode = CalendarDisplayMode.Both });
            return WithSettingsWindowAsync(async window =>
            {
                // הכפתורים בלוח הזמנים שומרים ישר להגדרות, בזמן שחלון ההגדרות פתוח
                AppSettings live = SettingsService.Current;
                live.ZmanimPopupZmanimExpanded = false;
                live.ZmanimPopupCalendarMode = CalendarDisplayMode.Hebrew;
                SettingsService.Save(live);

                await ApplyAsync(window);
                Check(!SettingsService.Current.ZmanimPopupZmanimExpanded, "ZmanimPopupZmanimExpanded נדרס");
                CheckEqual(CalendarDisplayMode.Hebrew, SettingsService.Current.ZmanimPopupCalendarMode, "ZmanimPopupCalendarMode");
            });
        }

        private static Task PopupOrderAppliesOnSave()
        {
            SettingsService.Save(new AppSettings());
            return WithSettingsWindowAsync(async window =>
            {
                var popup = Track(new ZmanimPopup());
                popup.Show();
                Check(await WaitUntilAsync(() => popup.Surface.ActualHeight > 0), "הלוח לא נטען");
                CheckEqual(1, Grid.GetRow(popup.ZmanimHost), "זמני היום למעלה לפני השינוי");

                window.ZmanimPopupOrderComboBox.SelectedIndex = 1;
                await ApplyAsync(window);
                Check(SettingsService.Current.ZmanimPopupCalendarOnTop, "הבחירה לא נשמרה");
                Check(await WaitUntilAsync(() => Grid.GetRow(popup.CalendarHost) == 0), "לוח השנה לא עלה בלוח הפתוח");

                CheckEqual(CalendarSystem.Hebrew, popup.HebrewDatePicker.Mode, "העברי שולט כברירת מחדל");
                window.BothModeLeadComboBox.SelectedIndex = 1;
                await ApplyAsync(window);
                Check(!SettingsService.Current.ZmanimPopupHebrewCalendarLeads, "הלוח השולט לא נשמר");
                Check(await WaitUntilAsync(() => popup.HebrewDatePicker.Mode == CalendarSystem.Gregorian), "הלוח הפתוח לא עבר ללועזי");
                popup.Close();
            });
        }

        private static Task SavesWidgetDraggedMeanwhile() => WithSettingsWindowAsync(async window =>
        {
            AppSettings live = SettingsService.Current;
            live.PositionMode = WidgetPositionMode.FreeDrag;
            live.FreeDragLeft = 700;
            live.FreeDragTop = 1000;
            SettingsService.Save(live);

            await ApplyAsync(window);
            CheckEqual(WidgetPositionMode.FreeDrag, SettingsService.Current.PositionMode, "מצב מיקום");
            CheckEqual(700.0, SettingsService.Current.FreeDragLeft, "FreeDragLeft");
            CheckEqual(1000.0, SettingsService.Current.FreeDragTop, "FreeDragTop");
        });

        private static Task PositionChosenInWindowWins()
        {
            SettingsService.Save(new AppSettings { PositionMode = WidgetPositionMode.FreeDrag, FreeDragLeft = 700, FreeDragTop = 1000 });
            return WithSettingsWindowAsync(async window =>
            {
                window.PositionChevronRadio.IsChecked = true;
                await ApplyAsync(window);
                CheckEqual(WidgetPositionMode.ChevronAttached, SettingsService.Current.PositionMode, "מצב מיקום");
            });
        }

        private static async Task StartWithWindowsRegistersWidget()
        {
            await WithSettingsWindowAsync(async window =>
            {
                Check(!window.StartWithWindowsCheckBox.IsOn, "ההפעלה עם Windows מסומנת בהתחלה");
                window.StartWithWindowsCheckBox.IsOn = true;
                await ApplyAsync(window);
            });

            Check(StartupService.IsEnabled(), "ההפעלה עם Windows לא נרשמה");
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\TarichonTests\Run"))
            {
                string value = (string)key!.GetValue("HebrewTaskbarWidget")!;
                Check(value.Contains("HebrewTaskbarWidget.exe\"", StringComparison.Ordinal), "נרשם קובץ אחר: " + value);
                Check(!value.Contains("HebrewTaskbarWidgetSettings", StringComparison.Ordinal), "נרשם כלי ההגדרות: " + value);
                Check(value.EndsWith(StartupService.AutoStartArgument, StringComparison.Ordinal), "חסר הארגומנט: " + value);
            }

            await WithSettingsWindowAsync(async window =>
            {
                Check(window.StartWithWindowsCheckBox.IsOn, "ההפעלה עם Windows לא מסומנת אחרי הרישום");
                window.StartWithWindowsCheckBox.IsOn = false;
                await ApplyAsync(window);
            });

            Check(!StartupService.IsEnabled(), "ההפעלה עם Windows לא בוטלה");
        }

        private static Task CaptionButtonsOnLeft() => WithSettingsWindowAsync(async window =>
        {
            var root = (FrameworkElement)window.Content;
            T Find<T>(string name) where T : FrameworkElement => (T)root.FindName(name);
            double Left(string name) => Find<FrameworkElement>(name).TransformToVisual(null)
                .TransformBounds(new Rect(0, 0, Find<FrameworkElement>(name).ActualWidth, Find<FrameworkElement>(name).ActualHeight)).Left;

            string[] leftToRight = { "CloseButton", "MaximizeButton", "MinimizeButton", "TitleBarDragArea", "SettingsSearchBox", "TitleBarText", "PaneToggleButton" };
            double[] lefts = leftToRight.Select(Left).ToArray();
            Check(Math.Abs(lefts[0]) < 1 && lefts.SequenceEqual(lefts.Order()), $"סדר שורת הכותרת: {string.Join(", ", lefts)}");
            long exStyle = NativeMethods.GetWindowLongPtr(WindowHelper.GetHwnd(window), NativeMethods.GWL_EXSTYLE).ToInt64();
            Check((exStyle & NativeMethods.WS_EX_LAYOUTRTL) == 0, "WS_EX_LAYOUTRTL משקף את הטקסט");

            var presenter = (OverlappedPresenter)window.AppWindow.Presenter;
            Click(Find<Button>("MaximizeButton"));
            Check(await WaitUntilAsync(() => presenter.State == OverlappedPresenterState.Maximized), "החלון לא הוגדל");
            Click(Find<Button>("MaximizeButton"));
            Check(await WaitUntilAsync(() => presenter.State == OverlappedPresenterState.Restored), "החלון לא שוחזר");

            typeof(SettingsWindow).GetMethod("SetUnsavedChanges", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(window, new object[] { true });
            Click(Find<Button>("CloseButton"));
            IntPtr prompt = IntPtr.Zero;
            Check(await WaitUntilAsync(() => (prompt = FindWindowW(null, "שינויים שלא נשמרו")) != IntPtr.Zero), "הסגירה לא שאלה על השינויים");
            PostMessageW(prompt, 0x0010, IntPtr.Zero, IntPtr.Zero); // WM_CLOSE = ביטול
            Check(await WaitUntilAsync(() => FindWindowW(null, "שינויים שלא נשמרו") == IntPtr.Zero), "השאלה לא נסגרה");
            CheckEqual(Visibility.Visible, window.UnsavedChangesIndicator.Visibility, "ביטול משאיר את החלון והשינויים");
        });

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowW(string? className, string title);

        [DllImport("user32.dll")]
        private static extern bool PostMessageW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

        private static Task UnsavedIndicatorFollowsChanges()
        {
            // סדר הפריטים פעיל רק כשהתצוגה על שולחן העבודה מופעלת
            SettingsService.Save(new AppSettings { OverlayEnabled = true });
            return WithSettingsWindowAsync(UnsavedIndicatorFollowsChangesAsync, SettingsWindow.DesktopTabIndex);
        }

        private static async Task UnsavedIndicatorFollowsChangesAsync(SettingsWindow window)
        {
            CheckEqual(Visibility.Collapsed, window.UnsavedChangesIndicator.Visibility, "סימון שינויים בפתיחה");

            // שינוי סדר הפריטים בשולחן העבודה נעשה בכפתורים ולא בפקד קלט - גם הוא שינוי
            List<string> before = SettingsService.Current.OverlayItemOrder.ToList();
            List<Button> arrows = window.OverlayShowOrderPanel.Children.OfType<Panel>().SelectMany(p => p.Children.OfType<Button>()).ToList();
            Button? down = arrows.FirstOrDefault(b => (Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(b) ?? "").EndsWith("למטה", StringComparison.Ordinal) && b.IsEnabled);
            Check(down is not null, $"אין כפתור ▼ פעיל ({window.OverlayShowOrderPanel.Children.Count} שורות, {arrows.Count} כפתורים: {string.Join(",", arrows.Select(b => $"{b.Content}/{b.IsEnabled}"))})");
            Click(down!);
            await WaitIdleAsync();
            CheckEqual(Visibility.Visible, window.UnsavedChangesIndicator.Visibility, "סימון שינויים אחרי שינוי סדר");

            await ApplyAsync(window);
            CheckEqual(Visibility.Collapsed, window.UnsavedChangesIndicator.Visibility, "סימון שינויים אחרי שמירה");
            Check(!before.SequenceEqual(SettingsService.Current.OverlayItemOrder), "הסדר לא נשמר");
            Check(before.Order().SequenceEqual(SettingsService.Current.OverlayItemOrder.Order()), "פריטים אבדו בשינוי הסדר");
        }

        /// <summary>מה שהמשתמש מקליד בשדה המספרי, כולל פסיק עשרוני וטקסט לא תקין.</summary>
        private static Task FontSizeIsAlwaysValid(string typed, double expected)
        {
            SettingsService.Save(new AppSettings { UseCustomFont = true });
            return WithSettingsWindowAsync(async window =>
            {
                await TypeAsync(window, window.FontSizeTextBox, typed);
                await ApplyAsync(window);
                CheckEqual(expected, SettingsService.Current.FontSize, $"גודל הגופן אחרי '{typed}'");
            });
        }

        private static Task InvalidCoordinatesKeepPrevious()
        {
            SettingsService.Save(new AppSettings { LocationName = "מיקום מותאם אישית", Latitude = 40.71, Longitude = -74.0 });
            return WithSettingsWindowAsync(async window =>
            {
                await TypeAsync(window, window.LatitudeTextBox, "צפון");
                await TypeAsync(window, window.LongitudeTextBox, "-73,9");
                await ApplyAsync(window);
                CheckEqual(40.71, SettingsService.Current.Latitude, "קו רוחב");
                CheckEqual(-73.9, SettingsService.Current.Longitude, "קו אורך");
            }, SettingsWindow.ZmanimTabIndex);
        }

        /// <summary>שמירה של הגדרה אחרת לא מזיזה את השעון הידני אחורה לשעה שבה נפתח החלון.</summary>
        private static Task ManualClockNotReanchored()
        {
            long baseTicks = new DateTime(2026, 4, 1, 12, 0, 0).Ticks;
            long setAt = DateTime.UtcNow.AddHours(-3).Ticks;
            SettingsService.Save(new AppSettings { UseManualDateTime = true, ManualDateTimeBaseTicks = baseTicks, ManualDateTimeSetAtUtcTicks = setAt });

            return WithSettingsWindowAsync(async window =>
            {
                window.ShowSecondsCheckBox.IsOn = true;
                await ApplyAsync(window);
                CheckEqual(baseTicks, SettingsService.Current.ManualDateTimeBaseTicks, "בסיס השעון הידני");
                CheckEqual(setAt, SettingsService.Current.ManualDateTimeSetAtUtcTicks, "זמן הקביעה");

                window.ManualTimeTextBox.Text = "08:30";
                await ApplyAsync(window);
                CheckEqual(new TimeSpan(8, 30, 0), new DateTime(SettingsService.Current.ManualDateTimeBaseTicks).TimeOfDay, "השעה שנקבעה");
            });
        }

        private static Task SeparatorsFollowParentToggle()
        {
            SettingsService.Save(new AppSettings { ShowGregorianClock = false, ShowHolidayPanel = true });
            return WithSettingsWindowAsync(window =>
            {
                Check(!window.ShowGregorianSeparatorCheckBox.IsEnabled, "קו מפריד לועזי פעיל כשהשעון כבוי");
                Check(window.ShowHolidaySeparatorCheckBox.IsEnabled, "קו מפריד למועד מושבת כשהמועדים מוצגים");
            });
        }

        private static Task ReplacingClockTurnsOnGregorianTime()
        {
            SettingsService.Save(new AppSettings { ShowGregorianClock = false });
            return WithSettingsWindowAsync(async window =>
            {
                window.HideWindowsClockCheckBox.IsOn = true;
                await WaitIdleAsync();
                Check(window.ShowGregorianClockCheckBox.IsOn, "השעה הלועזית נשארה כבויה");
                Check(window.ShowSecondsCheckBox.IsOn, "השניות לא הודלקו");
                await ApplyAsync(window);
                Check(SettingsService.Current.HideWindowsClock && SettingsService.Current.ShowGregorianClock, "לא נשמר");
                Check(WindowsClockVisibilityService.HideNative(), "ההסתרה מול מפתח הבדיקות נכשלה");

                // כיבוי ושמירה מחזירים את השעון גם כשאין וידג'ט רץ
                window.HideWindowsClockCheckBox.IsOn = false;
                await ApplyAsync(window);
                using Microsoft.Win32.RegistryKey? key =
                    Microsoft.Win32.Registry.CurrentUser.OpenSubKey(WindowsClockVisibilityService.KeyPathOverride + @"\Advanced");
                Check(key?.GetValue("ShowSystrayDateTimeValueName") is null, "השעון לא הוחזר");
            });
        }

        private static Task ClockCardsFollowMode() => WithSettingsWindowAsync(window =>
        {
            window.AdaptClockCards(WindowsClockMode.Unsupported);
            Check(!window.HideWindowsClockCheckBox.IsEnabled, "המתג פעיל בגרסה שלא תומכת");
            Check(window.HideWindowsClockCard.Details is null, "צמצום הרווח מוצג ב-Windows 11");
            CheckEqual(Visibility.Collapsed, window.LaunchExplorerCard.Visibility, "כרטיס ההפעלה מחדש של Explorer");
        });

        // ===================== חיפוש =====================

        private static Task SearchSkipsHiddenCards()
        {
            var settings = new AppSettings();
            settings.Holidays.Minhag = CommunityMinhag.Sephardi;
            SettingsService.Save(settings);

            return WithSettingsWindowAsync(async window =>
            {
                window.SettingsSearchBox.Text = "כיפור קטן";
                Check(await WaitUntilAsync(() => window.SettingsSearchBox.ItemsSource is not null), "החיפוש לא רץ");
                CheckEqual(0, window.SearchResults.Count, "תוצאות ליום כיפור קטן במנהג עדות המזרח");
                Check(window.SettingsSearchBox.ItemsSource is IEnumerable, $"אין רשימת הצעות (טקסט '{window.SettingsSearchBox.Text}')");
                var shown = ((IEnumerable)window.SettingsSearchBox.ItemsSource).Cast<SettingsSearchEntry>().ToList();
                Check(shown.Count == 1 && !shown[0].HasPage, "לא מוצגת שורת \"לא נמצא\"");
            });
        }

        private static Task SearchNavigatesToPage(string query, int expectedTab) => WithSettingsWindowAsync(async window =>
        {
            window.SettingsSearchBox.Text = query;
            Check(await WaitUntilAsync(() => window.SearchResults.Count > 0), $"לא נמצאו תוצאות ל-{query}");

            // Enter בלי בחירה
            window.SubmitSearch();
            await WaitIdleAsync();
            CheckEqual(expectedTab, window.SelectedTabIndex, "העמוד אחרי החיפוש");
            CheckEqual(string.Empty, window.SettingsSearchBox.Text, "שדה החיפוש אחרי המעבר");
        });

        /// <summary>הטקסט המוקלד מתחיל בקצה (מימין, ב-RTL) באותה נקודה כמו טקסט הרמז, ליד הריפוד.
        /// נמדד בפיקסלים: העמודה הימנית ביותר שיש בה דיו, בלי הטקסט ועם הטקסט.</summary>
        private static Task SearchTextStartsWithPlaceholder() => WithSettingsWindowAsync(async window =>
        {
            AutoSuggestBox box = window.SettingsSearchBox;
            int placeholderEdge = InkRightEdge(await SnapshotAsync(box, "search-placeholder", BaseBackground(false)));
            box.Text = "שבת";
            await WaitIdleAsync();
            Snapshot typed = await SnapshotAsync(box, "search-typed", BaseBackground(false));
            int textEdge = InkRightEdge(typed);
            double scale = typed.Width / box.ActualWidth;
            Check(Math.Abs(textEdge - placeholderEdge) <= 3 * scale, $"הטקסט מתחיל ב-{textEdge}, הרמז ב-{placeholderEdge} (פיקסלים)");
            double fromEdge = (typed.Width - 1 - textEdge) / scale;
            Check(fromEdge is > 4 and < 20, $"הטקסט מתחיל {fromEdge:0} יחידות מהקצה");
            box.Text = string.Empty;
        });

        /// <summary>העמודה הימנית ביותר (בלי המסגרת) שבה פיקסל שונה בבירור מהרקע של אותה שורה.</summary>
        private static int InkRightEdge(Snapshot s)
        {
            int best = -1;
            for (int y = s.Height / 4; y < s.Height * 3 / 4; y++)
            {
                Windows.UI.Color bg = s.PixelAt(s.Width - 6, y);
                for (int x = s.Width - 7; x > best; x--)
                {
                    Windows.UI.Color c = s.PixelAt(x, y);
                    if (Math.Abs(c.R - bg.R) + Math.Abs(c.G - bg.G) + Math.Abs(c.B - bg.B) > 120)
                    {
                        best = x;
                        break;
                    }
                }
            }

            Check(best > 0, "לא נמצא טקסט בצילום");
            return best;
        }

        private static Task MinhagCardsFollowMinhag(CommunityMinhag minhag)
        {
            var settings = new AppSettings();
            settings.Holidays.Minhag = minhag;
            SettingsService.Save(settings);

            return WithSettingsWindowAsync(window =>
            {
                bool ashkenaz = minhag == CommunityMinhag.Ashkenaz;
                CheckEqual(ashkenaz ? Visibility.Visible : Visibility.Collapsed, window.YomKippurKatanCard.Visibility, "יום כיפור קטן");
                CheckEqual(ashkenaz ? Visibility.Visible : Visibility.Collapsed, window.BehabCard.Visibility, "בה\"ב");
                CheckEqual(ashkenaz ? Visibility.Visible : Visibility.Collapsed, window.SelichotCard.Visibility, "ליל סליחות");
                CheckEqual(!ashkenaz, window.MinhagCard.Description!.Contains("מימונה"), "תיאור המנהג");
            }, SettingsWindow.CalendarTabIndex);
        }

        private static async Task RestoreDefaultsResetsEverything()
        {
            StartupService.SetEnabled(false);
            SettingsService.Save(BuildCustomizedSettings());

            await WithSettingsWindowAsync(async window =>
            {
                window.ResetControlsToDefaults();
                CheckEqual(Visibility.Visible, window.UnsavedChangesIndicator.Visibility, "סימון שינויים אחרי איפוס");
                await ApplyAsync(window);
            });

            AppSettings defaults = new();
            AppSettings saved = SettingsService.Current;
            CheckEqual(defaults.FontSize, saved.FontSize, "גודל גופן");
            CheckEqual(defaults.LocationName, saved.LocationName, "מיקום");
            CheckEqual(defaults.NotificationsEnabled, saved.NotificationsEnabled, "התראות");
            CheckEqual(defaults.Holidays.Minhag, saved.Holidays.Minhag, "מנהג");
            Check(StartupService.IsEnabled(), "ההפעלה עם Windows לא חזרה לברירת המחדל");
        }

        private const string Disclaimer = "הזמנים משוערים לפי חישוב אסטרונומי, אין לסמוך על הזמנים להלכה למעשה.";

        private static Task ZmanimPageShowsLuachMethods()
        {
            SettingsService.Save(new AppSettings { DefaultZmanCalculationMethod = ZmanCalculationMethod.OrHaChaim });
            return WithSettingsWindowAsync(async window =>
            {
                await SnapshotAsync(window.Content, "settings-zmanim", BaseBackground(false));
                CheckEqual(ZmanimMethods.All.Count, window.ZmanCalculationMethodComboBox.Items.Count, "שיטות בבחירה");
                CheckEqual(ZmanimMethods.Description(ZmanCalculationMethod.OrHaChaim), window.ZmanCalculationMethodCard.Description, "תיאור השיטה");
                Check(window.RoundZmanimLechumraCheckBox.IsOn, "עיגול לחומרה כבוי");
                Check(FindDescendants<InfoBar>(window.Content).Any(i => i.Message == Disclaimer && i.IsOpen), "אין הסתייגות על דיוק הזמנים בעמוד הזמנים");
            }, SettingsWindow.ZmanimTabIndex);
        }

        // ===================== מראה ופריסה =====================

        /// <summary>כל עמוד: ערכת הנושא הנכונה, כרטיסים בצבע של הערכה וטקסט קריא, וצילום לבדיקה חזותית.</summary>
        private static Task PagesUseThemeAndReadableText(bool dark)
        {
            return WithSettingsWindowAsync(async window =>
            {
                AppTheme.Apply(window, dark);
                await WaitIdleAsync(200);
                var root = (FrameworkElement)window.Content;
                CheckEqual(dark ? ElementTheme.Dark : ElementTheme.Light, root.ActualTheme, "ערכת הנושא של החלון");
                for (int tab = 0; tab <= SettingsWindow.AboutTabIndex; tab++)
                {
                    window.SelectTab(tab);
                    await WaitIdleAsync(250);
                    Snapshot snapshot = await SnapshotAsync(root, $"settings-{tab}-{ThemeName(dark)}", BaseBackground(dark));
                    CheckTextContrast(root, dark, $"עמוד {tab}");

                    // כרטיס ראשון בעמוד: בהיר בבהיר, כהה בכהה
                    SettingsCard? card = FindDescendants<SettingsCard>(root).FirstOrDefault(c => c.ActualWidth > 0 && c.Visibility == Visibility.Visible);
                    if (card is not null)
                    {
                        Rect r = BoundsIn(card, root);
                        double scale = snapshot.Width / root.ActualWidth;
                        Windows.UI.Color bg = DominantColor(snapshot, new Rect(r.X * scale + 8, r.Y * scale + 4, Math.Max(8, r.Width * scale - 16), 8));
                        double luminanceToBlack = Contrast(bg, Microsoft.UI.Colors.Black);
                        Check(dark ? luminanceToBlack < 3 : luminanceToBlack > 12, $"צבע הכרטיס בעמוד {tab}: {AppTheme.ToHex(bg)}");
                    }
                }
            });
        }

        /// <summary>
        /// בכל גודל חלון: מצב הניווט הצפוי, ואף רכיב גלוי בעמוד לא חורג מרוחב עמודת התוכן (בלי גלילה לרוחב).
        /// </summary>
        private static Task LayoutFitsAt(double width, double height, NavigationViewDisplayMode expectedMode) => WithSettingsWindowAsync(async window =>
        {
            // מסך קטן מהגודל המבוקש: עד גבול אזור העבודה
            double scale = WindowHelper.GetScale(window);
            Windows.Graphics.RectInt32 area = WindowHelper.GetWorkArea(window);
            width = Math.Min(width, Math.Floor(area.Width / scale) - 20);
            height = Math.Min(height, Math.Floor(area.Height / scale) - 60);
            WindowHelper.ResizeClientDip(window, width, height);
            await WaitIdleAsync(400);
            var root = (FrameworkElement)window.Content;
            CheckEqual(width, Math.Round(root.ActualWidth), $"רוחב התוכן (קנה מידה {scale})");
            NavigationView nav = window.NavView;
            CheckEqual(expectedMode, nav.DisplayMode, "מצב הניווט");
            if (expectedMode == NavigationViewDisplayMode.Expanded)
            {
                Check(nav.IsPaneOpen, "בחלון רחב הניווט סגור (רק סמלילים)");
            }

            // שורת הכותרת: תיבת החיפוש לא נחתכת
            Rect search = BoundsIn(window.SettingsSearchBox, root);
            Check(Math.Abs(search.Left + search.Right - width) <= 2, $"תיבת החיפוש לא במרכז: {search}");
            foreach (FrameworkElement part in FindDescendants<FrameworkElement>(root).Where(e => e.Name is "CaptionButtons" or "PaneToggleButton" or "TitleBarText" && e.Visibility == Visibility.Visible))
            {
                Rect r = BoundsIn(part, root);
                Check(r.Right <= search.Left || r.Left >= search.Right, $"תיבת החיפוש מכסה את {part.Name}: {search} {r}");
            }

            var problems = new List<string>();
            for (int tab = 0; tab <= SettingsWindow.AboutTabIndex; tab++)
            {
                window.SelectTab(tab);
                await WaitIdleAsync(700); // אחרי אנימציית המעבר בין עמודים
                ScrollViewer page = FindDescendants<ScrollViewer>(root).First(s => s.Name.EndsWith("TabScrollViewer", StringComparison.Ordinal) && s.Visibility == Visibility.Visible);
                var stackPanel = (FrameworkElement)page.Content;
                Rect sb = BoundsIn(stackPanel, page);
                if (Math.Abs(sb.Left - (page.ViewportWidth - sb.Right)) > 2)
                {
                    problems.Add($"עמוד {tab}: עמודת התוכן לא ממורכזת ({sb.Left:0}..{sb.Right:0} מתוך {page.ViewportWidth:0}, היסט {page.HorizontalOffset:0}, רוחב {page.ActualWidth:0})");
                }

                if (page.ExtentWidth > page.ViewportWidth + 1)
                {
                    problems.Add($"עמוד {tab}: גלילה לרוחב ({page.ExtentWidth:0} > {page.ViewportWidth:0})");
                }

                // פקד בכרטיס: לא חורג מהכרטיס (חיתוך בתוך החלון)
                foreach (SettingsCard card in FindDescendants<SettingsCard>(page).Where(c => c.ActualWidth > 0 && IsShown(c, page)))
                {
                    foreach (FrameworkElement e in FindDescendants<Control>(card).Where(e => e.ActualWidth > 0 && IsShown(e, page)))
                    {
                        Rect r = BoundsIn(e, card);
                        if (r.Left < -1 || r.Right > card.ActualWidth + 1 || r.Bottom > card.ActualHeight + 1)
                        {
                            problems.Add($"עמוד {tab}: '{Describe(e)}' נחתך בכרטיס '{card.Header}' {r}");
                        }
                    }
                }

                if (tab == SettingsWindow.ZmanimTabIndex)
                {
                    double labelRows = window.CoordinatesGrid.Children.Cast<FrameworkElement>().Select(f => Math.Round(BoundsIn(f, page).Top)).Distinct().Count();
                    CheckEqual(1.0, labelRows, $"שורות של שדות הקואורדינטות ({window.CoordinatesGrid.ActualWidth:0})");
                }

                foreach (FrameworkElement e in FindDescendants<FrameworkElement>(page).Where(e => e is Control or TextBlock && e.ActualWidth > 0))
                {
                    if (!IsShown(e, page))
                    {
                        continue;
                    }

                    Rect r = BoundsIn(e, page);
                    if (r.Left < -1 || r.Right > page.ViewportWidth + 1)
                    {
                        problems.Add($"עמוד {tab}: {e.GetType().Name} '{Describe(e)}' {r.Left:0}..{r.Right:0} מתוך {page.ViewportWidth:0}");
                    }
                }

                await SnapshotAsync(root, $"settings-layout-{width}x{height}-{tab}", BaseBackground(false));
            }

            Check(problems.Count == 0, string.Join("; ", problems.Distinct().Take(10)));
        });

        /// <summary>גלוי, ולא בתוך גלילה פנימית (שם חריגה לרוחב נגללת ולא נחתכת).</summary>
        private static bool IsShown(FrameworkElement element, FrameworkElement root)
        {
            for (DependencyObject? node = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(element); node is not null && node != root; node = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(node))
            {
                if (node is UIElement { Visibility: Visibility.Collapsed } or UIElement { Opacity: 0 } or ScrollViewer)
                {
                    return false;
                }
            }

            return true;
        }

        private static string Describe(FrameworkElement e) => e switch
        {
            TextBlock t => Shorten(t.Text),
            ContentControl { Content: string s } => Shorten(s),
            _ => e.Name,
        };

        private static AppSettings BuildCustomizedSettings()
        {
            var s = new AppSettings
            {
                ShowWidget = false,
                PositionMode = WidgetPositionMode.CustomEdgeOffset,
                CustomOffsetSide = WidgetAttachSide.Right,
                CustomOffsetPixels = 321,
                LockWidgetPosition = true,
                LockOverlayPosition = true,
                ZmanimPopupAlignment = ZmanimPopupAlignment.LeftEdge,
                ZmanimPopupCalendarOnTop = true,
                ZmanimPopupHebrewCalendarLeads = false,
                UseCustomFont = true,
                FontFamilyName = "Arial",
                FontSize = 14.5,
                UseCustomTextColor = true,
                CustomTextColorHex = "#FFCC00",
                StartWithWindows = false,
                CheckForUpdates = false,
                LastUpdateCheckUtc = new DateTime(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc),
                LastKnownExplorerStartTimeUtc = new DateTime(2026, 10, 4, 7, 30, 0, DateTimeKind.Utc),
                ExplorerAutoLaunchMode = ExplorerAutoLaunchMode.Never,
                ShowGregorianClock = true,
                GregorianClockSide = WidgetAttachSide.Right,
                ShowGregorianSeparator = false,
                GregorianDateFormat = "yyyy-MM-dd",
                ShowHolidayPanel = true,
                HolidayPanelSide = HolidayPanelPosition.FarLeft,
                ShowHolidaySeparator = false,
                UseCustomBackgroundColor = true,
                WidgetBackgroundColorHex = "#334455",
                WidgetBackgroundOpacity = 0.8,
                UseWidgetBorder = true,
                WidgetBorderColorHex = "#00FF00",
                WidgetBorderThickness = 2,
                LocationName = "חיפה",
                Latitude = 32.794,
                Longitude = 34.9896,
                ElevationMeters = 100,
                CandleLightingMinutesBeforeSunset = 30,
                TzeitHakochavimMinutesAfterSunset = 20,
                DefaultZmanCalculationMethod = ZmanCalculationMethod.ItimLeBina,
                CandleLightingByLuach = false,
                RoundZmanimLechumra = false,
                HebrewDayChangeMode = HebrewDayChangeMode.AtSunset,
                Use12HourFormat = true,
                ShowSecondsInTime = true,
                NotificationsEnabled = true,
                DisableNotificationsOnShabbatAndChagim = false,
                NotificationShowPopup = true,
                NotificationToastDurationSeconds = 25,
                SnoozeDurationMinutes = 7,
                NotificationToastPositionMode = ToastPositionMode.Custom,
                NotificationToastCustomX = 333,
                NotificationToastCustomY = 444,
                NotificationPlaySound = true,
                NotificationSoundSource = NotificationSoundSourceMode.Fixed,
                ZmanimPopupZmanimExpanded = false,
                ZmanimPopupCalendarMode = CalendarDisplayMode.Gregorian,
                OverlayEnabled = true,
                OverlayShowTime = false,
                OverlayShowHoliday = false,
                OverlayPositionMode = OverlayPosition.Custom,
                OverlayCustomX = 55,
                OverlayCustomY = 66,
                OverlayFontFamilyName = "Tahoma",
                OverlayFontSize = 30,
                OverlayTextColorHex = "#ABCDEF",
                OverlayAlwaysOnTop = true,
                OverlayTimeStyle = new OverlayItemStyle { UseCustomStyle = true, FontFamilyName = "Consolas", FontSize = 40, ColorHex = "#FF0000" },
            };

            s.Holidays.Region = HolidayRegionMode.Diaspora;
            s.Holidays.Purim = PurimObservanceMode.Walled;
            s.Holidays.Minhag = CommunityMinhag.Sephardi;
            s.Holidays.ShowFasts = false;
            s.Holidays.ShowOmer = true;
            s.Holidays.ShowShabbatMevarchim = true;
            s.Holidays.ShowIsruChag = true;
            s.Holidays.ShowLeilSelichot = true;
            s.Holidays.ShowDayNumbers = false;
            s.Holidays.WidgetPrimaryOnly = false;

            s.VisibleZmanNames = new List<string> { ZmanimCalendar.NameTzeitHakochavim };
            s.ZmanCustomizations.Add(new ZmanCustomization { BaseZmanName = ZmanimCalendar.NameTzeitHakochavim, CustomName = "צאת", MethodOverride = ZmanCalculationMethod.OrHaChaim });
            s.ZmanNotificationRules[0].Enabled = true;
            s.ZmanNotificationRules[0].MinutesBefore = 75;
            s.OverlayItemOrder.Reverse();
            s.AdvancedNotificationRules.Add(new AdvancedNotificationRule
            {
                ZmanName = ZmanimCalendar.NameTzeitHakochavim,
                MinutesBefore = 40,
                ShowPopup = true,
                ToastDurationSeconds = 9,
                PlaySound = true,
                SoundSource = NotificationSoundSourceMode.Fixed,
                FixedSoundName = "Asterisk",
            });

            return s;
        }
    }
}
#endif
