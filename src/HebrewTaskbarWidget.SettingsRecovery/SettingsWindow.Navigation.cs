using System.Text;
using HebrewTaskbarWidget.Controls;
using HebrewTaskbarWidget.Interop;
using HebrewTaskbarWidget.Models;
using HebrewTaskbarWidget.Services;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Graphics;
using Windows.UI;
using Windows.UI.Text;

namespace HebrewTaskbarWidget
{
    /// <summary>פריט בתוצאות החיפוש: כרטיס או חלק נפתח בעמוד (Target ריק = העמוד עצמו).</summary>
    public sealed record SettingsSearchEntry(FrameworkElement? Target, int PageIndex, string Title, string PageName, string SearchText)
    {
        public bool HasPage => PageIndex >= 0;
    }

    /// <summary>חלון ההגדרות: חלון ושורת כותרת, ניווט וחיפוש, שינויים שלא נשמרו, ועמוד "לוח עברי ומועדים".</summary>
    public sealed partial class SettingsWindow
    {
        private static readonly string[] HebrewDayNames = { "ראשון", "שני", "שלישי", "רביעי", "חמישי", "שישי", "שבת" };

        // גודל התחלתי ומינימלי ביחידות XAML
        private const double DefaultWidthDip = 1040, DefaultHeightDip = 740;
        private const double MinWidthDip = 480, MinHeightDip = 460;
        private const double NarrowLayoutWidth = 700;
        private const double MaxPageContentWidth = 1000;

        private static readonly SettingsSearchEntry NoResultsEntry = new(null, -1, "לא נמצאה הגדרה מתאימה", string.Empty, string.Empty);

        private readonly List<SettingsSearchEntry> _searchIndex = new();
        private readonly Dictionary<DependencyObject, DependencyObject> _searchParents = new();
        private List<SettingsSearchEntry> _searchResults = new();
        private int _selectedTabIndex = -1;
        private bool _hasUnsavedChanges;
        private bool _skipUnsavedChangesPrompt;
        private bool _initialized;
        private bool _closePromptOpen;
        private bool _closed;

        /// <summary>העמוד המוצג כרגע.</summary>
        internal int SelectedTabIndex => _selectedTabIndex;

        /// <summary>תוצאות החיפוש האחרון (בלי שורת "לא נמצא").</summary>
        internal IReadOnlyList<SettingsSearchEntry> SearchResults => _searchResults;

        // ===================== החלון =====================

        private void InitializeWindowChrome()
        {
            WindowHelper.SetAppIcon(this);

            // כפתורי המערכת תמיד מימין, ו-WS_EX_LAYOUTRTL משקף את האותיות; לכן כפתורים משלנו משמאל
            ExtendsContentIntoTitleBar = true;

            double scale = WindowHelper.GetScale(this);
            RectInt32 area = WindowHelper.GetWorkArea(this);
            int width = Math.Min((int)(DefaultWidthDip * scale), area.Width);
            int height = Math.Min((int)(DefaultHeightDip * scale), area.Height);
            AppWindow.MoveAndResize(new RectInt32(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height));
            UpdateMinimumSize(scale);

            AppWindow.Closing += AppWindow_Closing;
            Closed += OnWindowClosed;
            RootGrid.Loaded += RootGrid_Loaded;

            // בחלון רחב הניווט פתוח עם השמות; ShowPage סוגר אותו כשהחלון עוד לא נמדד (מצב צר)
            NavView.DisplayModeChanged += (_, args) =>
            {
                if (args.DisplayMode == NavigationViewDisplayMode.Expanded)
                {
                    NavView.IsPaneOpen = true;
                }
            };

            if (AppWindow.Presenter is OverlappedPresenter overlapped)
            {
                overlapped.SetBorderAndTitleBar(true, false);
            }

            AppWindow.Changed += (_, args) =>
            {
                if (args.DidPresenterChange || args.DidSizeChange)
                {
                    UpdateMaximizeButton();
                }
            };
            // כמו ב-Windows: הסמלים מתעמעמים כשהחלון לא פעיל
            Activated += (_, args) => CaptionButtons.Opacity = args.WindowActivationState == WindowActivationState.Deactivated ? 0.45 : 1;
            AppTheme.Attach(this);
        }

