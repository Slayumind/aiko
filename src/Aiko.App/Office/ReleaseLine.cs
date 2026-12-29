using System.Windows;
using System.Windows.Controls;

namespace Aiko.App;

/// The release of a card: its name, the criterion the card serves and «change» at the right edge, on one
/// line while the name and «change» fit whole; the criterion takes what is left between them and is cut.
/// Where they do not fit, the name has the whole width and wraps, the criterion stands under it on one
/// line, and «change» is the last line. A name of three letters and an ellipsis says no release.
sealed class ReleaseLine : Panel
{
    private static double Gap => Tokens.Get<double>("Space16");

    private readonly TextBlock _name;
    private readonly TextBlock? _dot;
    private readonly TextBlock? _criterion;
    private readonly TextBlock _change;

    private bool _under;

    public ReleaseLine(TextBlock name, string? criterion, TextBlock change)
    {
        (_name, _change) = (name, change);
        Children.Add(name);
        if (criterion is not null)
        {
            _dot = PlanLook.Small(" · ", "QuietText");
            _criterion = PlanLook.Small(criterion, "QuietText");
            _criterion.TextTrimming = TextTrimming.CharacterEllipsis;
            _criterion.ToolTip = criterion;
            Children.Add(_dot);
            Children.Add(_criterion);
        }

        Children.Add(change);
    }

    protected override Size MeasureOverride(Size available)
    {
        var endless = new Size(double.PositiveInfinity, double.PositiveInfinity);
        foreach (UIElement part in InternalChildren)
        {
            part.Measure(endless);
        }

        // A whole number up: a name must not lose a letter to the rounding of the layout.
        var name = Math.Ceiling(_name.DesiredSize.Width);
        var taken = name + Gap + _change.DesiredSize.Width;
        _under = taken > available.Width;
        _name.Measure(new Size(_under ? available.Width : name, double.PositiveInfinity));
        var parts = InternalChildren.Cast<UIElement>().ToList();
        if (_under)
        {
            _criterion?.Measure(new Size(available.Width, double.PositiveInfinity));
            return new Size(parts.Max(part => part.DesiredSize.Width), _name.DesiredSize.Height + (_criterion?.DesiredSize.Height ?? 0) + _change.DesiredSize.Height);
        }

        if (_dot is not null && _criterion is not null)
        {
            _criterion.Measure(new Size(Math.Max(0, available.Width - taken - _dot.DesiredSize.Width), double.PositiveInfinity));
            taken = Math.Min(available.Width, taken + _dot.DesiredSize.Width + _criterion.DesiredSize.Width);
        }

        return new Size(taken, parts.Max(part => part.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size final)
    {
        if (_under)
        {
            // The dot parts two texts of one line: on two lines it has no place.
            _dot?.Arrange(new Rect());
            var top = 0.0;
            foreach (var part in new[] { _name, _criterion, _change }.OfType<TextBlock>())
            {
                part.Arrange(new Rect(0, top, Math.Min(final.Width, part.DesiredSize.Width), part.DesiredSize.Height));
                top += part.DesiredSize.Height;
            }

            return final;
        }

        var name = Math.Ceiling(_name.DesiredSize.Width);
        var change = final.Width - _change.DesiredSize.Width;
        _name.Arrange(new Rect(0, 0, name, _name.DesiredSize.Height));
        _change.Arrange(new Rect(change, 0, _change.DesiredSize.Width, _change.DesiredSize.Height));
        if (_dot is not null && _criterion is not null)
        {
            // With no room for a letter after the dot, both leave.
            var start = name + _dot.DesiredSize.Width;
            var room = change - Gap - start;
            var shown = room >= _dot.DesiredSize.Width;
            _dot.Arrange(shown ? new Rect(name, 0, _dot.DesiredSize.Width, _dot.DesiredSize.Height) : new Rect());
            _criterion.Arrange(shown ? new Rect(start, 0, room, _criterion.DesiredSize.Height) : new Rect());
        }

        return final;
    }
}
