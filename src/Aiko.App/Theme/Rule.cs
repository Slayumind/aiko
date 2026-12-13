using System.Windows;
using System.Windows.Controls;

namespace Aiko.App;

/// A thin line that divides two parts of a screen: across by default, down when asked.
///
/// In layout the line is 1 unit thick, so the screen does not move at any zoom. On the screen it is
/// one pixel at 100, 125 and 150%: 1 unit at 125% is 1.25 pixels, and a fill rounded to whole
/// pixels came out 1 or 2 pixels thick by where it fell (D-506).
internal sealed class Rule : PixelBorder
{
    public Rule()
    {
        Background = Tokens.Brush("Hairline");
        Height = 1;
    }

    private Orientation _orientation = Orientation.Horizontal;

    /// Kept apart from the size: a line across may get a width of its own, as the drop line of a
    /// drag does, and it stays a line across.
    public Orientation Orientation
    {
        get => _orientation;
        set
        {
            _orientation = value;
            Height = value == Orientation.Horizontal ? 1 : double.NaN;
            Width = value == Orientation.Vertical ? 1 : double.NaN;
        }
    }

    /// A line across at the bottom of a box that clips, such as the header that grows: it takes
    /// the last whole pixel inside its box. A line of one pixel in a box of one unit that starts
    /// between two pixels reaches half a pixel out of the box, and the clip cut it pale.
    public bool OnLastPixel { get; init; }

    /// The thin side is as thick as a line of the window, from the pixel where the line starts.
    protected override Rect PixelBox(PixelGrid grid)
    {
        var box = base.PixelBox(grid);
        if (Orientation == Orientation.Vertical)
        {
            return box with { Width = PixelGrid.Line(Tokens.Get<double>("RuleLine"), grid.ScaleX) };
        }

        var height = PixelGrid.Line(Tokens.Get<double>("RuleLine"), grid.ScaleY);
        if (!OnLastPixel)
        {
            return box with { Height = height };
        }

        // A tiny step back, so a bottom that is a whole pixel in floating point stays that pixel.
        var bottom = (Math.Floor(grid.OriginY + (ActualHeight * grid.ScaleY) + 1e-6) - grid.OriginY) / grid.ScaleY;
        return box with { Y = bottom - height, Height = height };
    }
}
