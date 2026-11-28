using HebrewTaskbarWidget.Models;
using Xunit;

namespace HebrewTaskbarWidget.Tests;

/// <summary>חישובי המיקום והגובה של לוח הזמנים (חישוב טהור, בלי חלון). ההתנהגות בחלון עצמו נבדקת ב-SelfTests.Popup.cs.</summary>
public class ZmanimPopupLayoutTests
{
    [Theory]
    [InlineData(ZmanimPopupAlignment.RightEdge)]
    [InlineData(ZmanimPopupAlignment.LeftEdge)]
    [InlineData(ZmanimPopupAlignment.Center)]
    public void VisibleSurfaceAlignsWithWidget(ZmanimPopupAlignment alignment)
    {
        const double widgetLeft = 1500, widgetWidth = 180, widgetTop = 1040, popupWidth = 364, popupHeight = 600;
        double inset = ZmanimPopup.ShadowInset;

        double left = ZmanimPopup.ComputePopupLeft(alignment, widgetLeft, widgetWidth, popupWidth);
        double visibleLeft = left + inset;
        double visibleRight = left + popupWidth - inset;

        switch (alignment)
        {
            case ZmanimPopupAlignment.RightEdge:
                Assert.Equal(widgetLeft + widgetWidth, visibleRight);
                break;
            case ZmanimPopupAlignment.LeftEdge:
                Assert.Equal(widgetLeft, visibleLeft);
                break;
            default:
                Assert.Equal(widgetLeft + widgetWidth / 2, (visibleLeft + visibleRight) / 2);
                break;
        }

        double visibleBottom = ZmanimPopup.ComputePopupTop(widgetTop, popupHeight) + popupHeight - inset;
        Assert.Equal(widgetTop - 6, visibleBottom);
    }

    [Theory]
    [InlineData(1040, 0, 1040 - 6 - 8 + 24)] // כל הגובה מעל הוידג'ט
    [InlineData(1400, 40, 1400 - 6 - 40 - 8 + 24)]
    [InlineData(300, 0, ZmanimPopup.MinWindowHeight)] // מסך נמוך מאוד: לא פחות מהמינימום
    public void WindowHeightFillsSpaceAboveWidget(double widgetTop, double workTop, double expected)
    {
        double height = ZmanimPopup.ComputeWindowHeight(widgetTop, workTop);
        Assert.Equal(expected, height);

        // ראש המשטח הנראה לא עולה מעל אזור העבודה (חוץ ממקרה המינימום)
        double top = ZmanimPopup.ComputePopupTop(widgetTop, height);
        if (height > ZmanimPopup.MinWindowHeight)
        {
            Assert.Equal(workTop + 8, top + ZmanimPopup.ShadowInset);
        }
    }

    [Theory]
    [InlineData(2026, 10, 5, "5 באוקטובר 2026")]
    [InlineData(2027, 1, 31, "31 בינואר 2027")]
    public void FormatsGregorianDateInHebrew(int y, int m, int d, string expected)
    {
        Assert.Equal(expected, ZmanimPopup.FormatGregorianLong(new DateTime(y, m, d)));
    }
}
