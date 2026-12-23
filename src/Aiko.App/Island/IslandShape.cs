using System.Windows;
using System.Windows.Media;

namespace Aiko.App;

/// The shape of the island and of the slot it lands in: a box with its free corners cut at 45 degrees
/// (D-448). A side with no line lies on the edge of the screen, and the two corners there stay whole,
/// so the island reads as a part of the edge.
sealed class IslandShape : PixelBorder
{
    /// The line stands only at the free sides and along their cuts: the slot, an open contour.
    public bool Open { get; init; }

    /// The cut of a small plate at the edge of the screen (Keyline, CutSmall).
    internal static double Cut => Tokens.Get<double>("CutSmall");

    protected override void OnRender(DrawingContext drawingContext)
    {
        var grid = TakeGrid();
        var box = PixelBox(grid);
        var line = new Thickness(
            PixelGrid.Line(BorderThickness.Left, grid.ScaleX),
            PixelGrid.Line(BorderThickness.Top, grid.ScaleY),
            PixelGrid.Line(BorderThickness.Right, grid.ScaleX),
            PixelGrid.Line(BorderThickness.Bottom, grid.ScaleY));
        var cut = Math.Min(Cut, Math.Min(box.Width, box.Height) / 2);
        var inside = new Rect(
            box.Left + line.Left,
            box.Top + line.Top,
            Math.Max(0, box.Width - line.Left - line.Right),
            Math.Max(0, box.Height - line.Top - line.Bottom));

        // The cut of the inner edge is shorter, so the line is as thick along the cut as along a side.
        var thickness = new[] { line.Left, line.Top, line.Right, line.Bottom }.Max();
        var outer = Outline(box, line, cut);
        var inner = Outline(inside, line, Math.Max(0, cut - (thickness * (2 - Math.Sqrt(2)))));

        drawingContext.DrawGeometry(Background, null, Open ? outer : inner);
        var ring = new CombinedGeometry(GeometryCombineMode.Exclude, outer, inner);
        if (!Open)
        {
            drawingContext.DrawGeometry(BorderBrush, null, ring);
            return;
        }

        void Side(double thick, double left)
        {
            if (thick > 0)
            {
                drawingContext.PushClip(new RectangleGeometry(new Rect(left, box.Top, cut, box.Height)));
                drawingContext.DrawGeometry(BorderBrush, null, ring);
                drawingContext.Pop();
            }
        }

        Side(line.Left, box.Left);
        Side(line.Right, box.Right - cut);
    }

    /// The box with a cut at every corner between two sides that have a line.
    private static StreamGeometry Outline(Rect box, Thickness line, double cut)
    {
        var points = new List<Point>();
        void Corner(bool free, Point first, Point sharp, Point second) => points.AddRange(free ? [first, second] : [sharp]);

        var (l, t, r, b) = (box.Left, box.Top, box.Right, box.Bottom);
        Corner(line.Left > 0 && line.Top > 0, new(l, t + cut), new(l, t), new(l + cut, t));
        Corner(line.Top > 0 && line.Right > 0, new(r - cut, t), new(r, t), new(r, t + cut));
        Corner(line.Right > 0 && line.Bottom > 0, new(r, b - cut), new(r, b), new(r - cut, b));
        Corner(line.Bottom > 0 && line.Left > 0, new(l + cut, b), new(l, b), new(l, b - cut));

        var shape = new StreamGeometry();
        using (var context = shape.Open())
        {
            context.BeginFigure(points[0], isFilled: true, isClosed: true);
            context.PolyLineTo(points[1..], isStroked: false, isSmoothJoin: false);
        }

        shape.Freeze();
        return shape;
    }
}
