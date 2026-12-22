using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Aiko.App;

/// A choice from a short list, drawn in Aiko's own look (D-168).
///
/// The standard ComboBox of Windows cannot take the motion language and looks like another app.
/// This one is a button that opens a small list below itself. It works from the keyboard: Enter,
/// Space, Down or F4 open it, the arrows move, Enter picks, Escape closes. A click anywhere else
/// closes it too.
///
/// The open list hangs on its field: they share one line, and no room is left between them. What
/// the list covers goes under the veil, for words that stick out from under its edge at full
/// strength read as if they lay on top (D-622).
sealed class DropDown : UserControl
{
    private readonly PixelBorder _button = new();
    private readonly TextBlock _chosen = new();
    private readonly RotateTransform _chevronTurn = new();
    private readonly Popup _popup = new();
    private readonly StackPanel _list = new();
    /// PageUp and PageDown move this many rows (Cherry Studio, research of 2026-10-26).
    private const int PageRows = 7;

    /// The room under the list for its shadow.
    private const double ShadowRoom = 12;

    private readonly FloatingPanel _listFrame = new() { BorderBrush = Tokens.Brush("Muted") };
    private readonly FrameworkElement _light = Hover.Light();
    private VeilUnder? _veil;
    private IReadOnlyList<string> _items = [];
    private IReadOnlyList<string> _short = [];
    private IReadOnlyDictionary<int, string> _headers = new Dictionary<int, string>();
    private int _selected = -1;
    private int _highlighted = -1;

    public DropDown()
    {
        Focusable = true;
        FocusVisualStyle = Widgets.FocusRing();
        Build();
        KeyDown += OnKeyDown;
        LostKeyboardFocus += (_, _) => Close();
    }

    /// Raised when the person picks an item, not when the code sets one.
    public event Action<int>? Picked;

    public IReadOnlyList<string> Items
    {
        get => _items;
        set
        {
            _items = value;
            _selected = Math.Clamp(_selected, -1, _items.Count - 1);
            Refresh();
        }
    }

    /// Shorter words for the chosen item on the button, in the order of Items: the list may say
    /// more to tell two items apart than the button needs. Empty: the button shows the item.
    public IReadOnlyList<string> Short
    {
        get => _short;
        set
        {
            _short = value;
            Refresh();
        }
    }

    /// Group titles in the open list, each above the item with its index. A title is not an
    /// item: it cannot be picked and the arrows step over it.
    public IReadOnlyDictionary<int, string> Headers
    {
        get => _headers;
        set
        {
            _headers = value;
            Refresh();
        }
    }

    public int SelectedIndex
    {
        get => _selected;
        set
        {
            _selected = Math.Clamp(value, -1, _items.Count - 1);
            Refresh();
        }
    }

    public bool IsOpen => _popup.IsOpen;

    /// The list with its line, for the check of how it hangs on the field.
    internal FrameworkElement List => _listFrame;

    /// Whether what lies under the list is veiled now.
    internal bool Veils => _veil is not null;

