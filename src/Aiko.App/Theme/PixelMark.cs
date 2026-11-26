using System.Windows;
using System.Windows.Media;

namespace Aiko.App;

/// A mark drawn by hand where the icon set has no twin: a chevron, the two bars of "waits", a
/// speaker (D-506). Its line is one pixel of the screen, the line of the frames, and it stays one
/// pixel when the mark is drawn larger. Each point of the mark moves to the centre of its pixel, so
/// a straight line covers one row of pixels and is not spread over two at 125%.
internal sealed class PixelMark : PixelElement
{
    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(Geometry), typeof(PixelMark),
        new FrameworkPropertyMetadata(Geometry.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(PixelMark),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public Geometry Data
    {
        get => (Geometry)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public Brush? Stroke
    {
        get => (Brush?)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// As large as the shape from the corner of the mark, with half a line around it, like a Path.
    protected override Size MeasureOverride(Size availableSize)
    {
        if (Data.IsEmpty())
        {
            return default;
        }

        var half = Tokens.Get<double>("IconLine") / 2;
        var bounds = Data.Bounds;
        return new Size(Math.Max(0, bounds.Right + half), Math.Max(0, bounds.Bottom + half));
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (Data.IsEmpty() || Stroke is null)
        {
            return;
        }

        var grid = Grid();
        var pen = new Pen(Stroke, PixelGrid.Line(Tokens.Get<double>("IconLine"), grid.ScaleY))
        {
            StartLineCap = PenLineCap.Square,
            EndLineCap = PenLineCap.Square,
            LineJoin = PenLineJoin.Miter,
        };
        drawingContext.DrawGeometry(null, pen, OnPixels(Data, grid));
    }

    /// A copy of the shape whose points stand on the centres of pixels. The control points of a
    /// curve stay where they are: only the ends of a line have to meet the pixels.
    internal static PathGeometry OnPixels(Geometry data, PixelGrid grid)
    {
        var shape = PathGeometry.CreateFromGeometry(data);
        foreach (var figure in shape.Figures)
        {
            var lastBefore = figure.StartPoint;
            figure.StartPoint = grid.Centre(figure.StartPoint);
            var last = figure.StartPoint;
            foreach (var segment in figure.Segments)
            {
                var endBefore = EndOf(segment, lastBefore);

                // A whole circle is an arc that ends a hair before its start. On one pixel both ends
                // would be the same point, and an arc between one point and itself is not drawn. The
                // end keeps its small step from the start, so the circle turns the same way.
                if (segment is ArcSegment arc && grid.Centre(arc.Point) == last)
                {
                    arc.Point = last + (arc.Point - lastBefore);
                }
                else if (segment is ArcSegment moved)
                {
                    moved.Point = grid.Centre(moved.Point);
                    moved.Size = KeepShape(moved.Size, endBefore - lastBefore, moved.Point - last);
                }
                else
                {
                    MoveEnds(segment, grid);
                }

                (lastBefore, last) = (endBefore, EndOf(segment, last));
            }
        }

        return shape;
    }

    /// The radius of an arc grows or shrinks with the line between its ends. When the ends move to
    /// the pixels, a half circle of radius 4 can get ends 7.8 apart at 115%; with the old radius the
    /// arc bulged past a half, and the "working" circle turned into an oval.
    private static Size KeepShape(Size size, Vector chordBefore, Vector chordAfter)
    {
        var before = chordBefore.Length;
        if (before == 0)
        {
            return size;
        }

        var ratio = chordAfter.Length / before;
        return new Size(size.Width * ratio, size.Height * ratio);
    }

    private static void MoveEnds(PathSegment segment, PixelGrid grid)
    {
        switch (segment)
        {
            case LineSegment line:
                line.Point = grid.Centre(line.Point);
                break;
            case PolyLineSegment lines:
                MoveEvery(lines.Points, 1, grid);
                break;
            case QuadraticBezierSegment quadratic:
                quadratic.Point2 = grid.Centre(quadratic.Point2);
                break;
            case PolyQuadraticBezierSegment quadratics:
                MoveEvery(quadratics.Points, 2, grid);
                break;
            case BezierSegment bezier:
                bezier.Point3 = grid.Centre(bezier.Point3);
                break;
            case PolyBezierSegment beziers:
                MoveEvery(beziers.Points, 3, grid);
                break;
        }
    }

    private static Point EndOf(PathSegment segment, Point before) => segment switch
    {
        LineSegment line => line.Point,
        ArcSegment arc => arc.Point,
        QuadraticBezierSegment quadratic => quadratic.Point2,
        BezierSegment bezier => bezier.Point3,
        PolyLineSegment { Points.Count: > 0 } lines => lines.Points[^1],
        PolyQuadraticBezierSegment { Points.Count: > 0 } quadratics => quadratics.Points[^1],
        PolyBezierSegment { Points.Count: > 0 } beziers => beziers.Points[^1],
        _ => before,
    };

    /// In a list of points that are grouped by curve, the last point of each group is its end.
    private static void MoveEvery(PointCollection points, int group, PixelGrid grid)
    {
        for (var i = group - 1; i < points.Count; i += group)
        {
            points[i] = grid.Centre(points[i]);
        }
    }
}
