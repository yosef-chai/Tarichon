using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace HebrewTaskbarWidget.Controls
{
    /// <summary>פריסה בשורות: פריט שלא נכנס בשורה יורד לשורה הבאה (אין WrapPanel מובנה ב-WinUI).</summary>
    public sealed class WrapPanel : Panel
    {
        protected override Size MeasureOverride(Size availableSize)
        {
            double lineWidth = 0, lineHeight = 0, width = 0, height = 0;
            foreach (UIElement child in Children)
            {
                child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
                Size size = child.DesiredSize;
                if (lineWidth > 0 && lineWidth + size.Width > availableSize.Width)
                {
                    width = Math.Max(width, lineWidth);
                    height += lineHeight;
                    lineWidth = lineHeight = 0;
                }

                lineWidth += size.Width;
                lineHeight = Math.Max(lineHeight, size.Height);
            }

            return new Size(Math.Max(width, lineWidth), height + lineHeight);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var line = new List<UIElement>();
            double lineWidth = 0, lineHeight = 0, y = 0;
            foreach (UIElement child in Children)
            {
                Size size = child.DesiredSize;
                if (lineWidth > 0 && lineWidth + size.Width > finalSize.Width + 1)
                {
                    ArrangeLine(line, y, lineHeight);
                    y += lineHeight;
                    line.Clear();
                    lineWidth = lineHeight = 0;
                }

                line.Add(child);
                lineWidth += size.Width;
                lineHeight = Math.Max(lineHeight, size.Height);
            }

            ArrangeLine(line, y, lineHeight);
            return finalSize;
        }

        private static void ArrangeLine(List<UIElement> line, double y, double height)
        {
            double x = 0;
            foreach (UIElement child in line)
            {
                child.Arrange(new Rect(x, y, child.DesiredSize.Width, height));
                x += child.DesiredSize.Width;
            }
        }
    }
}
