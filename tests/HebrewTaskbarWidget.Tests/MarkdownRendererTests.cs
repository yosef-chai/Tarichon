using HebrewTaskbarWidget.Services;
using Microsoft.UI.Xaml;
using Xunit;

namespace HebrewTaskbarWidget.Tests;

/// <summary>הצגת הערות שחרור (Markdown של GitHub) בחלון "מה חדש": הפענוח והכיוון.
/// הבנייה לפקדי XAML נבדקת בתוך התוכנה (SelfTests.Markdown.cs).</summary>
public class MarkdownRendererTests
{
    private const string Sample = """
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

    [Fact]
    public void Parse_GitHubMarkdownBlocks()
    {
        List<MdBlock> blocks = MarkdownRenderer.Parse(Sample);

        Assert.Equal(new[]
        {
            typeof(MdHeading), typeof(MdParagraph), typeof(MdHeading), typeof(MdList), typeof(MdList), typeof(MdList),
            typeof(MdQuote), typeof(MdCode), typeof(MdTable), typeof(MdRule), typeof(MdParagraph),
        }, blocks.Select(b => b.GetType()));

        var bullets = (MdList)blocks[3];
        Assert.False(bullets.Ordered);
        Assert.Equal(2, bullets.Items.Count);
        var nested = Assert.IsType<MdList>(bullets.Items[0].Children[1]);
        Assert.Equal(2, nested.Items.Count);

        var numbers = (MdList)blocks[4];
        Assert.True(numbers.Ordered);
        Assert.Equal(1, numbers.Start);

        var tasks = (MdList)blocks[5];
        Assert.Equal(new bool?[] { true, false }, tasks.Items.Select(item => item.Checked));

        var table = (MdTable)blocks[8];
        Assert.Equal(new[] { "גרסה", "תאריך" }, table.Header);
        Assert.Equal(TextAlignment.Center, table.Alignments[1]);
        Assert.Equal("0.10.1", table.Rows[0][0]);

        Assert.Equal("dotnet test", ((MdCode)blocks[7]).Code);
    }

    [Theory]
    [InlineData("שיטות החישוב של הלוחות", FlowDirection.RightToLeft)]
    [InlineData("Windows 11 נבדק עם שורת המשימות", FlowDirection.RightToLeft)] // מתחיל באנגלית, רובו עברית
    [InlineData("Full Changelog: compare versions", FlowDirection.LeftToRight)]
    [InlineData("Fixed the תאריך widget on Windows", FlowDirection.LeftToRight)]
    public void Direction_FollowsTheLanguageOfTheText(string text, FlowDirection expected)
    {
        Assert.Equal(expected, MarkdownRenderer.DetectDirection(text));
    }

    [Fact]
    public void Direction_WithoutLetters_InheritsFromAround()
    {
        Assert.Null(MarkdownRenderer.DetectDirection("0.10.1 — 6.10.2026"));
    }
}
