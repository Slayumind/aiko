using System.Windows;
using System.Windows.Controls;

namespace Aiko.App;

/// The title of a row of the search and its deck: they share the room two to one, and the deck stops at
/// 132 with its name cut. In a wide row the title takes all the rest, in a narrow one the deck gives way
/// first, and under 160 only its icon is left, and nothing of a place without one: the words of the title
/// would break in the middle beside a name. Both stand on the first line of the title.
sealed class TitleAndPlace : Panel
{
    private const double WidestPlace = 132;
    private const double WithName = 160;
    private const double IconAlone = (double)GlyphSize.List;

    private readonly UIElement _title;
    private readonly UIElement _place;
    private readonly double _gap;
    private readonly bool _hasIcon;

    /// hasIcon: the place begins with the icon of a deck; a conversation names its environment and folder.
    public TitleAndPlace(UIElement title, UIElement place, double gap, bool hasIcon)
    {
        (_title, _place, _gap, _hasIcon) = (title, place, gap, hasIcon);
        Children.Add(title);
        Children.Add(place);
    }

    protected override Size MeasureOverride(Size available)
    {
        var width = double.IsInfinity(available.Width) ? 3 * WidestPlace : available.Width;
        var (title, place) = Rooms(width);
        _title.Measure(new Size(title, double.PositiveInfinity));
        _place.Measure(new Size(place, double.PositiveInfinity));
        return new Size(width, Math.Max(_title.DesiredSize.Height, place > 0 ? _place.DesiredSize.Height : 0));
    }

    protected override Size ArrangeOverride(Size final)
    {
        var (title, place) = Rooms(final.Width);
        _title.Arrange(new Rect(0, 0, title, final.Height));
        _place.Arrange(place > 0 ? new Rect(final.Width - place, 0, place, final.Height) : new Rect());
        return final;
    }

    private (double Title, double Place) Rooms(double width)
    {
        if (width < WithName && !_hasIcon)
        {
            return (width, 0);
        }

        var place = width < WithName ? Math.Min(width, IconAlone) : Math.Min(WidestPlace, (width - _gap) / 3);
        return (Math.Max(0, width - _gap - place), place);
    }
}
