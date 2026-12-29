using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Aiko.App;

/// The edge of a zone that scrolls sideways (Keyline .kx-scroll): a line of Muted, as thick as
/// RuleLine, along the left edge while something is hidden to the left, and along the right edge
/// while something is hidden to the right. With no scrollbar to see, the line says there is more.
internal sealed class ScrollEdges : Adorner
{
    private readonly ScrollViewer _scroll;

    private ScrollEdges(ScrollViewer scroll) : base(scroll)
    {
        _scroll = scroll;
        IsHitTestVisible = false;
        scroll.ScrollChanged += (_, _) => InvalidateVisual();
    }

    /// Puts the edges on a zone once it is in a window.
    public static void Attach(ScrollViewer scroll)
    {
        scroll.Loaded += (_, _) =>
        {
            var layer = AdornerLayer.GetAdornerLayer(scroll);
            if (layer is not null && (layer.GetAdorners(scroll) ?? []).OfType<ScrollEdges>().FirstOrDefault() is null)
            {
                layer.Add(new ScrollEdges(scroll));
            }
        };
    }

    /// Whether something is hidden before the start and past the end of the zone.
    public static (bool Start, bool End) More(double offset, double viewport, double extent) =>
        (offset > 1, offset + viewport < extent - 1);

    protected override void OnRender(DrawingContext dc)
    {
        var (start, end) = More(_scroll.HorizontalOffset, _scroll.ViewportWidth, _scroll.ExtentWidth);
        if (!start && !end)
        {
            return;
        }

        var grid = PixelGrid.Of(this);
        var line = PixelGrid.Line(Tokens.Get<double>("RuleLine"), grid.ScaleX);
        var height = _scroll.ViewportHeight > 0 ? _scroll.ViewportHeight : _scroll.ActualHeight;
        var brush = Tokens.Brush("Muted");
        if (start)
        {
            PixelGrid.Fill(dc, brush, new Rect(grid.SnapX(0), 0, line, height));
        }

        if (end)
        {
            PixelGrid.Fill(dc, brush, new Rect(grid.SnapX(_scroll.ViewportWidth) - line, 0, line, height));
        }
    }
}
