using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Aiko.Core.Office;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// Dragging a card between the columns and inside its group (D-468), the way the rows of sessions
/// are dragged (RowDrag): after 6 pixels the card lifts off, tilted a little and with a shadow, and
/// follows the pointer. The cards of its column close up behind it; where it would land, the cards
/// slide apart and a pale place stands in the gap. Let go, the copy glides into the gap. The card
/// stays in its release: the group it belongs to is the one it lands in.
///
/// The columns are virtual lists (D-487): only the rows on screen exist, and a row element may be
/// given another card when the list scrolls. So the slide is worked out by the place of a row in
/// its column, not by its pixels, and again for every row on each move.
sealed partial class OfficeDeckView
{
    /// The numbers of RowDrag: the distance that starts a drag, the tilt, the pale place, the slide
    /// of the other rows and the landing.
    private const double StartDistance = 6;
    private const double Tilt = -2;
    private const double PaleOpacity = 0.3;
    private static readonly Duration Slide = new(TimeSpan.FromMilliseconds(250));
    private static readonly Duration Landing = new(TimeSpan.FromMilliseconds(180));

    /// How near the edge of a list the pointer scrolls it.
    private const double EdgeRoom = 32;

    /// Room around the copy inside its popup, for the tilt and the shadow.
    private const double Room = 16;

    private readonly Popup _layer = new()
    {
        AllowsTransparency = true,
        Placement = PlacementMode.Relative,
        StaysOpen = true,
        IsHitTestVisible = false,
        Focusable = false,
    };

    /// The pale place in the gap, and the light over a column of another status whose group is not
    /// on screen: there is no gap to show then, only where the card goes.
    private readonly Rectangle _place = new() { Opacity = PaleOpacity, Visibility = Visibility.Collapsed };
    private readonly Border _lit = new() { Background = Tokens.Brush("HoverLayer"), Visibility = Visibility.Collapsed };

    private (BoardRow Row, FrameworkElement Face, Point From)? _press;
    private Drag? _drag;
    private bool _swallow;

    /// A card in the air: where it came from, where it would land, and where the pointer holds it.
    private sealed class Drag
    {
        public required BoardRow Row { get; init; }

        public required FrameworkElement Face { get; init; }

        public required Point Grab { get; init; }

        public required double Height { get; init; }

        /// The place of every row in its column, by the row itself.
        public required Dictionary<CardStatus, Dictionary<BoardRow, int>> Places { get; init; }

        /// The shift each row element was last sent to, and the row it showed then.
        public Dictionary<FrameworkElement, (BoardRow Row, double Y)> Aims { get; } = [];

        public CardStatus? To { get; set; }

        public int? Before { get; set; }

        /// The place in the column To that the card takes: the gap opens before it.
        public int? Gap { get; set; }

        public bool Landing { get; set; }
    }

    private void WireDrag()
    {
        _layer.PlacementTarget = _columns;
        _overlay.Children.Add(_lit);
        _overlay.Children.Add(_place);
        _overlay.Tag = this;
        _columns.MouseMove += OnMove;
        _columns.MouseLeftButtonUp += OnUp;
        _columns.LostMouseCapture += (_, _) => Land(drop: false);
    }

    /// True once for the click that ends a drag, so the card under the mouse does not open.
    private bool SwallowClick()
    {
        var swallow = _swallow;
        _swallow = false;
        return swallow;
    }

    private void Press(BoardRow row, FrameworkElement face, MouseButtonEventArgs e)
    {
        _swallow = false;
        _press = e.ClickCount == 1 && _drag is null ? (row, face, e.GetPosition(_columns)) : null;
    }

    /// For a picture of the checks: the card lifts off as if it were pressed in its middle and the
    /// pointer moved by this much, and stays there. False when the card is not on screen.
    internal bool Hold(int number, Vector by)
    {
        // The row is the one the card's face presses with, as a drag by the mouse gets it.
        if (_drag is not null || !_shown.TryGetValue(number, out var face) || face.ActualHeight == 0 || face.Tag is not BoardRow row)
        {
            return false;
        }

        var middle = face.TranslatePoint(new Point(face.ActualWidth / 2, face.ActualHeight / 2), _columns);
        Start((row, face, middle));
        Follow(middle + by);
        return true;
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        var pointer = e.GetPosition(_columns);
        if (_drag is null)
        {
            if (_press is { } press && e.LeftButton == MouseButtonState.Pressed && (pointer - press.From).Length >= StartDistance)
            {
                Start(press);
            }

            return;
        }

        if (!_drag.Landing)
        {
            Follow(pointer);
        }
    }

