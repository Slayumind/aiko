using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Aiko.App;

/// The sizes an icon of the window can have (D-506). List is the icon at the start of a line of
/// a list in the day screens, the deck icons there (14 in the mockups).
enum GlyphSize
{
    Small = 12,
    List = 14,
    Medium = 16,
    Large = 20,
}

/// The one way the window draws an icon of the set (D-506).
///
/// An icon of the set is a filled shape on a 24 grid whose lines are one unit wide, so at 16 its
/// line would be 0.67 px and at 12 only half a pixel. Glyph gives the shape an outline of its own
/// colour that brings the line to the IconLine token: one pixel of the screen at 100, 125 and 150%,
/// the same line the window is drawn with. A line of one layout unit would be 1.25 px at 125% and
/// spread over two pixels, so an icon looked bolder than the hand marks beside it. A size or a
/// thickness typed as a number anywhere else is what the design system test refuses.
static class Glyph
{
    private static readonly Dictionary<string, Geometry> Shapes = new(StringComparer.Ordinal);

    /// True when the set has an icon with this name, such as the icon a deck keeps.
    public static bool Has(string key) => IconSet.Paths.ContainsKey(key);

    public static GlyphMark Draw(string key, GlyphSize size, string tone) => Draw(key, size, Tokens.Brush(tone));

    public static GlyphMark Draw(string key, GlyphSize size, Brush brush) => new(Shape(key), (double)size)
    {
        Brush = brush,
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Center,
    };

    /// A shape of the user's set kept among the tokens, such as the gear, drawn as an icon of the set.
    public static GlyphMark Draw(Geometry shape, GlyphSize size, string tone) => new(shape, (double)size)
    {
        Brush = Tokens.Brush(tone),
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Center,
    };

    /// Draws an icon of the set straight into a drawing, for a view that paints itself, such as the
    /// blocks of the shell. The side is a GlyphSize times the zoom of that view, in layout units;
    /// scale is the pixels of the screen in one layout unit.
    public static void Paint(DrawingContext context, string key, double side, Brush brush, Point topLeft, double scale) =>
        Paint(context, Shape(key), side, brush, topLeft, PixelGrid.Line(Tokens.Get<double>("IconLine"), scale));

    /// Draws the shape in the square at topLeft with a line of this width in layout units. One unit
    /// of the grid is the side divided by the larger side of the shape, not always by 24: the cross
    /// of the set is 17 units wide. The outline grows each line by its whole width, so the shape
    /// with its outline fills the square when unit = (side - line) / (extent - 1), and the outline
    /// that brings a line of one unit to the wanted line is line - unit.
    internal static void Paint(DrawingContext context, Geometry shape, double side, Brush brush, Point topLeft, double line)
    {
        var bounds = shape.Bounds;
        var extent = Math.Max(bounds.Width, bounds.Height);
        var unit = extent > 1 ? (side - line) / (extent - 1) : side;
        var outline = Math.Max(0, line - unit);
        var left = topLeft.X + ((side - (bounds.Width * unit)) / 2) - (bounds.Left * unit);
        var top = topLeft.Y + ((side - (bounds.Height * unit)) / 2) - (bounds.Top * unit);

        // The pen is drawn in the units of the icon, so its width is divided by the scale.
        context.PushTransform(new MatrixTransform(unit, 0, 0, unit, left, top));
        context.DrawGeometry(brush, outline > 0 ? new Pen(brush, outline / unit) { LineJoin = PenLineJoin.Round } : null, shape);
        context.Pop();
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

/// One icon of the set on the screen. Its square starts on a whole pixel and its line is one pixel
/// at the zoom it is drawn at, so it draws again when it moves or the zoom changes.
internal sealed class GlyphMark : PixelElement
{
    public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(
        nameof(Brush), typeof(Brush), typeof(GlyphMark),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly Geometry _shape;
    private readonly double _side;

    public GlyphMark(Geometry shape, double side)
    {
        _shape = shape;
        _side = side;
    }

    /// The colour of the icon. A brush that is not frozen may be animated, as the hover of a button does.
    public Brush? Brush
    {
        get => (Brush?)GetValue(BrushProperty);
        set => SetValue(BrushProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => new(_side, _side);

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (Brush is not { } brush)
        {
            return;
        }

        var grid = Grid();
        var corner = new Point(grid.SnapX(0), grid.SnapY(0));
        Glyph.Paint(drawingContext, _shape, _side, brush, corner, PixelGrid.Line(Tokens.Get<double>("IconLine"), grid.ScaleY));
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
