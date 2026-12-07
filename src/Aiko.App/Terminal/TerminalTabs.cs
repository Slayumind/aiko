using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Aiko.App;

/// The one row of tabs in the title bar (D-535): the environments, a line from top to bottom, and the
/// sections of the Office. One soft background moves to the chosen tab, wherever it is in the row.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
sealed class TerminalTabs
{
    /// The background slides to the chosen tab in this time. The names change their colour over
    /// the time of every hover (Motion.Hover), the fade the whole window takes (D-540).
    private static readonly Duration Slide = new(TimeSpan.FromMilliseconds(240));

    /// The names whose colour is still on its way, by tab. The tabs are drawn again on every event;
    /// a new name takes the brush that is already moving, so the fade does not jump.
    private readonly Dictionary<string, SolidColorBrush> _fading = [];

    private readonly StackPanel _row = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Stretch };
    private readonly TranslateTransform _backShift = new();
    private readonly Border _back;
    private string? _chosen;
    private bool _sliding;

    public TerminalTabs()
    {
        _back = new Border
        {
            // From the top edge of the window down to the bottom of the bar: the line under the bar
            // is drawn over its last pixel.
            Background = Tokens.Brush("Raised"),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Stretch,
            RenderTransform = _backShift,
            Opacity = 0,
        };
        Root.Children.Add(_back);
        Root.Children.Add(_row);
        Root.ClipToBounds = true;

        // The numbers in the tabs change their widths: the background follows, without a slide.
        _row.SizeChanged += (_, _) =>
        {
            Place(_selected, slide: false);

            // A mark that unfolds can use up the room: the tabs give way as it grows.
            if (_row.ActualWidth > Root.MaxWidth)
            {
                Refit?.Invoke();
            }
        };
    }

    private int _selected = -1;
    /// The key of the line between the environments and the Office.
    public const string CutKey = "cut";

    private IReadOnlyList<TitleTab> _shown = [];

    public Grid Root { get; } = new() { VerticalAlignment = VerticalAlignment.Stretch };

    /// Asked after the tabs are drawn anew, so the panel can say how much room they have.
    public Action? Refit { get; set; }

    /// The tabs in their order. chosen is the key of the selected one; when it changes, the
    /// background slides there and the two names trade their colours.
    public void Show(IReadOnlyList<TitleTab> tabs, int selected, string chosen)
    {
        var before = _chosen;
        var moved = before is not null && before != chosen;
        _chosen = chosen;
        _selected = selected;
        _shown = tabs;
        _row.Children.Clear();
        foreach (var tab in tabs)
        {
            _row.Children.Add(tab.Element);
            if (tab.Label is not { } label)
            {
                continue;
            }

            if (moved && Motion.IsOn && (tab.Key == chosen || tab.Key == before))
            {
                Recolour(tab.Key, label, tab.Key == chosen ? "Muted" : "Ink");
                Relight(tab, label);
            }
            else if (_fading.TryGetValue(tab.Key, out var brush))
            {
                label.Foreground = brush;
                Relight(tab, label);
            }
        }

        // The tabs have their sizes only after layout.
        Root.Dispatcher.BeginInvoke(() =>
        {
            Refit?.Invoke();
            Place(selected, moved);
        }, DispatcherPriority.Loaded);
    }

    /// The name took a brush of its own, so the hover of the tab follows that brush now: bound to
    /// the brush it had, the hover lit only the percent beside the name (D-540).
    private static void Relight(TitleTab tab, TextBlock label)
    {
        if (tab.Light is { } light)
        {
            Hover.Brighten(label, light);
        }
    }

    /// The name goes from the colour it had to the one its tab gives it now (Muted and Ink), on a
    /// brush of its own: the brushes of the palette are frozen and cannot change.
    private void Recolour(string key, TextBlock label, string from)
    {
        var to = ((SolidColorBrush)label.Foreground).Color;
        var brush = new SolidColorBrush(((SolidColorBrush)Tokens.Brush(from)).Color);
        label.Foreground = brush;
        _fading[key] = brush;
        var fade = new ColorAnimation(to, Motion.Or0(Motion.Hover)) { EasingFunction = Motion.Standard };
        fade.Completed += (_, _) =>
        {
            if (_fading.TryGetValue(key, out var current) && ReferenceEquals(current, brush))
            {
                _fading.Remove(key);
            }
        };
        brush.BeginAnimation(SolidColorBrush.ColorProperty, fade);
    }

    /// The tabs that fit in this width. The sections and the chosen tab always stay. The tabs of
    /// other environments give way from the end: first they keep only their name, then they go,
    /// when a large zoom or a long name leaves too little room; they come back when there is room
    /// again. When the chosen name is too wide even then, it ends with an ellipsis.
    public void Fit(double room)
    {
        if (room <= 0 || _row.Children.Count == 0)
        {
            return;
        }

        // Whatever the text measures, the tabs never reach the buttons after them.
        Root.MaxWidth = room;

        var label = _selected >= 0 && _selected < _shown.Count && _shown[_selected].Environment ? _shown[_selected].Label : null;
        if (label is not null)
        {
            label.MaxWidth = double.PositiveInfinity;
            label.TextTrimming = TextTrimming.CharacterEllipsis;

            // A tab keeps the size it measured while the name was cut: the parts between the name
            // and the tab have to measure again to see the whole name.
            for (DependencyObject? part = label; part is UIElement element && !ReferenceEquals(part, _row); part = VisualTreeHelper.GetParent(part))
            {
                element.InvalidateMeasure();
            }
        }

        var widths = new double[_row.Children.Count];
        for (var at = 0; at < widths.Length; at++)
        {
            var tab = _row.Children[at];
            tab.Visibility = Visibility.Visible;
            _shown[at].Bare?.Invoke(false);
            widths[at] = Width(tab);
        }

        var used = widths.Sum();
        var others = Enumerable.Range(0, widths.Length).Reverse().Where(at => at != _selected && _shown[at].Environment).ToList();
        foreach (var at in others.TakeWhile(_ => used > room))
        {
            _shown[at].Bare?.Invoke(true);
            var bare = Width(_row.Children[at]);
            used -= widths[at] - bare;
            widths[at] = bare;
        }

        foreach (var at in others.TakeWhile(_ => used > room))
        {
            _row.Children[at].Visibility = Visibility.Collapsed;
            used -= widths[at];
        }

        if (used > room && label is not null)
        {
            label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            label.MaxWidth = Math.Max(0, label.DesiredSize.Width - (used - room));
        }
    }

    private static double Width(UIElement tab)
    {
        tab.InvalidateMeasure();
        tab.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return tab.DesiredSize.Width;
    }

    /// A place on the row moved to the edge of a screen pixel. PixelGrid counts the scale of the
    /// screen with the zoom of the window (D-384).
    private double ToWholePixel(double x, bool up)
    {
        var grid = PixelGrid.Of(Root);
        var device = grid.OriginX + (x * grid.ScaleX);
        var whole = up ? Math.Ceiling(device - 1e-6) : Math.Floor(device + 1e-6);
        return (whole - grid.OriginX) / grid.ScaleX;
    }

    private void Place(int selected, bool slide)
    {
        // Nothing of the row is chosen, as on the search: the ground goes.
        if (selected < 0)
        {
            _back.BeginAnimation(UIElement.OpacityProperty, null);
            _back.Opacity = 0;
            return;
        }

        if (selected >= _row.Children.Count || _row.Children[selected] is not FrameworkElement tab || tab.ActualWidth == 0)
        {
            return;
        }

        // The edges go out to whole pixels: at 150% a tab may start in the middle of a pixel, and
        // a half lit pixel stood between the ground and the cut as a thin dark seam (D-541).
        var left = tab.TranslatePoint(new Point(0, 0), Root).X;
        var right = left + tab.ActualWidth - tab.Margin.Right;

        // The cut is 1 unit wide and draws one pixel: at 150%, rounded, its room is 2 pixels and
        // the second stayed dark before the tab after it. The ground of that tab starts under the
        // cut, and the cut draws its line over it.
        var underCut = selected > 0 && _shown[selected - 1].Key == CutKey && _row.Children[selected - 1] is FrameworkElement;
        if (underCut)
        {
            left = ((FrameworkElement)_row.Children[selected - 1]).TranslatePoint(new Point(0, 0), Root).X;
        }

        // Under the cut the ground starts at the pixel of its line, never on the pixel before it.
        var x = ToWholePixel(left, up: underCut);
        var width = ToWholePixel(right, up: true) - x;
        if (!slide || !Motion.IsOn || _back.Opacity == 0)
        {
            // A redraw while the background slides lets the slide finish.
            if (_sliding)
            {
                return;
            }

            _backShift.BeginAnimation(TranslateTransform.XProperty, null);
            _back.BeginAnimation(FrameworkElement.WidthProperty, null);
            _backShift.X = x;
            _back.Width = width;
            _back.Opacity = 1;
            return;
        }

        _sliding = true;
        var move = Motion.To(x, Slide, Motion.Standard);
        move.Completed += (_, _) =>
        {
            _sliding = false;

            // The tab may have changed its width while the background was on its way.
            Place(_selected, slide: false);
        };
        _backShift.BeginAnimation(TranslateTransform.XProperty, move);
        _back.BeginAnimation(FrameworkElement.WidthProperty, Motion.To(width, Slide, Motion.Standard));
    }
}

/// One tab of the row: its element, the name in it whose colour follows the choice (null for an
/// icon or the line), its key, and whether it is an environment, which may give way in a small room.
/// Bare(true) leaves only the name of an environment, Bare(false) brings its numbers back.
sealed record TitleTab(FrameworkElement Element, TextBlock? Label, string Key, bool Environment, Action<bool>? Bare = null, UIElement? Light = null);
