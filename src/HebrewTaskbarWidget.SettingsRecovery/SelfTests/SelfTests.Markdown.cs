#if DEBUG
using HebrewTaskbarWidget.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Windows.UI.Text;

namespace HebrewTaskbarWidget.SelfTests
{
    /// <summary>הערות שחרור (Markdown של GitHub) בחלון "מה חדש": עיצוב בתוך שורה, כיוון לכל בלוק וצילום.</summary>
    internal static partial class SelfTestRunner
    {
        private const string ReleaseNotesSample = """
            # תאריכון 0.10.1

            הוידג'ט **לא נעלם** יותר כשפותחים את _התחל_, ו-`Tarichon-Setup-0.10.1.exe` מוכן ~~להורדה~~.
            Windows 11 נבדק.

            ## מה השתנה
            - **הוידג'ט:** עובר עם שורת המשימות לשכבה של התחל
              - גם במסך מלא
              - גם אחרי ש-Explorer עולה מחדש
            - שיטות החישוב: [לוח אור החיים](https://maor.orhachaim.org) ולוח עתים לבינה
            1. ראשון
            2. שני

            - [x] נבדק מול שורת המשימות
            - [ ] בדיקה ידנית

            > הזמנים אינם פסק הלכה.

            ```
            dotnet test
            ```

            | גרסה | תאריך |
            |------|:-----:|
            | 0.10.1 | 6.10.2026 |

            ---
            **Full Changelog**: https://github.com/yosef-chai/Tarichon/compare/v0.10.0...v0.10.1
            """;

        private static void RegisterMarkdownChecks()
        {
            Add("Markdown: מודגש, נטוי, מחוק, קוד וקישורים", MarkdownInlines);
            foreach (bool dark in BothThemes)
            {
                Add($"Markdown: כל בלוק בכיוון של השפה שלו, וצילום ({ThemeName(dark)})", () => MarkdownRendersInDirection(dark));
            }
        }

        private static string InlineText(Inline inline) => inline switch
        {
            Run run => run.Text,
            Span span => string.Concat(span.Inlines.Select(InlineText)),
            _ => string.Empty,
        };

        private static Task MarkdownInlines()
        {
            List<Inline> inlines = MarkdownRenderer.ParseInlines("רגיל **מודגש** ו-*נטוי* ~~מחוק~~ `code.exe` [קישור](https://example.com) https://github.com/x.");

            Check(inlines.Any(i => i is Bold b && InlineText(b) == "מודגש"), "אין מודגש");
            Check(inlines.Any(i => i is Italic it && InlineText(it) == "נטוי"), "אין נטוי");
            Check(inlines.Any(i => i is Span s && s.TextDecorations == TextDecorations.Strikethrough && InlineText(s) == "מחוק"), "אין מחוק");

            // קוד תמיד משמאל לימין
            Span code = inlines.OfType<Span>().Single(s => InlineText(s).Contains("code.exe", StringComparison.Ordinal));
            Check(code.Inlines.OfType<Run>().All(r => r.FlowDirection == FlowDirection.LeftToRight), "קוד לא משמאל לימין");

            List<Hyperlink> links = inlines.OfType<Hyperlink>().ToList();
            CheckEqual("https://example.com/|https://github.com/x", string.Join("|", links.Select(l => l.NavigateUri.ToString())), "הקישורים");
            CheckEqual("קישור", InlineText(links[0]), "טקסט הקישור");

            // נקודה בסוף כתובת אינה חלק ממנה, וטקסט עם כוכבית בודדת נשאר כמו שהוא.
            Check(InlineText(inlines.Last()).EndsWith('.'), "הנקודה שבסוף נבלעה בקישור");
            CheckEqual("2 * 3 = 6", string.Concat(MarkdownRenderer.ParseInlines("2 * 3 = 6").Select(InlineText)), "כוכבית בודדת");
            CheckEqual("snake_case_name", string.Concat(MarkdownRenderer.ParseInlines("snake_case_name").Select(InlineText)), "קו תחתון בתוך מילה");
            return Task.CompletedTask;
        }

        private static async Task MarkdownRendersInDirection(bool dark)
        {
            FrameworkElement notes = MarkdownRenderer.Render(ReleaseNotesSample);
            var panel = (StackPanel)notes;
            CheckEqual(FlowDirection.RightToLeft, panel.FlowDirection, "כיוון התצוגה");

            // הקישור באנגלית בסוף - משמאל לימין; הפסקאות בעברית - מימין לשמאל.
            CheckEqual(FlowDirection.LeftToRight, panel.Children.OfType<TextBlock>().Last().FlowDirection, "השורה האנגלית");
            CheckEqual(FlowDirection.RightToLeft, panel.Children.OfType<TextBlock>().First().FlowDirection, "הכותרת העברית");

            // בלוק קוד תמיד משמאל לימין.
            Check(panel.Children.OfType<Border>().Any(b => b.Child is TextBlock { Text: "dotnet test" } t && t.FlowDirection == FlowDirection.LeftToRight),
                "בלוק הקוד לא משמאל לימין");

            // מארח משמאל לימין, כדי שהצילום לא ייצא חתוך
            var surface = new Border
            {
                Width = 520,
                Padding = new Thickness(16),
                Child = notes,
                Style = (Style)Application.Current.Resources["FlyoutSurfaceStyle"],
                VerticalAlignment = VerticalAlignment.Top,
            };
            var ltr = new Grid { FlowDirection = FlowDirection.LeftToRight };
            ltr.Children.Add(surface);
            await HostAsync(ltr, 560, 900, dark);
            await SnapshotAsync(surface, $"whats-new-{ThemeName(dark)}");
            Check(surface.ActualHeight > 300, $"גובה התצוגה {surface.ActualHeight}");
            CheckTextContrast(surface, dark, "מה חדש");
        }
    }
}
#endif
