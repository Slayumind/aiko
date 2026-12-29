using System.Windows;
using System.Windows.Controls;
using Aiko.Core.Series;

namespace Aiko.App;

/// A screen of the series (DESIGN, «Экран — картинка и панель справа»): the picture on the left,
/// a hairline from top to bottom, and the panel on the right, 280 wide. A screen without a panel
/// (nothing selected in the Plan or on a deck, D-572) gives the picture the whole width. The panel
/// scrolls as a whole with the thin bar of the window, which stands in its right room and takes
/// no width from its text. The keys line goes under the split.
///
/// The hairline is a handle (D-560): a drag sets the width of the panel by the rule of
/// PaneWidths, each screen its own, kept in terminal.json; let go far to the right, the panel goes
/// away as Esc takes it. A double click on the line gives the default width again. The panel has no
/// key of its own: it comes with a selection and goes with Esc (D-595).
///
///     var split = new StageSplit(Pane.Plan, scene.Panes) { Stage = picture, Panel = page };
sealed class StageSplit : Grid
{
    private readonly Pane _pane;
    private readonly PaneMemory _memory;
    private readonly ContentControl _stage = new() { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly ScrollViewer _panel = new()
    {
        Focusable = false,
        Style = OfficeParts.StyleOf("OverlayScroll"),
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        HorizontalAlignment = HorizontalAlignment.Left,
    };

    /// The panel and its line. A split starts without a panel, so nothing stands at the right until
    /// one is given: the session screen gives it only on a click (D-590).
    private readonly Grid _side = new() { Visibility = Visibility.Collapsed };
    private readonly SlidingWidth _slide;
    private readonly PaneDivider _divider;
    private readonly Crossfade _stageFade;
    private readonly Crossfade _panelFade;
    private bool _fadeNext;

    /// The line stands over the side and not in it: the side clips what it slides, and where it starts
    /// between two pixels the clip would make the end of the line pale. The handle under it takes the mouse.
    private readonly Rule _line = new() { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
    private bool _panelOnly;

    public StageSplit(Pane pane, PaneMemory memory)
    {
        _pane = pane;
        _memory = memory;
        _slide = new SlidingWidth(_side);
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Children.Add(_stage);
        _stageFade = new Crossfade(this, column: 0);

        _side.Children.Add(_panel);
        _panelFade = new Crossfade(_side);
        _side.SizeChanged += (_, _) => ShowLine();
        SetColumn(_side, 1);
        Children.Add(_side);

        _divider = new PaneDivider(panelOnRight: true) { StartWidth = () => _side.ActualWidth };
        _divider.Dragging += width => Drag(width, dropped: false);
        _divider.Dropped += width => Drag(width, dropped: true);
        _divider.Reset += () =>
        {
            _memory.Save(_pane, PaneWidths.Default(_pane));
            Place(slide: true);
        };
        SetColumn(_divider, 1);
        Children.Add(_divider);
        SetColumn(_line, 1);
        Children.Add(_line);

        SizeChanged += (_, e) =>
        {
            if (e.WidthChanged)
            {
                Place(slide: false);
            }
        };
        Place(slide: false);
    }

    /// The picture: the chart, the columns of the plan, the list of the search.
    public UIElement? Stage
    {
        get => _stage.Content as UIElement;
        set
        {
            // A selection fades in over the old picture (D-566). A redraw after a change of the
            // files or the limits does not: on frequent writes it would flicker.
            if (_stage.Content is not null && _fadeNext)
            {
                _stageFade.Keep(_stage);
            }

            _stage.Content = value;
        }
    }

    /// The panel on the right, or null for none: then the side and its line are gone. It keeps no
    /// scroll of its own: a new panel starts from the top.
    public UIElement? Panel
    {
        get => _panel.Content as UIElement;
        set
        {
            if (_panel.Content is not null && value is not null && _fadeNext)
            {
                _panelFade.Keep(_panel);
            }

            _panel.Content = value;
            _panel.ScrollToTop();
            _side.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
            ShowLine();
            Place(slide: false);
        }
    }

    /// The line goes with the panel: folded, nothing is left at the right edge.
    private void ShowLine() => _line.Visibility = _side.Visibility == Visibility.Visible && !_panelOnly && _side.Width > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// The next picture and panel come from a selection of the owner: they fade in over the old ones.
    /// Every other redraw changes them at once.
    public void FadeNext()
    {
        _fadeNext = true;

        // The screen draws the selection at once, in this call; whatever comes later is a redraw.
        Dispatcher.BeginInvoke(() => _fadeNext = false, System.Windows.Threading.DispatcherPriority.Background);
    }

    /// For the checks: whether anything stands at the right, the panel or its line.
    internal bool SideShownForCheck => _side.Visibility == Visibility.Visible;

    /// The panel takes the whole width and the picture goes: a selection in a narrow window
    /// (DashSelection.PanelOnly). Esc, which clears the selection, brings the picture back.
    public bool PanelOnly
    {
        get => _panelOnly;
        set
        {
            if (_panelOnly == value)
            {
                return;
            }

            _panelOnly = value;
            _stage.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
            ShowLine();
            Place(slide: false);
        }
    }

    /// The scroll of the panel, for a screen that keeps its place when the panel is drawn again.
    public ScrollViewer PanelScroll => _panel;

    /// The line was let go far to the right: the panel goes away as Esc takes it (D-590, D-595).
    /// The screen clears what the panel showed.
    public event Action? Dismissed;

    /// As wide as its place, whatever stands in it: a panel alone on the stage would else hold the split at its
    /// old width when the window gets narrower, and its right side would be cut.
    protected override Size MeasureOverride(Size available)
    {
        var size = base.MeasureOverride(available);
        return new Size(Math.Min(size.Width, available.Width), size.Height);
    }

    private double Shown => PaneWidths.Shown(_pane, _memory.Saved(_pane), ActualWidth);

    /// The panel at its width, or folded; its content keeps the whole width while it slides.
    private void Place(bool slide)
    {
        var width = _panelOnly ? ActualWidth : Shown;
        _panel.Width = width;
        _divider.Visibility = Panel is null || _panelOnly ? Visibility.Collapsed : Visibility.Visible;
        _slide.To(width, slide);
    }

    private void Drag(double width, bool dropped)
    {
        var drop = PaneWidths.Dropped(width, ActualWidth);
        if (!dropped)
        {
            if (!drop.Folded)
            {
                _panel.Width = drop.Width;
            }

            _slide.To(drop.Width, slide: false);
            return;
        }

        if (drop.Folded)
        {
            Place(slide: false);
            Dismissed?.Invoke();
            return;
        }

        _memory.Save(_pane, drop.Width);
        Place(slide: false);
    }
}
