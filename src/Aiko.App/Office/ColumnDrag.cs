using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Aiko.App;

/// A row dragged between the columns of an Office screen and within one, as on Focus and the
/// Roadmap. After 6 pixels a copy of the row lifts off, tilted a little and with the shadow of
/// floating things, and follows the pointer; the row stays as a pale place, and a line shows where
/// the row will land. Let go, the screen is told the row, the column and the row it now stands
/// before. A press that does not move stays a click.
///
/// The copy and the line are drawn in a layer of the screen itself: the Office takes the place of
/// the terminal, so nothing of another window is over it.
sealed class ColumnDrag
{
    /// The numbers of RowDrag: the distance that starts a drag, the tilt and the pale place.
    private const double StartDistance = 6;
    private const double Tilt = -2;
    private const double PaleOpacity = 0.3;

    private readonly FrameworkElement _host;
    private readonly Canvas _layer = new() { IsHitTestVisible = false };
    private readonly List<(FrameworkElement Area, Panel Rows)> _columns = [];
    private readonly List<(FrameworkElement Row, int Id, int Column)> _rows = [];
    private readonly Rule _line = new() { Background = Tokens.Brush("Ink") };
    private (FrameworkElement Row, int Id, Func<FrameworkElement> Copy, Point From)? _press;
    private FrameworkElement? _copy;
    private Point _grab;
    private (int Column, int? Before)? _target;

    /// host: the screen; layer goes over all of it.
    public ColumnDrag(Panel host)
    {
        _host = host;
        Grid.SetRowSpan(_layer, 99);
        Grid.SetColumnSpan(_layer, 99);
        host.Children.Add(_layer);
        host.MouseMove += OnMove;
        host.MouseLeftButtonUp += OnUp;
        host.LostMouseCapture += (_, _) => End(drop: false);
    }

    /// A row was let go: its id, the column and the id of the row it now stands before, or null for
    /// the end of the column.
    public event Action<int, int, int?>? Dropped;

    /// The drag is over, dropped or not. The screen may draw itself again.
    public event Action? Ended;

    public bool Dragging => _copy is not null;

    public Canvas Layer => _layer;

    /// The screen is drawn anew: the old columns and rows are forgotten.
    public void Clear()
    {
        _columns.Clear();
        _rows.Clear();
    }

    /// area: the whole column, empty space too; rows: the panel the rows stand in, in their order.
    public void Column(FrameworkElement area, Panel rows) => _columns.Add((area, rows));

    /// A row of a column. A row that may not move gets only the click.
    public void Watch(FrameworkElement row, int id, int column, Action click, Func<FrameworkElement>? copy)
    {
        _rows.Add((row, id, column));
        row.PreviewMouseLeftButtonDown += (_, e) =>
            _press = e.ClickCount == 1 && !Dragging && copy is not null ? (row, id, copy, e.GetPosition(_host)) : null;
        row.MouseLeftButtonUp += (_, e) =>
        {
            if (!Dragging)
            {
                e.Handled = true;
                _press = null;
                click();
            }
        };
        row.MouseMove += (_, e) =>
        {
            if (_press is { } press && press.Id == id && !Dragging && e.LeftButton == MouseButtonState.Pressed
                && (e.GetPosition(_host) - press.From).Length >= StartDistance)
            {
                Start(press, e.GetPosition(press.Row));
            }
        };
    }

    private void Start((FrameworkElement Row, int Id, Func<FrameworkElement> Copy, Point From) press, Point grab)
    {
        _grab = grab;
        var copy = new PixelBorder
        {
            Width = press.Row.ActualWidth,
            Background = Tokens.Brush("Background"),
            BorderBrush = Tokens.Brush("Hairline"),
            BorderThickness = new Thickness(1),
            Effect = Tokens.FloatShadow,
            RenderTransform = new RotateTransform(Motion.IsOn ? Tilt : 0),
            Child = press.Copy(),
        };
        _copy = copy;
        _layer.Children.Add(copy);
        _layer.Children.Add(_line);
        _line.Visibility = Visibility.Collapsed;
        press.Row.Opacity = PaleOpacity;
        _host.CaptureMouse();
        Follow(Mouse.GetPosition(_host));
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        if (Dragging)
        {
            Follow(e.GetPosition(_host));
        }
    }

    private void OnUp(object sender, MouseButtonEventArgs e)
    {
        if (Dragging)
        {
            e.Handled = true;
            End(drop: true);
        }
    }

    private void Follow(Point at)
    {
        if (_copy is null || _press is not { } press)
        {
            return;
        }

        Canvas.SetLeft(_copy, at.X - _grab.X);
        Canvas.SetTop(_copy, at.Y - _grab.Y);

        _target = null;
        _line.Visibility = Visibility.Collapsed;
        for (var c = 0; c < _columns.Count; c++)
        {
            var (area, panel) = _columns[c];
            var corner = area.TranslatePoint(new Point(0, 0), _host);
            if (at.X < corner.X || at.X >= corner.X + area.ActualWidth)
            {
                continue;
            }

            var rows = _rows.Where(r => r.Column == c && r.Id != press.Id && r.Row.IsVisible).ToList();
            var lineY = panel.TranslatePoint(new Point(0, 0), _host).Y;
            int? before = null;
            foreach (var row in rows)
            {
                var top = row.Row.TranslatePoint(new Point(0, 0), _host).Y;
                if (at.Y < top + row.Row.ActualHeight / 2)
                {
                    before = row.Id;
                    lineY = top;
                    break;
                }

                lineY = top + row.Row.ActualHeight;
            }

            _target = (c, before);
            _line.Width = Math.Max(0, area.ActualWidth - 32);
            Canvas.SetLeft(_line, corner.X + 16);
            Canvas.SetTop(_line, Math.Round(lineY));
            _line.Visibility = Visibility.Visible;
            break;
        }
    }

    private void End(bool drop)
    {
        if (_copy is null || _press is not { } press)
        {
            return;
        }

        var target = _target;
        _layer.Children.Clear();
        _copy = null;
        _press = null;
        _target = null;
        press.Row.Opacity = 1;
        if (Mouse.Captured == _host)
        {
            _host.ReleaseMouseCapture();
        }

        if (drop && target is { } landed)
        {
            Dropped?.Invoke(press.Id, landed.Column, landed.Before);
        }

        Ended?.Invoke();
    }
}
