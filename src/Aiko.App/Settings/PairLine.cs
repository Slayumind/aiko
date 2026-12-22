using System.Windows;
using System.Windows.Controls;

namespace Aiko.App;

/// A line of a settings page: the words on the left and the pairs of their keys at the right edge,
/// at the top of the words. The words keep a width that reads; where the page has less, as in a
/// window of 640, the pairs stand under them (.ln of the mockup). The first child is the words, the
/// second the pairs.
sealed class PairLine : Panel
{
    /// The least width the words take beside the pairs.
    internal const double WordsWidth = 240;

    private static double Gap => Tokens.Get<double>("PageGutter");

    private bool _under;

    /// Whether the pairs stand under the words now.
    internal bool Under => _under;

    protected override Size MeasureOverride(Size available)
    {
        if (InternalChildren.Count < 2)
        {
            return new Size();
        }

        var (words, pairs) = (InternalChildren[0], InternalChildren[1]);
        pairs.Measure(new Size(available.Width, double.PositiveInfinity));
        var taken = pairs.DesiredSize.Width > 0 ? pairs.DesiredSize.Width + Gap : 0;
        words.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var needed = Math.Min(WordsWidth, words.DesiredSize.Width);
        _under = taken > 0 && available.Width - taken < needed;
        words.Measure(new Size(Math.Max(0, _under ? available.Width : available.Width - taken), double.PositiveInfinity));
        return _under
            ? new Size(Math.Max(words.DesiredSize.Width, pairs.DesiredSize.Width), words.DesiredSize.Height + pairs.DesiredSize.Height)
            : new Size(words.DesiredSize.Width + taken, Math.Max(words.DesiredSize.Height, pairs.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size final)
    {
        if (InternalChildren.Count < 2)
        {
            return final;
        }

        var (words, pairs) = (InternalChildren[0], InternalChildren[1]);
        var width = pairs.DesiredSize.Width;
        if (_under)
        {
            words.Arrange(new Rect(0, 0, final.Width, words.DesiredSize.Height));
            pairs.Arrange(new Rect(0, words.DesiredSize.Height, width, pairs.DesiredSize.Height));
            return final;
        }

        words.Arrange(new Rect(0, 0, Math.Max(0, final.Width - (width > 0 ? width + Gap : 0)), final.Height));
        pairs.Arrange(new Rect(Math.Max(0, final.Width - width), 0, width, final.Height));
        return final;
    }
}