    private void Build()
    {
        var chevron = Marks.Chevron();
        chevron.Margin = new Thickness(8, 1, 0, 0);
        chevron.RenderTransformOrigin = new Point(0.5, 0.5);
        chevron.RenderTransform = _chevronTurn;

        _chosen.FontFamily = Tokens.Mono;
        _chosen.FontSize = Tokens.Get<double>("TextSmall");
        _chosen.Foreground = Brush("Ink");
        _chosen.VerticalAlignment = VerticalAlignment.Center;
        _chosen.TextTrimming = TextTrimming.CharacterEllipsis;

        var row = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(chevron, Dock.Right);
        row.Children.Add(chevron);
        row.Children.Add(_chosen);

        var face = new Grid();
        face.Children.Add(new Border { Padding = new Thickness(10, 0, 10, 0), Child = row });

        _button.Height = 30;
        // The look of a text field of the site: a quiet fill and a thin line (D-332).
        _button.Background = Brush("Background");
        _button.BorderBrush = Brush("Hairline");
        _button.BorderThickness = new Thickness(1);
        _button.Cursor = Cursors.Hand;
        _button.Child = face;
        // Under the mouse the chevron and the line of the field grow brighter (D-540), and they stay
        // so while the list is open: the two have one line.
        Hover.Brighten(_button, _light);
        _button.MouseEnter += (_, _) => Hover.Fade(_light, on: true);
        _button.MouseLeave += (_, _) => Hover.Fade(_light, on: IsOpen);
        // The list opens on the press, not the release, as native menus and Radix do: a press,
        // a slide to an item and a release picks it.
        _button.MouseLeftButtonDown += (_, e) =>
        {
            Focus();
            Toggle();
            e.Handled = true;
        };

        // The release of the same press lands outside the list, and a popup that closes on any
        // click outside would close at once (check of 2026-10-26). Open keeps the list until that
        // release; the list itself is another window, so a release on it is caught here.
        _listFrame.PreviewMouseLeftButtonUp += (_, _) => _popup.StaysOpen = false;

        _listFrame.Margin = new Thickness(0, 0, 0, ShadowRoom);
        _listFrame.Child = _list;

        // A press on the list bubbles to the page through the drop-down. A scroll viewer there,
        // as on every settings page, takes the keyboard focus on a press, the drop-down loses it
        // and closes, and the release that picks the item never comes. The press stops here.
        _listFrame.MouseLeftButtonDown += (_, e) => e.Handled = true;

        _popup.PlacementTarget = _button;

        // Our own place: the left edges meet, the list under the button, above it if there is no
        // room below. Bottom placement follows the "menus on the right" setting of Windows and can
        // land beside the button; a left edge of 0 lands on it whatever the units of the screen.
        _popup.Placement = PlacementMode.Custom;
        _popup.CustomPopupPlacementCallback = (popup, target, _) =>
            Places(popup, target, target.Height / _button.ActualHeight);

        // The list grows after it opened, when its rows are laid out. A nudge makes the popup
        // place itself again for the final size.
        _listFrame.SizeChanged += (_, _) =>
        {
            if (_popup.IsOpen)
            {
                _popup.HorizontalOffset += 0.01;
                _popup.HorizontalOffset -= 0.01;
            }
        };
        _popup.AllowsTransparency = true;
        _popup.StaysOpen = false;
        _popup.Child = _listFrame;
        _popup.Closed += (_, _) =>
        {
            _chevronTurn.BeginAnimation(RotateTransform.AngleProperty, Motion.To(0, Motion.Screen, Motion.Standard));
            Hover.Fade(_light, on: _button.IsMouseOver);
            _veil?.Lift();
            _veil = null;
        };

        var root = new Grid();
        root.Children.Add(_button);
        root.Children.Add(_popup);
        Content = root;

        Refresh();
    }

    /// Under the field, or over it when there is no room below; one line of the screen is shared.
    /// The sizes come in pixels of the screen, unit of them to one of ours.
    private static CustomPopupPlacement[] Places(Size list, Size field, double unit)
    {
        var line = Math.Max(1, Math.Round(unit));
        return
        [
            new CustomPopupPlacement(new Point(0, field.Height - line), PopupPrimaryAxis.Horizontal),
            new CustomPopupPlacement(new Point(0, line + (ShadowRoom * unit) - list.Height), PopupPrimaryAxis.Horizontal),
        ];
    }