        private void RootGrid_Loaded(object sender, RoutedEventArgs e)
        {
            RootGrid.XamlRoot.Changed += (_, _) =>
            {
                if (!_closed)
                {
                    UpdateMinimumSize(WindowHelper.GetScale(this));
                    UpdateDragRegion();
                }
            };
            TitleBarDragArea.SizeChanged += (_, _) => UpdateDragRegion();
            SettingsSearchBox.SizeChanged += (_, _) => UpdateDragRegion();
            UpdateDragRegion();

            // פקדים מעדכנים את עצמם אחרי הטעינה; מתחילים נקי רק כשהחלון רגוע
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                // פוקוס התחלתי בלי מסגרת מיקוד: על העמוד הנבחר בניווט, ולא על כפתור הניווט
                if (NavView.ContainerFromMenuItem(NavView.SelectedItem) is Control selected)
                {
                    selected.Focus(FocusState.Programmatic);
                }

                _initialized = true;
                SetUnsavedChanges(false);
            });
        }

        private void UpdateMinimumSize(double scale)
        {
            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.PreferredMinimumWidth = (int)(MinWidthDip * scale);
                presenter.PreferredMinimumHeight = (int)(MinHeightDip * scale);
            }
        }

        /// <summary>עמודת התוכן ממורכזת בשוליים ולא ב-MaxWidth: תוכן צר מה-ScrollViewer
        /// בחלון מימין לשמאל ממוקם בו במקום שגוי (ונחתך) אחרי שינוי גודל.</summary>
        private void UpdatePagePadding(ScrollViewer page)
        {
            if (page.Content is StackPanel stack)
            {
                double side = RootGrid.ActualWidth < NarrowLayoutWidth ? 16 : 36;
                side = Math.Max(side, Math.Floor((page.ActualWidth - MaxPageContentWidth) / 2));
                stack.Padding = new Thickness(side, 0, side, 32);
            }
        }

        /// <summary>רק שטח הכותרת נגרר; כפתור הניווט והחיפוש נשארים לחיצים.</summary>
        private void UpdateDragRegion()
        {
            if (_closed || TitleBarDragArea.XamlRoot is not { } xamlRoot)
            {
                return;
            }

            double scale = xamlRoot.RasterizationScale;
            Rect BoundsOf(FrameworkElement e) => e.TransformToVisual(null).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));
            RectInt32 ToPixels(double left, double right, Rect row) => new(
                (int)Math.Round(left * scale),
                (int)Math.Round(row.Y * scale),
                (int)Math.Round(Math.Max(0, right - left) * scale),
                (int)Math.Round(row.Height * scale));

            // החיפוש באמצע שטח הכותרת, ולכן גוררים משני צדיו
            Rect area = BoundsOf(TitleBarDragArea), search = BoundsOf(SettingsSearchBox);
            InputNonClientPointerSource.GetForWindowId(AppWindow.Id).SetRegionRects(NonClientRegionKind.Caption, new[]
            {
                ToPixels(area.Left, search.Left, area),
                ToPixels(search.Right, area.Right, area),
            });
        }

        private void RootGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            double width = e.NewSize.Width;
            double side = width < NarrowLayoutWidth ? 16 : 36;
            foreach (ScrollViewer page in _pages)
            {
                UpdatePagePadding(page);
            }

            PageHeaderPanel.Padding = new Thickness(side, width < NarrowLayoutWidth ? 16 : 28, side, width < NarrowLayoutWidth ? 12 : 20);
            FooterBorder.Padding = new Thickness(width < NarrowLayoutWidth ? 12 : 24, 12, width < NarrowLayoutWidth ? 12 : 24, 12);

            // החיפוש במרכז החלון, והשם מקבל את מה שנשאר בצד שלו
            bool showTitle = width >= 600;
            double searchWidth = Math.Clamp(width - 2 * (showTitle ? 205 : 150), 150, 360);
            SettingsSearchBox.Width = searchWidth;
            TitleBarText.Visibility = showTitle ? Visibility.Visible : Visibility.Collapsed;
            TitleBarText.MaxWidth = Math.Max(0, (width - searchWidth) / 2 - 92);
        }

        /// <summary>כל השדות בשורה אחת; רק כשאין מקום לקרוא אותם - שניים בשורה.</summary>
        private void CoordinatesGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            bool oneRow = e.NewSize.Width >= 360;
            for (int i = 0; i < CoordinatesGrid.Children.Count; i++)
            {
                var field = (FrameworkElement)CoordinatesGrid.Children[i];
                Grid.SetRow(field, oneRow ? 0 : i / 2);
                Grid.SetColumn(field, oneRow ? i : i % 2);
            }

            CoordinatesGrid.ColumnDefinitions[2].Width = oneRow ? new GridLength(0.8, GridUnitType.Star) : new GridLength(0);
            CoordinatesGrid.ColumnDefinitions[3].Width = oneRow ? new GridLength(2.2, GridUnitType.Star) : new GridLength(0);
        }

        private void PaneToggleButton_Click(object sender, RoutedEventArgs e) => NavView.IsPaneOpen = !NavView.IsPaneOpen;

        private void MinimizeButton_Click(object sender, RoutedEventArgs e) => (AppWindow.Presenter as OverlappedPresenter)?.Minimize();

        private void MaximizeButton_Click(object sender, RoutedEventArgs e)
        {
            if (AppWindow.Presenter is OverlappedPresenter p)
            {
                if (p.State == OverlappedPresenterState.Maximized)
                {
                    p.Restore();
                }
                else
                {
                    p.Maximize();
                }
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e) => _ = RunSafeAsync("CloseSettings", RequestCloseAsync);

        private void UpdateMaximizeButton()
        {
            bool maximized = AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Maximized };
            string name = maximized ? "שחזור" : "הגדלה";
            MaximizeButton.Content = maximized ? "" : "";
            ToolTipService.SetToolTip(MaximizeButton, name);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(MaximizeButton, name);
        }

        // ===================== ניווט =====================

        private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        {
            int index = NavView.MenuItems.IndexOf(args.SelectedItem);
            if (index >= 0)
            {
                ShowPage(index);
            }
        }

        private void ShowPage(int index)
        {
            if (index == _selectedTabIndex)
            {
                return;
            }

            CollapseAllAccordionSections();
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
            }

            var item = (NavigationViewItem)NavView.MenuItems[index];
            PageTitleText.Text = item.Content as string ?? string.Empty;
            PageDescriptionText.Text = item.Tag as string ?? string.Empty;
            _selectedTabIndex = index;

            if (NavView.DisplayMode != NavigationViewDisplayMode.Expanded)
            {
                NavView.IsPaneOpen = false;
            }
        }

        private void GoToCalendarPage_Click(object sender, RoutedEventArgs e) => SelectTab(CalendarTabIndex);

        private void SearchAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            SettingsSearchBox.Focus(FocusState.Keyboard);
            args.Handled = true;
        }

        private void SaveAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
        {
            SaveSettings(closeAfter: false);
            args.Handled = true;
        }

        private void InitializeNavigationAndSearch()
        {
            BuildSearchIndex();
            foreach (ScrollViewer page in _pages)
            {
                TrackChanges(page);
            }
        }

        // ===================== שינויים שלא נשמרו =====================

        /// <summary>מסמן "יש שינויים" בכל שינוי שהמשתמש עושה בפקד (לא בטעינה ולא בשינוי מהקוד).</summary>
        private void TrackChanges(DependencyObject root)
        {
            foreach (DependencyObject node in Descendants(root, includeRoot: true))
            {
                switch (node)
                {
                    case ToggleSwitch toggle:
                        toggle.Toggled += (s, _) => OnAnyControlChanged(s);
                        break;
                    case CheckBox or RadioButton:
                        var toggleButton = (Microsoft.UI.Xaml.Controls.Primitives.ToggleButton)node;
                        toggleButton.Checked += (s, _) => OnAnyControlChanged(s);
                        toggleButton.Unchecked += (s, _) => OnAnyControlChanged(s);
                        break;
                    case NumberBox number:
                        number.NumberFormatter = DecimalCommaNumberFormatter.Instance;
                        number.ValueChanged += (s, a) =>
                        {
                            if (a.OldValue != a.NewValue && !(double.IsNaN(a.OldValue) && double.IsNaN(a.NewValue)))
                            {
                                OnAnyControlChanged(s);
                            }
                        };
                        break;
                    case TextBox text:
                        text.TextChanged += (s, _) => OnAnyControlChanged(s);
                        break;
                    case ComboBox combo:
                        combo.SelectionChanged += (s, _) => OnAnyControlChanged(s);
                        break;
                    case CalendarDatePicker date:
                        date.DateChanged += (s, _) => OnAnyControlChanged(s);
                        break;
                    case ColorPickerControl picker:
                        picker.ColorChanged += (_, _) =>
                        {
                            if (!_isLoading && _initialized)
                            {
                                SetUnsavedChanges(true);
                            }
                        };
                        break;
                }
            }
        }

        private void OnAnyControlChanged(object sender)
        {
            if (IsUserChange(sender))
            {
                SetUnsavedChanges(true);
            }
        }

        /// <summary>שינוי שהמשתמש עשה: הפקד (או רשימה שנפתחה ממנו) בפוקוס. TextBox מדווח על שינוי באיחור, ולכן אי אפשר להסתמך רק על _isLoading.</summary>
        private bool IsUserChange(object sender)
        {
            if (_isLoading || !_initialized || _closed)
            {
                return false;
            }

            if (sender is CalendarDatePicker or ComboBox { IsDropDownOpen: true })
            {
                return true;
            }

            if (sender is not Control control || control.XamlRoot is null)
            {
                return false;
            }

            object? focused = FocusManager.GetFocusedElement(control.XamlRoot);
            if (focused is ComboBoxItem item && ItemsControl.ItemsControlFromItemContainer(item) == control)
            {
                return true;
            }

            for (var node = focused as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
            {
                if (node == control)
                {
                    return true;
                }
            }

            return false;
        }

        private void SetUnsavedChanges(bool value)
        {
            _hasUnsavedChanges = value;
            UnsavedChangesIndicator.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        }

        // ===================== סגירה =====================

        private bool NeedsClosePrompt => _hasUnsavedChanges && !_skipUnsavedChangesPrompt;

        private void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
        {
            if (NeedsClosePrompt)
            {
                args.Cancel = true;
                _ = RunSafeAsync("CloseSettings", RequestCloseAsync);
            }
        }

        /// <summary>סגירה ביוזמת המשתמש: אם יש שינויים, שואל אם לשמור (ביטול משאיר את החלון פתוח).</summary>
        private async Task RequestCloseAsync()
        {
            if (_closed || _closePromptOpen)
            {
                return;
            }

            if (NeedsClosePrompt)
            {
                MessageBoxResult result;
                _closePromptOpen = true;
                try
                {
                    result = await AppMessageBoxWindow.ShowAsync(
                        "יש שינויים שלא נשמרו. לשמור אותם לפני הסגירה?",
                        "שינויים שלא נשמרו",
                        MessageBoxButton.YesNoCancel,
                        MessageBoxImage.Question,
                        this);
                }
                finally
                {
                    _closePromptOpen = false;
                }

                if (_closed)
                {
                    return;
                }

                if (result == MessageBoxResult.Yes)
                {
                    SaveSettings(closeAfter: false);
                }
                else if (result != MessageBoxResult.No)
                {
                    return;
                }
            }

            CloseWindow();
        }

        private void CloseWindow()
        {
            if (!_closed)
            {
                _skipUnsavedChangesPrompt = true;
                Close();
            }
        }

        private void OnWindowClosed(object sender, WindowEventArgs args)
        {
            _closed = true;
            UpdateService.AvailableUpdateChanged -= OnAvailableUpdateChanged;
        }

        // ===================== חיפוש =====================

        private void BuildSearchIndex()
        {
            _searchIndex.Clear();
            _searchParents.Clear();
            for (int pageIndex = 0; pageIndex < _pages.Length; pageIndex++)
            {
                var item = (NavigationViewItem)NavView.MenuItems[pageIndex];
                string pageName = item.Content as string ?? string.Empty;
                _searchIndex.Add(new SettingsSearchEntry(null, pageIndex, pageName, "עמוד", Normalize($"{pageName} {item.Tag}")));

                foreach (DependencyObject node in Descendants(_pages[pageIndex], includeRoot: false, _searchParents))
                {
                    if (node is SettingsCard card && !string.IsNullOrWhiteSpace(card.Header))
                    {
                        _searchIndex.Add(new SettingsSearchEntry(card, pageIndex, card.Header!, pageName,
                            Normalize($"{card.Header} {card.Description} {card.Keywords}")));
                    }
                    else if (node is Expander expander && _accordionTitles.TryGetValue(expander, out string? title))
                    {
                        _searchIndex.Add(new SettingsSearchEntry(expander, pageIndex, title, pageName, Normalize(title)));
                    }
                }
            }
        }

        /// <summary>כרטיס מוסתר כרגע (למשל "מימונה" במנהג אשכנז) לא מוצג בתוצאות.</summary>
        private bool IsShownOnItsPage(FrameworkElement target)
        {
            for (DependencyObject? node = target; node is not null && Array.IndexOf(_pages, node) < 0; node = _searchParents.GetValueOrDefault(node))
            {
                if (node is UIElement { Visibility: Visibility.Collapsed })
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>מעבר על עץ הפקדים כפי שהוגדר ב-XAML, גם לפני שהעמוד הוצג (Content, Details, Children).</summary>
        private static IEnumerable<DependencyObject> Descendants(DependencyObject root, bool includeRoot, Dictionary<DependencyObject, DependencyObject>? parents = null)
        {
            if (includeRoot)
            {
                yield return root;
            }

            IEnumerable<object?> children = root switch
            {
                ColorPickerControl => Array.Empty<object?>(),
                SettingsCard card => new[] { card.Content, card.Details },
                ContentControl content => new[] { content.Content },
                Panel panel => panel.Children,
                Border border => new object?[] { border.Child },
                _ => Array.Empty<object?>(),
            };

            foreach (DependencyObject child in children.OfType<DependencyObject>())
            {
                if (parents is not null)
                {
                    parents[child] = root;
                }

                foreach (DependencyObject descendant in Descendants(child, includeRoot: true, parents))
                {
                    yield return descendant;
                }
            }
        }

        /// <summary>מנרמל לחיפוש: בלי גרשיים, מקפים וניקוד, ובאותיות קטנות.</summary>
        private static string Normalize(string text)
        {
            var builder = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                if (c is '"' or '\'' or '׳' or '״' or '-' or '־' || (c >= '֑' && c <= 'ׇ'))
                {
                    continue;
                }

                builder.Append(char.ToLowerInvariant(c));
            }

            return builder.ToString();
        }

        private void SettingsSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) =>
            UpdateSearchResults(sender.Text);

        private void UpdateSearchResults(string text)
        {
            string[] words = Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                _searchResults = new List<SettingsSearchEntry>();
                SettingsSearchBox.ItemsSource = null;
                return;
            }

            // התאמה בכותרת קודמת להתאמה בתיאור או במילות המפתח
            _searchResults = _searchIndex
                .Where(entry => words.All(entry.SearchText.Contains))
                .Where(entry => entry.Target is null || IsShownOnItsPage(entry.Target))
                .OrderByDescending(entry => words.All(Normalize(entry.Title).Contains))
                .Take(10)
                .ToList();

            SettingsSearchBox.ItemsSource = _searchResults.Count > 0 ? _searchResults : new List<SettingsSearchEntry> { NoResultsEntry };
        }

        private void SettingsSearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) =>
            SubmitSearch(args.ChosenSuggestion as SettingsSearchEntry);

        /// <summary>Enter בלי בחירה עובר לתוצאה הראשונה.</summary>
        internal void SubmitSearch(SettingsSearchEntry? chosen = null)
        {
            SettingsSearchEntry? entry = chosen ?? _searchResults.FirstOrDefault();
            if (entry is { HasPage: true })
            {
                NavigateToSearchResult(entry);
            }
        }

        private void SettingsSearchBox_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == Windows.System.VirtualKey.Escape && SettingsSearchBox.Text.Length > 0)
            {
                SettingsSearchBox.Text = string.Empty;
                e.Handled = true;
            }
        }

        private void NavigateToSearchResult(SettingsSearchEntry entry)
        {
            SettingsSearchBox.IsSuggestionListOpen = false;
            SettingsSearchBox.Text = string.Empty;
            SelectTab(entry.PageIndex);

            if (entry.Target is Expander expander)
            {
                expander.IsExpanded = true;
            }

            if (entry.Target is Control target)
            {
                ScrollElementIntoViewWhenReady(target, new Rect(0, -24, Math.Max(1, target.ActualWidth), target.ActualHeight + 48));
                HighlightBriefly(target);
            }
        }

        /// <summary>מבליט לרגע את מה שנמצא בחיפוש, כדי שיהיה ברור לאן הגענו.</summary>
        private void HighlightBriefly(Control control)
        {
            bool dark = RootGrid.ActualTheme == ElementTheme.Dark;
            control.BorderBrush = new SolidColorBrush(AppTheme.ParseColor(AppTheme.GetPalette(dark)["AccentFillBrush"]));
            control.BorderThickness = new Thickness(2);

            DispatcherQueueTimer timer = DispatcherQueue.CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(1.6);
            timer.IsRepeating = false;
            timer.Tick += (_, _) =>
            {
                control.ClearValue(Control.BorderBrushProperty);
                control.ClearValue(Control.BorderThicknessProperty);
            };
            timer.Start();
        }

        // ===================== לוח עברי ומועדים =====================

        private HolidaySettings ReadHolidaySettingsFromControls() => new()
        {
            Region = (HolidayRegionMode)Math.Max(0, HolidayRegionComboBox.SelectedIndex),
            Purim = (PurimObservanceMode)Math.Max(0, PurimModeComboBox.SelectedIndex),
            Minhag = (CommunityMinhag)Math.Max(0, MinhagComboBox.SelectedIndex),
            ShowFasts = HolidayShowFastsCheckBox.IsOn,
            ShowRoshChodesh = HolidayShowRoshChodeshCheckBox.IsOn,
            ShowErevChag = HolidayShowErevChagCheckBox.IsOn,
            ShowMinorHolidays = HolidayShowMinorCheckBox.IsOn,
            ShowSpecialShabbatot = HolidayShowSpecialShabbatotCheckBox.IsOn,
            ShowOmer = HolidayShowOmerCheckBox.IsOn,
            ShowShabbatMevarchim = HolidayShowMevarchimCheckBox.IsOn,
            ShowIsruChag = HolidayShowIsruChagCheckBox.IsOn,
            ShowYomKippurKatan = HolidayShowYomKippurKatanCheckBox.IsOn,
            ShowLeilSelichot = HolidayShowSelichotCheckBox.IsOn,
            ShowBehab = HolidayShowBehabCheckBox.IsOn,
            WidgetPrimaryOnly = HolidayWidgetPrimaryOnlyCheckBox.IsOn,
            ShowDayNumbers = HolidayDayNumbersCheckBox.IsOn,
        };

        private void HolidaySettingControl_Changed(object sender, RoutedEventArgs e)
        {
            if (!_isLoading)
            {
                RefreshHolidayPage();
            }
        }

        /// <summary>ההסברים והתצוגה המקדימה לפי הפקדים (כולל מיקום שעוד לא נשמר).</summary>
        private void RefreshHolidayPage()
        {
            if (_isLoading)
            {
                return;
            }

            HolidaySettings display = ReadHolidaySettingsFromControls();
            int presetIndex = LocationPresetComboBox.SelectedIndex;
            string locationName = presetIndex >= 0 && presetIndex < LocationPresets.Length ? LocationPresets[presetIndex].Name : "מיקום מותאם אישית";
            HolidayOptions options = HolidayOptions.FromSettings(new AppSettings
            {
                LocationName = locationName,
                TimeZoneId = TimeZoneTextBox.Text.Trim(),
                Holidays = display,
            });

            string regionText = options.Israel
                ? "ארץ ישראל: יום טוב אחד, ושמחת תורה ביחד עם שמיני עצרת"
                : "חוץ לארץ: יום טוב שני של גלויות, ושמחת תורה למחרת שמיני עצרת";
            HolidayRegionStatusText.Text = display.Region == HolidayRegionMode.Auto ? $"לפי המיקום ({locationName}) - {regionText}" : regionText;

            string purimText = options.WalledCity
                ? "שושן פורים בט\"ו באדר. כשט\"ו חל בשבת - פורים המשולש: שישי, שבת וראשון."
                : "פורים בי\"ד באדר.";
            PurimStatusText.Text = display.Purim == PurimObservanceMode.Auto ? $"לפי המיקום ({locationName}) - {purimText}" : purimText;

            // רק באשכנז יש מועדים לבחירה; של עדות המזרח כלולים במנהג
            bool ashkenaz = display.Minhag == CommunityMinhag.Ashkenaz;
            MinhagCard.Description = ashkenaz
                ? "קובע את המועדים שתלויים במנהג: ליל סליחות, תעניות בה\"ב ויום כיפור קטן, לפי הבחירה למטה"
                : "קובע את המועדים שתלויים במנהג: תחילת הסליחות מב' באלול ומימונה";
            AshkenazCustomsHeader.Visibility = SelichotCard.Visibility = BehabCard.Visibility = YomKippurKatanCard.Visibility =
                ashkenaz ? Visibility.Visible : Visibility.Collapsed;

            DateTime today = AppTimeService.Today();
            ParashaPreviewText.Text = ParashaService.GetParashaName(today, options.Israel) is string parasha
                ? $"פרשת {parasha}"
                : "השבת קוראים קריאת חג";

            FillUpcomingHolidays(today, options);
        }

        private void FillUpcomingHolidays(DateTime today, HolidayOptions options)
        {
            UpcomingHolidaysGrid.Children.Clear();
            UpcomingHolidaysGrid.RowDefinitions.Clear();

            var days = HolidayCalendar.GetUpcoming(today, 14, options)
                .GroupBy(item => item.Date)
                .Take(8)
                .ToList();

            if (days.Count == 0)
            {
                UpcomingHolidaysGrid.Children.Add(new TextBlock { Text = "אין מועדים בשנה הקרובה לפי הבחירה הנוכחית", Style = LocalStyle("SecondaryTextStyle") });
                return;
            }

            for (int row = 0; row < days.Count; row++)
            {
                DateTime date = days[row].Key;
                HebrewDate hebrew = HebrewCalendarMath.FromGregorian(date);
                string when = (date - today).Days switch
                {
                    0 => "היום",
                    1 => "מחר",
                    _ => $"יום {HebrewDayNames[(int)date.DayOfWeek]}, {date.ToString("dd/MM/yyyy", AppTimeService.GregorianDisplayCulture)}",
                };
                string names = string.Join(" · ", days[row].Select(item => item.Event.DisplayName(options.Display.ShowDayNumbers)));

                UpcomingHolidaysGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                AddUpcomingCell($"{HebrewGematria.FormatDay(hebrew.Day)} {HebrewCalendarMath.MonthName(hebrew.Year, hebrew.Month)}", row, 0, secondary: false, FontWeights.SemiBold);
                AddUpcomingCell(when, row, 1, secondary: true, FontWeights.Normal);
                AddUpcomingCell(names, row, 2, secondary: false, FontWeights.Normal);
            }
        }

        private void AddUpcomingCell(string text, int row, int column, bool secondary, FontWeight weight)
        {
            var cell = new TextBlock
            {
                Text = text,
                FontWeight = weight,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, column < 2 ? 20 : 0, 4),
            };

            if (secondary)
            {
                cell.Style = LocalStyle("SecondaryTextStyle");
            }

            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, column);
            UpcomingHolidaysGrid.Children.Add(cell);
        }
    }
}
