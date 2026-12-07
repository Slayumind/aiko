using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Aiko.App;

/// The hairline between a picture and its side panel as a handle (D-560): a strip 7 px wide over
/// the line, with the cursor of a width under the mouse. A drag gives the width the panel would
/// have, a double click asks for the default width.
///
///     var divider = new PaneDivider(panelOnRight: true) { StartWidth = () => panel.ActualWidth };
///     divider.Dragging += width => ...;
sealed class PaneDivider : Border
{
    private const double Grip = 7;

    private readonly bool _panelOnRight;
    private double _startX;
    private double _startWidth;

    public PaneDivider(bool panelOnRight)
    {
        _panelOnRight = panelOnRight;
        Width = Grip;
        Background = Brushes.Transparent;
        Cursor = Cursors.SizeWE;
        HorizontalAlignment = panelOnRight ? HorizontalAlignment.Left : HorizontalAlignment.Right;

        // Half of the strip over the picture, half over the panel: the line is in its middle.
        var half = Math.Floor(Grip / 2);
        Margin = panelOnRight ? new Thickness(-half, 0, 0, 0) : new Thickness(0, 0, -half, 0);
    }

    /// The width of the panel when a drag starts.
    public Func<double> StartWidth { get; init; } = () => 0;

    /// The line moves: the width the panel would have now.
    public event Action<double>? Dragging;

    /// The line was let go at this width.
    public event Action<double>? Dropped;

    /// A double click on the line: back to the default width.
    public event Action? Reset;

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (e.ClickCount == 2)
        {
            Reset?.Invoke();
            return;
        }

        _startX = X(e);
        _startWidth = StartWidth();
        CaptureMouse();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (IsMouseCaptured)
        {
            Dragging?.Invoke(WidthAt(e));
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!IsMouseCaptured)
        {
            return;
        }

        e.Handled = true;
        var width = WidthAt(e);
        ReleaseMouseCapture();
        Dropped?.Invoke(width);
    }

    /// The panel grows as the line moves away from its side.
    private double WidthAt(MouseEventArgs e)
    {
        var moved = X(e) - _startX;
        return _startWidth + (_panelOnRight ? -moved : moved);
    }

    /// Measured against the window, which does not move while the line does.
    private double X(MouseEventArgs e) => e.GetPosition(Window.GetWindow(this)).X;
}
