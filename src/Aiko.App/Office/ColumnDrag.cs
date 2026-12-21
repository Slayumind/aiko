using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Aiko.App;

/// A row dragged between the columns of an Office screen and within one, as on Focus and the
/// Roadmap, the way the sessions are dragged (RowDrag): after 6 pixels a copy of the row lifts off,
/// tilted a little and with a shadow, and follows the pointer. The rows of its column close up
/// behind it; in the column under the pointer the rows slide apart where it will land, and a pale
/// place stands in that gap. Let go, the copy glides into the gap, and the screen is told the row,
/// the column and the row it now stands before. A press that does not move stays a click.
///
/// The places of all rows are taken when the drag starts, in the coordinates of their own column,
/// so a column that scrolls under the pointer keeps them right. The copy and the pale place are
/// drawn in a layer of the screen itself: the Office takes the place of the terminal, so nothing
/// of another window is over it.
sealed class ColumnDrag
{
    /// The numbers of every drag are in Motion: DragStart, DragTilt, DragPale, Slide, and the landing over Expand with Glide.

    /// How near the top or the bottom of a column the pointer scrolls it.
    private const double EdgeRoom = 32;

    private readonly FrameworkElement _host;
    private readonly Canvas _layer = new() { IsHitTestVisible = false };
    private readonly List<(FrameworkElement Area, Panel Rows)> _columns = [];
    private readonly List<(FrameworkElement Row, int Id, int Column, Func<FrameworkElement> Copy)> _rows = [];
    private (FrameworkElement Row, int Id, int Column, Func<FrameworkElement> Copy, Point From)? _press;
    private Drag? _drag;

    /// host: the screen; layer goes over all of it.
    public ColumnDrag(Panel host)
    {
        _host = host;
        Grid.SetRowSpan(_layer, 99);
        Grid.SetColumnSpan(_layer, 99);

        // The checks find the drag of a screen by its layer, to hold a row in the air for a picture.
        _layer.Tag = this;
        host.Children.Add(_layer);
        host.MouseMove += OnMove;
        host.MouseLeftButtonUp += OnUp;
        host.LostMouseCapture += (_, _) => Land(drop: false);
    }

    /// A row was let go: its id, the column and the id of the row it now stands before, or null for
    /// the end of the column.
    public event Action<int, int, int?>? Dropped;

    /// The drag is over, dropped or not, and the copy has landed. The screen may draw itself again.
    public event Action? Ended;

    public bool Dragging => _drag is not null;

    public Canvas Layer => _layer;

    /// The screen is drawn anew: the old columns and rows are forgotten.
    public void Clear()
    {
        _columns.Clear();
        _rows.Clear();
    }

    /// area: the whole column, empty space too; rows: the panel the rows stand in, in their order.
    public void Column(FrameworkElement area, Panel rows) => _columns.Add((area, rows));

