using System.Windows;
using System.Windows.Media;
using Aiko.Core;

namespace Aiko.App;

/// The slot on the edge where the island in hand will land (D-161): an open contour of Ink
/// on Scrim, with the cut corners of the island. The side at the screen edge is open, as the island has no line
/// there. It is only drawn: Aiko takes no picture of the screen.
///
/// The slot exists only while the island is in hand and never takes the focus or a click.
sealed class IslandSlot : Window
{
    private ScreenEdge? _edge;

    public IslandSlot()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
        IsHitTestVisible = false;
    }

    /// Raised the first time the slot shows. Both windows stay above everything, and the one shown
    /// last lies on top, so the island has to be lifted back over the slot.
    public event Action? Shown;

    /// Moves the slot to where the island would land. A new edge glides there; sliding along the
    /// same edge follows the mouse at once, which is what keeps it feeling attached.
    public void PlaceOn(Box box, ScreenEdge edge)
    {
        var glide = _edge is not null && _edge != edge && Motion.IsOn;
        if (_edge != edge)
        {
            _edge = edge;
            Content = Contour(edge);
        }

        Width = box.Width;
        Height = box.Height;

        if (glide)
        {
            BeginAnimation(LeftProperty, Motion.To(box.X, Motion.Screen, Motion.Standard));
            BeginAnimation(TopProperty, Motion.To(box.Y, Motion.Screen, Motion.Standard));
        }
        else
        {
            BeginAnimation(LeftProperty, null);
            BeginAnimation(TopProperty, null);
            Left = box.X;
            Top = box.Y;
        }

        if (!IsVisible)
        {
            Show();
            Shown?.Invoke();
        }
    }

    /// The shape of the landed island, with its line only at the free sides and along their cuts.
    internal static FrameworkElement Contour(ScreenEdge edge) => new IslandShape
    {
        Open = true,
        Background = Tokens.Brush("Scrim"),
        BorderBrush = Tokens.Brush("Ink"),
        BorderThickness = IslandPanel.FreeSides(edge),
    };
}
