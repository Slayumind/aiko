using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace Aiko.App;

/// The veil over what an open list covers (D-622): the page from the edge of the field on, the same
/// ground at the same strength as the light of a deck (Spotlight). It lies over the page and takes
/// no mouse, so nothing under it moves or is drawn again.
///
///     var veil = VeilUnder.Lay(field, above: false);   // everything under the field
///     veil?.Lift();
sealed class VeilUnder : Adorner
{
    /// Farther than any window: the layer cuts the veil at the edges of its page.
    private const double Far = 10_000;

    private readonly AdornerLayer _layer;
    private readonly bool _above;
    private readonly SolidColorBrush _shade = Spotlight.Veil();

    private VeilUnder(UIElement field, AdornerLayer layer, bool above)
        : base(field)
    {
        (_layer, _above) = (layer, above);
        IsHitTestVisible = false;
    }

    /// Null where the page has no layer to lie on.
    public static VeilUnder? Lay(UIElement field, bool above)
    {
        if (AdornerLayer.GetAdornerLayer(field) is not { } layer)
        {
            return null;
        }

        var veil = new VeilUnder(field, layer, above);
        layer.Add(veil);
        Spotlight.Fade(veil._shade, veiled: true, animate: true);
        return veil;
    }

    public void Lift() => _layer.Remove(this);

    protected override void OnRender(DrawingContext drawingContext)
    {
        var top = _above ? -Far : AdornedElement.RenderSize.Height;
        drawingContext.DrawRectangle(_shade, null, new Rect(-Far, top, 2 * Far, Far));
    }
}
