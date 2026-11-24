using System.Windows;
using System.Windows.Controls;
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
    private static readonly Dictionary<string, Geometry> Shapes = new(StringComparer.Ordinal);

    /// True when the set has an icon with this name, such as the icon a deck keeps.
    public static bool Has(string key) => IconSet.Paths.ContainsKey(key);

    public static Path Draw(string key, GlyphSize size, string tone) => Draw(key, size, Tokens.Brush(tone));

    public static Path Draw(string key, GlyphSize size, Brush brush)
    {
        var shape = Shape(key);
        var side = (double)size;
        return new Path
        {
            Data = shape,
            Fill = brush,
            Stroke = brush,
            StrokeThickness = Outline(shape, side),
            StrokeLineJoin = PenLineJoin.Round,
            Stretch = Stretch.Uniform,
            Width = side,
            Height = side,
            SnapsToDevicePixels = true,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
    }

    /// Draws an icon of the set straight into a drawing, for a view that paints itself, such as the
    /// blocks of the shell. The side is a GlyphSize times the zoom of that view; the line is IconLine.
    public static void Paint(DrawingContext context, string key, double side, Brush brush, Point topLeft)
    {
        var shape = Shape(key);
        var bounds = shape.Bounds;
        var unit = side / Math.Max(bounds.Width, bounds.Height);
        var left = topLeft.X + ((side - (bounds.Width * unit)) / 2) - (bounds.Left * unit);
        var top = topLeft.Y + ((side - (bounds.Height * unit)) / 2) - (bounds.Top * unit);
        var outline = Math.Max(0, Tokens.Get<double>("IconLine") - unit);

        // The pen is drawn in the units of the icon, so its width is divided by the scale.
        context.PushTransform(new MatrixTransform(unit, 0, 0, unit, left, top));
        context.DrawGeometry(brush, outline > 0 ? new Pen(brush, outline / unit) { LineJoin = PenLineJoin.Round } : null, shape);
        context.Pop();
    }

    /// The width of the outline that makes a line of one grid unit as wide as IconLine.
    ///
    /// Stretch makes the shape fill the square, so one unit of the grid is the side divided by the
    /// larger side of the shape, not always by 24: the cross of the set is 17 units wide. A
    /// stretched shape keeps its outline unscaled and fits the shape and the outline together into
    /// the square, so unit = (side - outline) / extent. The outline grows the line by its whole
    /// width, so outline = line - unit. Both together give the unit below.
    private static double Outline(Geometry shape, double side)
    {
        var line = Tokens.Get<double>("IconLine");
        var extent = Math.Max(shape.Bounds.Width, shape.Bounds.Height);
        var unit = extent > 1 ? (side - line) / (extent - 1) : side;
        return Math.Max(0, line - unit);
    }

    private static Geometry Shape(string key)
    {
        if (Shapes.TryGetValue(key, out var known))
        {
            return known;
        }

        if (!IconSet.Paths.TryGetValue(key, out var data))
        {
            throw new ArgumentException($"No icon {key} in assets/icons.", nameof(key));
        }

        var shape = Geometry.Parse(data);
        shape.Freeze();
        Shapes[key] = shape;
        return shape;
    }
}

/// An icon of the set for a XAML page: the same Glyph, named by its key, size and tone.
sealed class GlyphIcon : Decorator
{
    private string _icon = "";
    private GlyphSize _size = GlyphSize.Small;
    private string _tone = "Ink";

    public string Icon
    {
        get => _icon;
        set
        {
            _icon = value;
            Redraw();
        }
    }

    public GlyphSize Size
    {
        get => _size;
        set
        {
            _size = value;
            Redraw();
        }
    }

    public string Tone
    {
        get => _tone;
        set
        {
            _tone = value;
            Redraw();
        }
    }

    private void Redraw() => Child = _icon.Length > 0 ? Glyph.Draw(_icon, _size, _tone) : null;
}
