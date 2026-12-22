using System.Windows;
using System.Windows.Controls;

namespace Aiko.App;

/// Fields side by side, each in a half of the column, so the last one ends at the edge of the frames
/// above. Where a half has less than 220, as in a window of 640, they stand one under the other. A
/// field alone takes the width it would have beside another one.
sealed class FieldPair : Panel
{
    internal const double LeastWidth = 220;

    private static double Gap => Tokens.Get<double>("PageGutter");

    protected override Size MeasureOverride(Size available)
    {
        var (width, beside) = Split(available.Width);
        double height = 0;
        foreach (UIElement field in InternalChildren)
        {
            field.Measure(new Size(width, double.PositiveInfinity));
            height = beside ? Math.Max(height, field.DesiredSize.Height) : height + field.DesiredSize.Height;
        }

        return new Size(0, height);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var (width, beside) = Split(final.Width);
        double left = 0;
        double top = 0;
        foreach (UIElement field in InternalChildren)
        {
            field.Arrange(new Rect(left, top, width, beside ? final.Height : field.DesiredSize.Height));
            left += beside ? width + Gap : 0;
            top += beside ? 0 : field.DesiredSize.Height;
        }

        return final;
    }

    private static (double Width, bool Beside) Split(double width) =>
        width >= (2 * LeastWidth) + Gap ? ((width - Gap) / 2, true) : (width, false);
}
