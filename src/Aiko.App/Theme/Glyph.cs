using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Aiko.App;

/// The three sizes an icon of the window can have (D-506).
enum GlyphSize
{
    Small = 12,
    Medium = 16,
    Large = 20,
}

/// The one way the window draws an icon of the set (D-506).
///
/// An icon of the set is a filled shape on a 24 grid whose lines are one unit wide, so at 16 its
/// line would be 0.67 px and at 12 only half a pixel. Glyph gives the shape an outline of its own
/// colour that brings the line to the IconLine token at every size: a line of 1 px, the same line
/// the window is drawn with. A size or a thickness typed as a number anywhere else is what the
/// design system test refuses.
static class Glyph
{
    public static Path Draw(string key, GlyphSize size, string tone) => Draw(key, size, Tokens.Brush(tone));

    public static Path Draw(string key, GlyphSize size, Brush brush)
    {
        if (!IconSet.Paths.TryGetValue(key, out var data))
        {
            throw new ArgumentException($"No icon {key} in assets/icons.", nameof(key));
        }

        var side = (double)size;
        return new Path
        {
            Data = Geometry.Parse(data),
            Fill = brush,
            Stroke = brush,
            StrokeThickness = Outline(side),
            StrokeLineJoin = PenLineJoin.Round,
            Stretch = Stretch.Uniform,
            Width = side,
            Height = side,
            SnapsToDevicePixels = true,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
    }

    /// The width of the outline that makes a line of one grid unit as wide as IconLine at this size.
    /// A shape that is stretched keeps its outline unscaled, and the outline grows the line by its
    /// whole width: half on each side.
    public static double Outline(double side) => Math.Max(0, Tokens.Get<double>("IconLine") - side / Grid);

    private const double Grid = 24;
}