    private void Start((BoardRow Row, FrameworkElement Face, Point From) press)
    {
        _note = null;
        var face = press.Face;
        var top = face.TranslatePoint(new Point(0, 0), _columns);
        _drag = new Drag
        {
            Row = press.Row,
            Face = face,
            Grab = new Point(press.From.X - top.X, press.From.Y - top.Y),
            Height = face.ActualHeight,
            Places = _lists.ToDictionary(
                pair => pair.Key,
                pair => pair.Value.Rows.Select((row, at) => (row, at)).ToDictionary(x => x.row, x => x.at, (IEqualityComparer<BoardRow>)ReferenceEqualityComparer.Instance)),
        };

        var title = Text(press.Row.Card!.Title, "TextBody", "Ink", FontWeights.Normal);
        title.TextWrapping = TextWrapping.Wrap;
        var copy = new FloatingPanel
        {
            Width = face.ActualWidth,
            Height = face.ActualHeight,
            Padding = new Thickness(16, 6, 16, 6),
            Background = Tokens.Brush("Raised"),
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new RotateTransform(Motion.IsOn ? Tilt : 0),
            Child = title,
        };
        _layer.Child = new Border { Padding = new Thickness(Room), Background = Brushes.Transparent, LayoutTransform = PopupZoom.Of(_columns), Child = copy };
        MoveCopy(top.X, top.Y);
        _layer.IsOpen = true;

        _place.Fill = new VisualBrush(face) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top };
        _place.Width = face.ActualWidth;
        _place.Height = face.ActualHeight;
        _columns.CaptureMouse();
        Follow(press.From);
    }

    private void Follow(Point pointer)
    {
        var drag = _drag!;
        MoveCopy(pointer.X - drag.Grab.X, pointer.Y - drag.Grab.Y);
        var (to, before) = (drag.To, drag.Before);
        Aim(pointer);
        SlideRows(drag);
        ShowPlace(drag, glide: drag.To == to && drag.Before == before);
    }

    /// Finds where the card would land for the pointer: the column, and the card of its group it
    /// would stand before. As in RowDrag, the place is where the middle of the copy is: past every
    /// card of the group whose middle is above it, counted where the cards stand with the dragged
    /// one out of its column and no gap open. So the gap under the pointer does not move the place.
    private void Aim(Point pointer)
    {
        var drag = _drag!;
        var card = drag.Row.Card!;
        drag.To = null;
        drag.Before = null;
        drag.Gap = null;
        if (ColumnAt(pointer) is not { } column)
        {
            return;
        }

        ScrollNearEdge(column, pointer);
        var group = column.Rows.Where(r => r.Kind == BoardRowKind.Card && r.Group == drag.Row.Group && r.Card!.Number != card.Number)
            .Select(r => r.Card!.Number)
            .ToList();
        var middle = pointer.Y - drag.Grab.Y + (drag.Height / 2);
        var passed = -1;
        var first = -1;
        foreach (var (row, element) in BoardList.Realized(column.List))
        {
            var at = row.Kind == BoardRowKind.Card ? group.IndexOf(row.Card!.Number) : -1;
            if (at < 0)
            {
                continue;
            }

            first = first < 0 ? at : Math.Min(first, at);
            var top = Still(element) + Closed(drag, column.Status, row);
            if (middle > top + (element.ActualHeight / 2))
            {
                passed = Math.Max(passed, at);
            }
        }

        // No card of the group on screen above the middle: the place is before the first one on
        // screen, which is the first of the group when the list is not scrolled past it.
        var place = passed >= 0 ? passed + 1 : Math.Max(first, 0);
        drag.To = column.Status;
        drag.Before = place < group.Count ? group[place] : null;
        drag.Gap = GapIn(column, drag.Row.Group, drag.Before, card.Number);
    }

    /// How far a row stands up because the dragged card left its column.
    private static double Closed(Drag drag, CardStatus status, BoardRow row) =>
        status == drag.Row.Status && drag.Places[status].TryGetValue(row, out var at) && at > drag.Places[status][drag.Row] ? -drag.Height : 0;

    /// The place in a column the dragged card takes: the place of the card it stands before, or the
    /// one after the last card of its group; null when its group is not in the column.
    private static int? GapIn(Column column, int? group, int? before, int number)
    {
        var rows = column.Rows;
        if (before is { } next)
        {
            var at = rows.FindIndex(r => r.Card?.Number == next);
            return at >= 0 ? at : null;
        }

        var last = rows.FindLastIndex(r => r.Kind == BoardRowKind.Card && r.Group == group && r.Card!.Number != number);
        if (last >= 0)
        {
            return last + 1;
        }

        var head = rows.FindIndex(r => r.Kind == BoardRowKind.Group && r.Group == group);
        return head >= 0 ? head + 1 : null;
    }

    /// Every row on screen slides to where it stands with the dragged card out of its column and
    /// the gap opened where it lands. The dragged card itself is hidden: the pale place stands for it.
    private void SlideRows(Drag drag)
    {
        foreach (var (status, column) in _lists)
        {
            foreach (var (row, element) in BoardList.Realized(column.List))
            {
                if (ReferenceEquals(row, drag.Row))
                {
                    element.Opacity = drag.To is null ? PaleOpacity : 0;
                    SlideTo(drag, element, row, 0);
                    continue;
                }

                element.ClearValue(UIElement.OpacityProperty);
                if (!drag.Places[status].TryGetValue(row, out var at) || drag.To is null)
                {
                    SlideTo(drag, element, row, 0);
                    continue;
                }

                var closed = Closed(drag, status, row);
                var opened = status == drag.To && drag.Gap is { } gap && at >= gap ? drag.Height : 0;
                SlideTo(drag, element, row, closed + opened);
            }
        }
    }

    /// Sends a row element to a shift. A shift it already goes to is left alone; an element that
    /// now shows another row, after a scroll, takes its shift at once.
    private static void SlideTo(Drag drag, FrameworkElement element, BoardRow row, double y)
    {
        if (element.RenderTransform is not TranslateTransform shift)
        {
            element.RenderTransform = shift = new TranslateTransform();
        }

        var known = drag.Aims.TryGetValue(element, out var aim);
        if (known && ReferenceEquals(aim.Row, row) && aim.Y == y)
        {
            return;
        }

        drag.Aims[element] = (row, y);
        if (!Motion.IsOn || (known && !ReferenceEquals(aim.Row, row)))
        {
            shift.BeginAnimation(TranslateTransform.YProperty, null);
            shift.Y = y;
            return;
        }

        shift.BeginAnimation(TranslateTransform.YProperty, Motion.To(y, Slide, Motion.Standard));
    }

    /// The pale place stands in the gap when the gap is on screen. A column of another status whose
    /// group is not on screen lights up instead.
    private void ShowPlace(Drag drag, bool glide)
    {
        _lit.Visibility = Visibility.Collapsed;
        if (PlaceAt(drag) is not { } spot)
        {
            _place.Visibility = Visibility.Collapsed;
            if (drag.To is { } status && status != drag.Row.Status)
            {
                var root = _lists[status].Root;
                Canvas.SetLeft(_lit, root.TranslatePoint(new Point(0, 0), _columns).X);
                Canvas.SetTop(_lit, 0);
                _lit.Width = root.ActualWidth;
                _lit.Height = _columns.ActualHeight;
                _lit.Visibility = Visibility.Visible;
            }

            return;
        }

        Canvas.SetLeft(_place, spot.X);
        if (glide && _place.Visibility == Visibility.Visible && Motion.IsOn)
        {
            _place.BeginAnimation(Canvas.TopProperty, Motion.To(spot.Y, Slide, Motion.Standard));
        }
        else
        {
            _place.BeginAnimation(Canvas.TopProperty, null);
            Canvas.SetTop(_place, spot.Y);
        }

        _place.Visibility = Visibility.Visible;
    }

    /// The corner of the gap in the columns, worked out from a row next to it that is on screen and
    /// where that row is going; null when neither is on screen or the gap is out of the list.
    private Point? PlaceAt(Drag drag)
    {
        if (drag.To is not { } status || drag.Gap is not { } gap)
        {
            return null;
        }

        var column = _lists[status];
        double? top = null;
        foreach (var (row, element) in BoardList.Realized(column.List))
        {
            if (ReferenceEquals(row, drag.Row) || !drag.Places[status].TryGetValue(row, out var at) || !drag.Aims.TryGetValue(element, out var aim))
            {
                continue;
            }

            var still = Still(element);
            if (at == gap)
            {
                top = still + aim.Y - drag.Height;
                break;
            }

            if (at == gap - 1)
            {
                top = still + aim.Y + element.ActualHeight;
            }
        }

        var listTop = column.List.TranslatePoint(new Point(0, 0), _columns).Y;
        if (top is not { } y || y < listTop || y + drag.Height > listTop + column.List.ActualHeight)
        {
            return null;
        }

        return new Point(column.Root.TranslatePoint(new Point(0, 0), _columns).X, y);
    }

    /// The top of a row element in the columns where its list put it, without its slide. A slide
    /// set just now reaches the element only at the next layout, so its place on screen may still
    /// be the old one; the offset in its panel is always the place of the layout.
    private double Still(FrameworkElement element) =>
        (VisualTreeHelper.GetParent(element) is UIElement panel ? panel.TranslatePoint(new Point(0, 0), _columns).Y : 0)
        + VisualTreeHelper.GetOffset(element).Y;

    /// The card that follows this one in its group of the column, or null for the last one.
    private static int? NextInGroup(Column column, int number)
    {
        var group = column.Rows.FirstOrDefault(r => r.Card?.Number == number)?.Group;
        var cards = column.Rows.Where(r => r.Kind == BoardRowKind.Card && r.Group == group).Select(r => r.Card!.Number).ToList();
        var index = cards.IndexOf(number);
        return index >= 0 && index + 1 < cards.Count ? cards[index + 1] : null;
    }

    private Column? ColumnAt(Point pointer)
    {
        foreach (var column in _lists.Values)
        {
            var left = column.Root.TranslatePoint(new Point(0, 0), _columns).X;
            if (pointer.X >= left && pointer.X < left + column.Root.ActualWidth && pointer.Y >= 0 && pointer.Y <= _columns.ActualHeight)
            {
                return column;
            }
        }

        return null;
    }

    /// Near the top or the bottom edge of a list the list scrolls towards the pointer.
    private void ScrollNearEdge(Column column, Point pointer)
    {
        if (BoardList.Scroll(column.List) is not { } scroll)
        {
            return;
        }

        var top = column.List.TranslatePoint(new Point(0, 0), _columns).Y;
        var fromTop = pointer.Y - top;
        var fromBottom = top + column.List.ActualHeight - pointer.Y;
        if (fromTop < EdgeRoom)
        {
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset - (EdgeRoom - fromTop));
        }
        else if (fromBottom < EdgeRoom)
        {
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset + (EdgeRoom - fromBottom));
        }
    }

    private void OnUp(object sender, MouseButtonEventArgs e)
    {
        _press = null;
        if (_drag is not null)
        {
            e.Handled = true;
            _swallow = true;
            Land(drop: true);
        }
    }

    /// The copy glides into the gap, or back to its own place when the drag was lost or let go
    /// where the card cannot go, and goes; then the card is placed and the screen drawn again.
    private void Land(bool drop)
    {
        if (_drag is not { Landing: false } drag)
        {
            return;
        }

        drag.Landing = true;
        if (_columns.IsMouseCaptured)
        {
            _columns.ReleaseMouseCapture();
        }

        if (!drop)
        {
            drag.To = null;
            SlideRows(drag);
        }

        var target = drop ? PlaceAt(drag) : null;
        var home = drag.Face.TranslatePoint(new Point(0, 0), _columns);
        var spot = target ?? (drag.To is null ? home : (Point?)null);

        void Done()
        {
            _drag = null;
            _layer.IsOpen = false;
            _layer.Child = null;
            _place.Visibility = Visibility.Collapsed;
            _place.Fill = null;
            _lit.Visibility = Visibility.Collapsed;
            foreach (var element in drag.Aims.Keys)
            {
                element.RenderTransform = Transform.Identity;
                element.ClearValue(UIElement.OpacityProperty);
            }

            var card = drag.Row.Card!;
            if (drop && drag.To is { } status && (status != card.Status || drag.Before != NextInGroup(_lists[status], card.Number)))
            {
                Change(o => OfficeBoard.Drop(o, card.Number, status, drag.Before, OfficeStore.Now));
            }

            Refresh();
        }

        // A card let go over a column where its group is not on screen goes there without a glide.
        if (!Motion.IsOn || spot is not { } landing)
        {
            Done();
            return;
        }

        var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        var glide = new DoubleAnimation(landing.Y - Room, Landing) { EasingFunction = ease };
        glide.Completed += (_, _) => Done();
        _layer.BeginAnimation(Popup.HorizontalOffsetProperty, new DoubleAnimation(landing.X - Room, Landing) { EasingFunction = ease });
        _layer.BeginAnimation(Popup.VerticalOffsetProperty, glide);
        if (_layer.Child is Border { Child: FrameworkElement { RenderTransform: RotateTransform tilt } })
        {
            tilt.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, Landing));
        }
    }

    /// The copy at this place of the columns: the popup is wider by its room on every side.
    private void MoveCopy(double left, double top)
    {
        _layer.BeginAnimation(Popup.HorizontalOffsetProperty, null);
        _layer.BeginAnimation(Popup.VerticalOffsetProperty, null);
        _layer.HorizontalOffset = left - Room;
        _layer.VerticalOffset = top - Room;
    }
}
