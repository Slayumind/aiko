using System.Windows;
using System.Windows.Controls;

namespace Aiko.App;

/// A row of elements from the left that shows each one whole or not at all: the first element
/// that does not fit, and every one after it, takes no room and is not drawn. The keys line uses
/// it, so a narrow window loses its last pairs and never shows half a word.
///
///     var row = new WholeRow { VerticalAlignment = VerticalAlignment.Center };
///     row.Children.Add(pair);
sealed class WholeRow : Panel
{
    /// What does not fit stands past the right edge, cut away whole.
    public WholeRow() => ClipToBounds = true;

    protected override Size MeasureOverride(Size available)
    {
        double width = 0;
        double height = 0;
        var fits = true;
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(double.PositiveInfinity, available.Height));
            fits &= width + child.DesiredSize.Width <= available.Width;
            if (fits)
            {
                width += child.DesiredSize.Width;
                height = Math.Max(height, child.DesiredSize.Height);
            }
        }

        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size final)
    {
        double left = 0;
        var fits = true;
        foreach (UIElement child in InternalChildren)
        {
            fits &= left + child.DesiredSize.Width <= final.Width;
            if (!fits)
            {
                child.Arrange(new Rect(final.Width, 0, child.DesiredSize.Width, final.Height));
                continue;
            }

            child.Arrange(new Rect(left, 0, child.DesiredSize.Width, final.Height));
            left += child.DesiredSize.Width;
        }

        return final;
    }
}