    /// A row of a column that moves; copy draws it in the air. A row that may not move, such as a
    /// shipped release, is not given to the drag: the screen gives it the click alone.
    public void Watch(FrameworkElement row, int id, int column, Action click, Func<FrameworkElement> copy)
    {
        _rows.Add((row, id, column, copy));
        row.PreviewMouseLeftButtonDown += (_, e) =>
            _press = e.ClickCount == 1 && !Dragging ? (row, id, column, copy, e.GetPosition(_host)) : null;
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
                && (e.GetPosition(_host) - press.From).Length >= Motion.DragStart)
            {
                Start(press);
            }
        };
    }

    /// For a picture of the checks: the row lifts off as if it were pressed in its middle and the
    /// pointer moved by this much, and stays there. False when the drag has no such row.
    internal bool Hold(int id, Vector by)
    {
        if (Dragging || _rows.FirstOrDefault(r => r.Id == id) is not { Row: { } row, Copy: { } copy } found)
        {
            return false;
        }

        var middle = row.TranslatePoint(new Point(row.ActualWidth / 2, row.ActualHeight / 2), _host);
        Start((row, id, found.Column, copy, middle));
        if (_drag is null)
        {
            return false;
        }

        Follow(middle + by);
        return true;
    }

    /// One element of a column panel: a row or anything between rows, such as the name of a group,
    /// with its place in the panel when the drag started.
    private sealed record Item(FrameworkElement Element, double Top, double Height);

    /// A row in the air: where it came from and where it would land now.
    private sealed class Drag
    {
        public required FrameworkElement Row { get; init; }

        public required int Id { get; init; }

        public required int From { get; init; }

        public required int FromIndex { get; init; }

        public required double Height { get; init; }

        public required Point Grab { get; init; }

        public required FrameworkElement Copy { get; init; }

        public required FrameworkElement Place { get; init; }

        public required List<List<Item>> Items { get; init; }

        public (int Column, int? Before, double Gap)? Target { get; set; }

        public bool Landing { get; set; }
    }

    private void Start((FrameworkElement Row, int Id, int Column, Func<FrameworkElement> Copy, Point From) press)
    {
        var items = _columns.Select(column => Items(column.Rows)).ToList();
        var fromIndex = items[press.Column].FindIndex(item => item.Element == press.Row);
        if (fromIndex < 0)
        {
            return;
        }

        var row = press.Row;
        var corner = row.TranslatePoint(new Point(0, 0), _host);
        var padding = row is Border framed ? framed.Padding : new Thickness(0);
        var copy = new FloatingPanel
        {
            Width = row.ActualWidth,
            Height = row.ActualHeight,
            Padding = padding,
            Background = Tokens.Brush("Raised"),
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new RotateTransform(Motion.IsOn ? Motion.DragTilt : 0),
            Child = press.Copy(),
        };
        var place = new Border
        {
            Width = row.ActualWidth,
            Height = row.ActualHeight,
            Padding = padding,
            Opacity = Motion.DragPale,
            Child = press.Copy(),
            Visibility = Visibility.Collapsed,
        };

        InputManager.Current.PreProcessInput += OnKey;
        _drag = new Drag
        {
            Row = row,
            Id = press.Id,
            From = press.Column,
            FromIndex = fromIndex,
            Height = items[press.Column][fromIndex].Height,
            Grab = new Point(press.From.X - corner.X, press.From.Y - corner.Y),
            Copy = copy,
            Place = place,
            Items = items,
        };

        foreach (var item in items.SelectMany(column => column))
        {
            item.Element.RenderTransform = new TranslateTransform();
        }

        _layer.Children.Add(place);
        _layer.Children.Add(copy);
        row.Opacity = 0;
        _host.CaptureMouse();
        Follow(Mouse.GetPosition(_host));
    }

    /// The elements of a panel that are on screen, with their places in the panel; the rows of a
    /// deck that the column of decks lights together (VeiledGroup, D-595) are taken one by one.
    private static List<Item> Items(Panel panel)
    {
        var rows = new List<Item>();
        Add(panel.Children);
        return rows;

        void Add(UIElementCollection children)
        {
            foreach (var child in children.OfType<FrameworkElement>().Where(child => child.Visibility == Visibility.Visible))
            {
                if (child is VeiledGroup group)
                {
                    Add(group.Rows.Children);
                    continue;
                }

                var top = child.TranslatePoint(new Point(0, 0), panel).Y - child.Margin.Top;
                rows.Add(new Item(child, top, child.ActualHeight + child.Margin.Top + child.Margin.Bottom));
            }
        }
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        if (_drag is { Landing: false })
        {
            Follow(e.GetPosition(_host));
        }
    }

    /// Esc while a row is in the air puts it back where it came from: the keyboard stays with the
    /// screen during a drag, so the drag hears the key before anyone else does.
    private void OnKey(object sender, PreProcessInputEventArgs e)
    {
        if (e.StagingItem.Input is KeyEventArgs { Handled: false } key && key.RoutedEvent == Keyboard.PreviewKeyDownEvent
            && InputKeys.IsKey(key.Key, Aiko.Core.Series.InputAction.Back) && Keyboard.Modifiers == ModifierKeys.None && Dragging)
        {
            key.Handled = true;
            Land(drop: false);
        }
    }

    private void OnUp(object sender, MouseButtonEventArgs e)
    {
        _press = null;
        if (Dragging)
        {
            e.Handled = true;
            Land(drop: true);
        }
    }

    private void Follow(Point at)
    {
        var drag = _drag!;
        Canvas.SetLeft(drag.Copy, at.X - drag.Grab.X);
        Canvas.SetTop(drag.Copy, at.Y - drag.Grab.Y);

        var target = TargetAt(at, drag);
        if (target != drag.Target)
        {
            var sameColumn = drag.Target?.Column == target?.Column;
            drag.Target = target;
            SlideRows(drag);
            ShowPlace(drag, sameColumn);
        }
    }

    /// The column under the pointer, the row the dragged one would stand before, and the top of the
    /// gap in the panel. The place is where the middle of the copy is: past every row whose middle
    /// is above it, counted with the dragged row out of its column.
    private (int Column, int? Before, double Gap)? TargetAt(Point at, Drag drag)
    {
        for (var c = 0; c < _columns.Count; c++)
        {
            var (area, panel) = _columns[c];
            var corner = area.TranslatePoint(new Point(0, 0), _host);
            if (at.X < corner.X || at.X >= corner.X + area.ActualWidth)
            {
                continue;
            }

            ScrollNearEdge(panel, at);
            var middle = at.Y - drag.Grab.Y + (drag.Height / 2) - panel.TranslatePoint(new Point(0, 0), _host).Y;
            var ids = _rows.Where(r => r.Column == c).Select(r => r.Row).ToHashSet();
            var items = drag.Items[c];
            double? end = null;
            for (var i = 0; i < items.Count; i++)
            {
                if (c == drag.From && i == drag.FromIndex)
                {
                    continue;
                }

                var top = Closed(drag, c, i);
                if (!ids.Contains(items[i].Element))
                {
                    continue;
                }

                if (middle < top + (items[i].Height / 2))
                {
                    return (c, IdOf(items[i].Element), top);
                }

                end = top + items[i].Height;
            }

            return (c, null, end ?? 0);
        }

        return null;
    }

    private int? IdOf(FrameworkElement element) => _rows.First(r => r.Row == element).Id;

    /// The top of an element of a column with the dragged row taken out of it.
    private static double Closed(Drag drag, int column, int index) =>
        drag.Items[column][index].Top - (column == drag.From && index > drag.FromIndex ? drag.Height : 0);

    /// Every element slides to where it stands with the dragged row out of its column and the gap
    /// opened where it lands.
    private static void SlideRows(Drag drag)
    {
        for (var c = 0; c < drag.Items.Count; c++)
        {
            for (var i = 0; i < drag.Items[c].Count; i++)
            {
                if (c == drag.From && i == drag.FromIndex)
                {
                    continue;
                }

                var closed = Closed(drag, c, i);
                var opened = drag.Target is { } target && target.Column == c && closed >= target.Gap ? drag.Height : 0;
                SlideTo(drag.Items[c][i].Element, closed - drag.Items[c][i].Top + opened);
            }
        }
    }

    private static void SlideTo(FrameworkElement element, double y)
    {
        if (element.RenderTransform is not TranslateTransform shift)
        {
            return;
        }

        if (!Motion.IsOn)
        {
            shift.BeginAnimation(TranslateTransform.YProperty, null);
            shift.Y = y;
            return;
        }

        shift.BeginAnimation(TranslateTransform.YProperty, Motion.To(y, Motion.Screen, Motion.Standard));
    }

    /// The pale place stands in the gap: it glides inside a column and jumps to another one. With no
    /// column under the pointer it is gone, and the rows close up.
    private void ShowPlace(Drag drag, bool glide)
    {
        if (PlaceAt(drag) is not { } spot)
        {
            drag.Place.Visibility = Visibility.Collapsed;
            return;
        }

        var (area, _) = _columns[drag.Target!.Value.Column];
        drag.Place.Width = area.ActualWidth;
        Canvas.SetLeft(drag.Place, spot.X);
        if (glide && drag.Place.Visibility == Visibility.Visible && Motion.IsOn)
        {
            drag.Place.BeginAnimation(Canvas.TopProperty, Motion.To(spot.Y, Motion.Screen, Motion.Standard));
        }
        else
        {
            drag.Place.BeginAnimation(Canvas.TopProperty, null);
            Canvas.SetTop(drag.Place, spot.Y);
        }

        drag.Place.Visibility = Visibility.Visible;
    }

    /// The corner of the gap on the screen, or null when there is no target.
    private Point? PlaceAt(Drag drag)
    {
        if (drag.Target is not { } target)
        {
            return null;
        }

        var (area, panel) = _columns[target.Column];
        var left = area.TranslatePoint(new Point(0, 0), _host).X;
        return new Point(left, panel.TranslatePoint(new Point(0, 0), _host).Y + target.Gap);
    }

    /// Near the top or the bottom edge of a column that scrolls, it scrolls towards the pointer.
    private void ScrollNearEdge(Panel panel, Point at)
    {
        if (VisualTreeHelper.GetParent(panel) is not DependencyObject parent || Scroller(parent) is not { } scroll)
        {
            return;
        }

        var top = scroll.TranslatePoint(new Point(0, 0), _host).Y;
        var fromTop = at.Y - top;
        var fromBottom = top + scroll.ActualHeight - at.Y;
        if (fromTop >= 0 && fromTop < EdgeRoom)
        {
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset - (EdgeRoom - fromTop));
        }
        else if (fromBottom >= 0 && fromBottom < EdgeRoom)
        {
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset + (EdgeRoom - fromBottom));
        }
    }

    private static ScrollViewer? Scroller(DependencyObject? element)
    {
        while (element is not null and not ScrollViewer)
        {
            element = VisualTreeHelper.GetParent(element);
        }

        return element as ScrollViewer;
    }

    /// The copy glides into the gap, or back where it came from when the drag was lost, and goes;
    /// then the drop is told and the screen may draw itself again.
    private void Land(bool drop)
    {
        if (_drag is not { Landing: false } drag)
        {
            return;
        }

        drag.Landing = true;
        _press = null;
        if (Mouse.Captured == _host)
        {
            _host.ReleaseMouseCapture();
        }

        if (!drop || drag.Target is null)
        {
            drag.Target = null;
            drop = false;
            SlideBack(drag);
        }

        var spot = drop ? PlaceAt(drag)!.Value : drag.Row.TranslatePoint(new Point(0, 0), _host);
        void Done()
        {
            _layer.Children.Remove(drag.Copy);
            _layer.Children.Remove(drag.Place);
            foreach (var item in drag.Items.SelectMany(column => column))
            {
                item.Element.RenderTransform = Transform.Identity;
            }

            drag.Row.ClearValue(UIElement.OpacityProperty);

            // The screen holds still until the drop is told: drawn anew in between, the rows would
            // jump back to their old places for a moment.
            if (drop && drag.Target is { } target)
            {
                Dropped?.Invoke(drag.Id, target.Column, target.Before);
            }

            _drag = null;
            InputManager.Current.PreProcessInput -= OnKey;
            Ended?.Invoke();
        }

        if (!Motion.IsOn)
        {
            Done();
            return;
        }

        var ease = Motion.Glide;
        var glide = new DoubleAnimation(spot.Y, Motion.Screen) { EasingFunction = ease };
        glide.Completed += (_, _) => Done();
        drag.Copy.BeginAnimation(Canvas.LeftProperty, new DoubleAnimation(spot.X, Motion.Screen) { EasingFunction = ease });
        drag.Copy.BeginAnimation(Canvas.TopProperty, glide);
        if (drag.Copy.RenderTransform is RotateTransform tilt)
        {
            tilt.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, Motion.Screen));
        }
    }

    /// A lost drag: every row slides back, the pale place goes.
    private static void SlideBack(Drag drag)
    {
        drag.Place.Visibility = Visibility.Collapsed;
        foreach (var item in drag.Items.SelectMany(column => column))
        {
            SlideTo(item.Element, 0);
        }
    }
}
