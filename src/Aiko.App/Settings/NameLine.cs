using System.Windows;
using System.Windows.Controls;

namespace Aiko.App;

/// A name and what it means: the name in a column, the words beside it. Where the words would get too
/// narrow to read, as in a window of 640, they stand under the name (.skill of the mockup). The first
/// child is the name, the second the words.
sealed class NameLine : Panel
{
    /// The column of the names.
    internal const double NameWidth = 190;

    /// The page from which the words stand beside the name.
    internal const double Wide = 560;

    private static double Gap => Tokens.Get<double>("Space14");

    protected override Size MeasureOverride(Size available)
    {
        var (name, words) = (InternalChildren[0], InternalChildren[1]);
        var beside = available.Width >= Wide;
        name.Measure(new Size(beside ? NameWidth : available.Width, double.PositiveInfinity));
        words.Measure(new Size(beside ? available.Width - NameWidth - Gap : available.Width, double.PositiveInfinity));
        return new Size(0, beside ? Math.Max(name.DesiredSize.Height, words.DesiredSize.Height) : name.DesiredSize.Height + words.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var (name, words) = (InternalChildren[0], InternalChildren[1]);
        if (final.Width >= Wide)
        {
            name.Arrange(new Rect(0, 0, NameWidth, final.Height));
            words.Arrange(new Rect(NameWidth + Gap, 0, final.Width - NameWidth - Gap, final.Height));
            return final;
        }

        name.Arrange(new Rect(0, 0, final.Width, name.DesiredSize.Height));
        words.Arrange(new Rect(0, name.DesiredSize.Height, final.Width, words.DesiredSize.Height));
        return final;
    }
}
