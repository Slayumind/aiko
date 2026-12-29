using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Aiko.App;

/// A mass (Keyline .kx-mass): a flat field of Pulse with a grain of square points and one corner
/// cut at 45 degrees. Aiko has one, on the last page of the first run (D-665): it is a feast, never a
/// message, and a problem is a strip of its state. The cut is Cut on every mass, whatever its size;
/// the lower right corner is cut, as is-shard-a. Words on a mass stand in a Hole.
///
/// The grain is built in pixels of the screen, so its squares stay sharp at 125 % and 150 % too.
internal sealed class Mass : Decorator
{
    private BitmapSource? _tile;
    private double _tileScale;

    /// A mass that says one word: low, with the same room around the letters and around their hole. A
    /// letter brings some room of its own at its sides, so the sides of the hole have HoleInset.
    public static Mass With(string word)
    {
        var (room, side) = (Tokens.Get<double>("Space10"), Tokens.Get<double>("HoleInset"));
        return new Mass
        {
            Child = new Hole
            {
                Child = new Head { Text = word, Trimmed = true },
                Margin = new Thickness(room),
                Padding = new Thickness(side, room, side, room),
            },
        };
    }

    protected override Size MeasureOverride(Size constraint)
    {
        Child?.Measure(constraint);
        return Child?.DesiredSize ?? default;
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        Child?.Arrange(new Rect(arrangeSize));
        return arrangeSize;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var size = new Size(ActualWidth, ActualHeight);
        if (size.Width <= 0 || size.Height <= 0)
        {
            return;
        }

        var shape = Shape(size, Tokens.Get<double>("Cut"));
        dc.DrawGeometry(Tokens.Brush("Pulse"), null, shape);
        dc.DrawGeometry(Grain(VisualTreeHelper.GetDpi(this).PixelsPerDip), null, shape);
    }

    /// The outline of a mass: a rectangle with its lower right corner cut by this much.
    public static Geometry Shape(Size size, double cut)
    {
        cut = Math.Min(cut, Math.Min(size.Width, size.Height));
        var figure = new PathFigure { StartPoint = new Point(0, 0), IsClosed = true, IsFilled = true };
        figure.Segments.Add(new PolyLineSegment(
            [
                new Point(size.Width, 0),
                new Point(size.Width, size.Height - cut),
                new Point(size.Width - cut, size.Height),
                new Point(0, size.Height),
            ], isStroked: false));
        var geometry = new PathGeometry([figure]);
        geometry.Freeze();
        return geometry;
    }

    /// The grain: in each square of Grain, its upper left and lower right quarters are Background,
    /// laid over the Pulse by GrainShare. The period is a whole number of pixels of the screen.
    private Brush Grain(double pixelsPerDip)
    {
        if (_tile is null || _tileScale != pixelsPerDip)
        {
            _tile = Tile(Pixels(Tokens.Get<double>("Grain"), pixelsPerDip), Tokens.Colour("BackgroundColor"));
            _tileScale = pixelsPerDip;
        }

        var period = _tile.PixelWidth / pixelsPerDip;
        var brush = new ImageBrush(_tile)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, period, period),
            ViewportUnits = BrushMappingMode.Absolute,
            Stretch = Stretch.Fill,
            Opacity = Tokens.Get<double>("GrainShare"),
        };
        RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.NearestNeighbor);
        brush.Freeze();
        return brush;
    }

    /// The period of the grain in pixels of the screen: even, so its two squares are equal.
    public static int Pixels(double grain, double pixelsPerDip) => Math.Max(2, (int)Math.Round(grain * pixelsPerDip / 2) * 2);

    private static BitmapSource Tile(int period, Color ground)
    {
        var half = period / 2;
        var pixels = new uint[period * period];
        var point = 0xFF000000u | ((uint)ground.R << 16) | ((uint)ground.G << 8) | ground.B;
        for (var y = 0; y < period; y++)
        {
            for (var x = 0; x < period; x++)
            {
                pixels[y * period + x] = (x < half) == (y < half) ? point : 0u;
            }
        }

        var tile = BitmapSource.Create(period, period, 96, 96, PixelFormats.Bgra32, null, pixels, period * 4);
        tile.Freeze();
        return tile;
    }
}

/// The place of words on a mass (Keyline .kx-hole): a block of OnPulse with Ink words, HoleInset
/// left and right of them and HoleInsetShort over and under.
internal sealed class Hole : PixelBorder
{
    public Hole()
    {
        Background = Tokens.Brush("OnPulse");
        Padding = new Thickness(
            Tokens.Get<double>("HoleInset"), Tokens.Get<double>("HoleInsetShort"),
            Tokens.Get<double>("HoleInset"), Tokens.Get<double>("HoleInsetShort"));
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Bottom;
    }
}
