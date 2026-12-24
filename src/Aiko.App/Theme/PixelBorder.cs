using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Aiko.App;

/// A Border whose fill and lines stand on whole pixels at every zoom. It lays out like any Border:
/// the same thickness, padding and child. Every frame and hairline of the window is one of these,
/// because a plain Border turns a thin line into a blurred one at 115 and 130% (D-447).
internal class PixelBorder : Border
{
    private PixelGrid _drawnOn;

    public PixelBorder()
    {
        SnapsToDevicePixels = false;
        PixelWatch.Follow(this, RedrawWhenMoved);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var grid = TakeGrid();
        var box = PixelBox(grid);
        var (left, top, right, bottom) = (box.Left, box.Top, box.Right, box.Bottom);

        var line = BorderThickness;
        var (lineLeft, lineRight) = (PixelGrid.Line(line.Left, grid.ScaleX), PixelGrid.Line(line.Right, grid.ScaleX));
        var (lineTop, lineBottom) = (PixelGrid.Line(line.Top, grid.ScaleY), PixelGrid.Line(line.Bottom, grid.ScaleY));
        var width = right - left;
        var height = bottom - top;

        if (Background is { } fill)
        {
            PixelGrid.Fill(drawingContext, fill, new Rect(
                left + lineLeft,
                top + lineTop,
                Math.Max(0, width - lineLeft - lineRight),
                Math.Max(0, height - lineTop - lineBottom)));
        }

        if (BorderBrush is not { } brush)
        {
            return;
        }

        void Side(double thickness, Rect shape)
        {
            if (thickness > 0)
            {
                PixelGrid.Fill(drawingContext, brush, shape);
            }
        }

        // The sides meet without overlapping, so a see-through line keeps one strength at the corners.
        Side(lineTop, new Rect(left, top, width, lineTop));
        Side(lineBottom, new Rect(left, bottom - lineBottom, width, lineBottom));
        Side(lineLeft, new Rect(left, top + lineTop, lineLeft, Math.Max(0, height - lineTop - lineBottom)));
        Side(lineRight, new Rect(right - lineRight, top + lineTop, lineRight, Math.Max(0, height - lineTop - lineBottom)));
    }

    /// The pixels under the border now. It draws again when they are no longer the same.
    protected PixelGrid TakeGrid() => _drawnOn = PixelGrid.Of(this);

    /// The box the border fills, from pixel to pixel: its edges are rounded to the nearest pixel, and
    /// it is at least one pixel each way.
    protected virtual Rect PixelBox(PixelGrid grid)
    {
        var left = grid.SnapX(0);
        var top = grid.SnapY(0);
        var right = Math.Max(grid.SnapX(ActualWidth), left + grid.OnePixelX);
        var bottom = Math.Max(grid.SnapY(ActualHeight), top + grid.OnePixelY);
        return new Rect(left, top, right - left, bottom - top);
    }

    private void RedrawWhenMoved()
    {
        if (PixelGrid.Of(this) != _drawnOn)
        {
            InvalidateVisual();
        }
    }
}