    private void Toggle()
    {
        if (_popup.IsOpen)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    private void Open()
    {
        if (_items.Count == 0)
        {
            return;
        }

        _highlighted = Math.Max(_selected, 0);
        _listFrame.MinWidth = _button.ActualWidth;
        FillList();
        // Opened by a press: the list stays until that press is released anywhere in the window.
        var pressed = Mouse.LeftButton == MouseButtonState.Pressed;
        _popup.StaysOpen = pressed;
        if (pressed && Window.GetWindow(this) is { } window)
        {
            void Released(object sender, MouseButtonEventArgs e)
            {
                window.PreviewMouseLeftButtonUp -= Released;
                _popup.StaysOpen = false;
            }

            window.PreviewMouseLeftButtonUp += Released;
        }

        PopupZoom.Fit(_popup);
        Hover.Fade(_light, on: true);
        Motion.FadeIn(_listFrame);
        _popup.IsOpen = true;
        _veil = VeilUnder.Lay(_button, above: _listFrame.PointToScreen(default).Y < _button.PointToScreen(default).Y);
        _chevronTurn.BeginAnimation(RotateTransform.AngleProperty, Motion.To(180, Motion.Screen, Motion.Standard));
    }

    private void Close() => _popup.IsOpen = false;

    private void Pick(int index)
    {
        Close();
        if (index < 0 || index >= _items.Count)
        {
            return;
        }

        var changed = index != _selected;
        _selected = index;
        Refresh();
        if (changed)
        {
            Picked?.Invoke(index);
        }
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter or Key.Space when _popup.IsOpen:
                Pick(_highlighted);
                break;
            case Key.Enter or Key.Space or Key.F4:
            case Key.Down when !_popup.IsOpen:
                Open();
                break;
            case Key.Down:
                Highlight(Math.Min(_highlighted + 1, _items.Count - 1));
                break;
            case Key.Up when _popup.IsOpen:
                Highlight(Math.Max(_highlighted - 1, 0));
                break;
            case Key.Home when _popup.IsOpen:
                Highlight(0);
                break;
            case Key.End when _popup.IsOpen:
                Highlight(_items.Count - 1);
                break;
            case Key.PageUp when _popup.IsOpen:
                Highlight(Math.Max(_highlighted - PageRows, 0));
                break;
            case Key.PageDown when _popup.IsOpen:
                Highlight(Math.Min(_highlighted + PageRows, _items.Count - 1));
                break;
            case Key.Escape when _popup.IsOpen:
                Close();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void Highlight(int index)
    {
        _highlighted = index;
        FillList();
    }

    private void FillList()
    {
        _list.Children.Clear();
        for (var i = 0; i < _items.Count; i++)
        {
            if (_headers.TryGetValue(i, out var header))
            {
                _list.Children.Add(Header(header, first: i == 0));
            }

            _list.Children.Add(Item(i));
        }
    }

    private static TextBlock Header(string text, bool first) => new()
    {
        Text = text,
        FontFamily = Tokens.Mono,
        FontSize = Tokens.Get<double>("TextTiny"),
        Foreground = Tokens.Brush("Muted"),
        Margin = new Thickness(FloatingList.Inset, first ? 4 : 10, FloatingList.Inset, 4),
    };

    private Border Item(int index)
    {
        var text = new TextBlock
        {
            Text = _items[index],
            FontFamily = Tokens.Mono,
            FontSize = Tokens.Get<double>("TextSmall"),
            Foreground = Brush(index == _selected ? "Ink" : "Muted"),
            VerticalAlignment = VerticalAlignment.Center,
        };

        var tick = Glyph.Draw("check", GlyphSize.Small, "Ink");
        tick.Margin = new Thickness(12, 0, 0, 0);
        tick.Visibility = index == _selected ? Visibility.Visible : Visibility.Hidden;

        var row = new DockPanel();
        DockPanel.SetDock(tick, Dock.Right);
        row.Children.Add(tick);
        row.Children.Add(text);

        var item = FloatingList.Row(row);
        item.Background = index == _highlighted ? Brush("Raised") : Brushes.Transparent;

        // Only a pointer that moves lights a row: a still one under a list that changed keeps the
        // row of the keyboard.
        item.MouseMove += (_, _) =>
        {
            if (_highlighted == index || !PointerTrail.Moved(item))
            {
                return;
            }

            _highlighted = index;
            foreach (var other in _list.Children.OfType<Border>())
            {
                other.Background = ReferenceEquals(other, item) ? Brush("Raised") : Brushes.Transparent;
            }
        };
        item.MouseLeftButtonUp += (_, _) => Pick(index);
        Motion.SetPress(item, true);
        return item;
    }

    private void Refresh()
    {
        _chosen.Text = _selected < 0 || _selected >= _items.Count ? ""
            : _selected < _short.Count ? _short[_selected]
            : _items[_selected];
        if (_popup.IsOpen)
        {
            FillList();
        }
    }

    private Brush Brush(string key) => Tokens.Brush(key);
}
