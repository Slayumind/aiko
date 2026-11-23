using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core.Office;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// Dragging a card between the columns and inside its group (D-468), the way the rows of sessions
/// are dragged (RowDrag): after 6 pixels the card lifts off, tilted a little and with a shadow, and
/// follows the pointer; its row stays as a pale place. A line shows where it lands. The card stays
/// in its release: the group it belongs to is the one it lands in.
sealed partial class OfficeDeckView
{
    private const double StartDistance = 6;
    private const double Tilt = -2;
    private const double PaleOpacity = 0.3;

    /// How near the edge of a list the pointer scrolls it, and the most it scrolls per move.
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

    private readonly Rule _line = new() { Visibility = Visibility.Collapsed };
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

        public CardStatus? To { get; set; }

        public int? Before { get; set; }
    }

    private void WireDrag()
    {
        _layer.PlacementTarget = _columns;
        _line.Background = Tokens.Brush("Muted");
        _overlay.Children.Add(_lit);
        _overlay.Children.Add(_line);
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

        _layer.HorizontalOffset = pointer.X - _drag.Grab.X - Room;
        _layer.VerticalOffset = pointer.Y - _drag.Grab.Y - Room;
        Aim(pointer);
    }

    private void Start((BoardRow Row, FrameworkElement Face, Point From) press)
    {
        _note = null;
        var face = press.Face;
        var top = face.TranslatePoint(new Point(0, 0), _columns);
        _drag = new Drag { Row = press.Row, Face = face, Grab = new Point(press.From.X - top.X, press.From.Y - top.Y) };

        var title = Text(press.Row.Card!.Title, "TextBody", "Ink", FontWeights.Normal);
        title.TextWrapping = TextWrapping.Wrap;
        var copy = new FloatingPanel
        {
            Width = face.ActualWidth,
            Padding = new Thickness(16, 6, 16, 6),
            Background = Tokens.Brush("Raised"),
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new RotateTransform(Motion.IsOn ? Tilt : 0),
            Child = title,
        };
        _layer.Child = new Border { Padding = new Thickness(Room), Background = Brushes.Transparent, LayoutTransform = PopupZoom.Of(_columns), Child = copy };
        _layer.HorizontalOffset = top.X - Room;
        _layer.VerticalOffset = top.Y - Room;
        _layer.IsOpen = true;
        face.Opacity = PaleOpacity;
        _columns.CaptureMouse();
        Aim(press.From);
    }

    /// Finds where the card would land for the pointer and shows it: the column lights up when it
    /// is another one, and a line stands where the card goes in its group.
    private void Aim(Point pointer)
    {
        var drag = _drag!;
        var card = drag.Row.Card!;
        drag.To = null;
        drag.Before = null;
        _line.Visibility = Visibility.Collapsed;
        _lit.Visibility = Visibility.Collapsed;

        if (ColumnAt(pointer) is not { } column)
        {
            return;
        }

        ScrollNearEdge(column, pointer);
        var group = column.Rows.Where(r => r.Kind == BoardRowKind.Card && r.Group == drag.Row.Group && r.Card!.Number != card.Number)
            .Select(r => r.Card!.Number)
            .ToList();
        var at = BoardList.RowAt(column.List, _columns.TranslatePoint(pointer, column.List));
        int? before = null;
        var known = false;
        if (at is { Row: { Group: var g } row, Element: var element } && g == drag.Row.Group && row.Kind != BoardRowKind.Add)
        {
            known = true;
            if (row.Kind == BoardRowKind.Group)
            {
                before = group.Count > 0 ? group[0] : null;
            }
            else if (row.Card!.Number == card.Number)
            {
                // Over its own pale place: it stays where it is.
                before = column.Status == card.Status ? NextInGroup(column, card.Number) : null;
            }
            else
            {
                var upper = element.TranslatePoint(new Point(0, 0), _columns).Y + (element.ActualHeight / 2) > pointer.Y;
                var index = group.IndexOf(row.Card.Number);
                before = upper ? row.Card.Number : index + 1 < group.Count ? group[index + 1] : null;
            }
        }

        if (column.Status == card.Status && !known)
        {
            return;
        }

        drag.To = column.Status;
        drag.Before = before;
        if (column.Status != card.Status)
        {
            var left = column.Root.TranslatePoint(new Point(0, 0), _columns).X;
            Canvas.SetLeft(_lit, left);
            Canvas.SetTop(_lit, 0);
            _lit.Width = column.Root.ActualWidth;
            _lit.Height = _columns.ActualHeight;
            _lit.Visibility = Visibility.Visible;
        }

        ShowLine(column, before, group);
    }

    /// The line at the top of the card the dragged one lands above, or under the last card of its
    /// group, when that card is on screen.
    private void ShowLine(Column column, int? before, List<int> group)
    {
        var (target, bottom) = before is { } above ? (above, false) : group.Count > 0 ? (group[^1], true) : (-1, false);
        if (!_shown.TryGetValue(target, out var element) || !element.IsVisible || !column.List.IsAncestorOf(element))
        {
            return;
        }

        var at = element.TranslatePoint(new Point(0, bottom ? element.ActualHeight : 0), _columns);
        var listTop = column.List.TranslatePoint(new Point(0, 0), _columns).Y;
        if (at.Y < listTop || at.Y > listTop + column.List.ActualHeight)
        {
            return;
        }

        Canvas.SetLeft(_line, at.X + 16);
        Canvas.SetTop(_line, Math.Round(at.Y));
        _line.Width = Math.Max(0, element.ActualWidth - 32);
        _line.Visibility = Visibility.Visible;
    }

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

    /// The copy goes, the pale place comes back, and the card is placed where it was let go.
    private void Land(bool drop)
    {
        if (_drag is not { } drag)
        {
            return;
        }

        _drag = null;
        if (_columns.IsMouseCaptured)
        {
            _columns.ReleaseMouseCapture();
        }

        _layer.IsOpen = false;
        _layer.Child = null;
        _line.Visibility = Visibility.Collapsed;
        _lit.Visibility = Visibility.Collapsed;
        drag.Face.ClearValue(UIElement.OpacityProperty);

        var card = drag.Row.Card!;
        if (drop && drag.To is { } status && (status != card.Status || drag.Before != NextInGroup(_lists[status], card.Number)))
        {
            Change(o => OfficeBoard.Drop(o, card.Number, status, drag.Before, OfficeStore.Now));
        }

        Refresh();
    }
}
