using System.Windows;
using System.Windows.Media;

namespace Aiko.App;

/// Where an element stands on the pixels of the screen. The window can be zoomed to 115 or 130%, so
/// a width of 1 in layout is not one pixel, and a normal border turns into a blurred line (D-447).
internal readonly record struct PixelGrid(double OriginX, double OriginY, double ScaleX, double ScaleY)
{
    public double OnePixelX => 1 / ScaleX;

    public double OnePixelY => 1 / ScaleY;

    public static PixelGrid Of(Visual visual)
    {
        var top = visual;
        while (VisualTreeHelper.GetParent(top) is Visual parent)
        {
            top = parent;
        }

        var dpi = VisualTreeHelper.GetDpi(visual);
        if (ReferenceEquals(top, visual))
        {
            return new PixelGrid(0, 0, dpi.DpiScaleX, dpi.DpiScaleY);
        }

        var toTop = visual.TransformToAncestor(top);
        var origin = toTop.Transform(new Point(0, 0));
        var right = toTop.Transform(new Point(1, 0));
        var down = toTop.Transform(new Point(0, 1));
        return new PixelGrid(
            origin.X * dpi.DpiScaleX,
            origin.Y * dpi.DpiScaleY,
            (right.X - origin.X) * dpi.DpiScaleX,
            (down.Y - origin.Y) * dpi.DpiScaleY);
    }

    /// The nearest place in layout units that falls exactly on a pixel.
    public double SnapX(double x) => (Nearest(OriginX + (x * ScaleX)) - OriginX) / ScaleX;

    public double SnapY(double y) => (Nearest(OriginY + (y * ScaleY)) - OriginY) / ScaleY;

    /// The nearest edge of a pixel, a half always to the next one. The edge two parts share comes to each of
    /// them with its own error of floating point, and at a half they must not choose different pixels.
    private static double Nearest(double place) => Math.Floor(place + 0.5 + Tiny);

    private const double Tiny = 1e-6;

    /// The edge of a pixel at this height or the first one above it, and the first one below. A height that is
    /// a whole pixel in floating point stays where it is.
    public double PixelUp(double y) => (Math.Floor(OriginY + (y * ScaleY) + Tiny) - OriginY) / ScaleY;

    public double PixelDown(double y) => (Math.Ceiling(OriginY + (y * ScaleY) - Tiny) - OriginY) / ScaleY;

    /// The nearest centre of a pixel, in layout units. A line of one pixel through it covers that
    /// pixel and nothing beside it.
    public Point Centre(Point point) => new(
        (Math.Floor(OriginX + (point.X * ScaleX)) + 0.5 - OriginX) / ScaleX,
        (Math.Floor(OriginY + (point.Y * ScaleY)) + 0.5 - OriginY) / ScaleY);

    /// A line of this thickness in layout units as a whole number of pixels, at least one. A half
    /// rounds down, so the line of 1 is one pixel at 100, 125 and 150%, as the window is drawn
    /// (D-506). It grows to two pixels only from 175%.
    public static double Line(double thickness, double scale)
    {
        scale = Math.Abs(scale);
        return thickness <= 0 ? 0 : Math.Max(1, Math.Round(thickness * scale, MidpointRounding.ToZero)) / scale;
    }

    /// A guideline puts the first edge on a whole pixel, and the size keeps the second edge there.
    public static void Fill(DrawingContext context, Brush? brush, Rect shape)
    {
        context.PushGuidelineSet(new GuidelineSet([shape.Left], [shape.Top]));
        context.DrawRectangle(brush, null, shape);
        context.Pop();
    }
}

/// An element that draws straight lines on whole pixels. When layout moves it, it draws again,
/// because the old lines would no longer fall on the pixels.
internal abstract class PixelElement : FrameworkElement
{
    private PixelGrid _drawnOn;

    protected PixelElement()
    {
        SnapsToDevicePixels = false;
        PixelWatch.Follow(this, RedrawWhenMoved);
    }

    protected PixelGrid Grid()
    {
        _drawnOn = PixelGrid.Of(this);
        return _drawnOn;
    }

    protected static void FillOnPixels(DrawingContext context, Brush? brush, Rect shape) =>
        PixelGrid.Fill(context, brush, shape);

    private void RedrawWhenMoved()
    {
        if (PixelGrid.Of(this) != _drawnOn)
        {
            InvalidateVisual();
        }
    }
}
