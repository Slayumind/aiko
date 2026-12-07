using System.Windows;
using System.Windows.Controls;

namespace Aiko.App;

/// A screen of the series (DESIGN, «Экран — картинка и панель справа»): the picture on the left,
/// a hairline from top to bottom, and the panel on the right, 280 wide. Without a selection the
/// panel is the summary of the screen; with one, only the list of what is selected. The panel
/// scrolls as a whole with the thin bar of the window, which stands in its right room and takes
/// no width from its text. The keys line goes under the split.
///
///     var split = new StageSplit { Stage = picture, Panel = summary };
///     var screen = new DockPanel();
///     DockPanel.SetDock(keys, Dock.Bottom);
///     screen.Children.Add(keys);
///     screen.Children.Add(split);
sealed class StageSplit : Grid
{
    public const double PanelWidth = 280;

    private readonly ContentControl _stage = new() { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly ScrollViewer _panel = new()
    {
        Focusable = false,
        Style = OfficeParts.StyleOf("OverlayScroll"),
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
    };

    public StageSplit()
    {
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(PanelWidth) });
        Children.Add(_stage);
        var line = new Rule { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Right };
        Children.Add(line);
        SetColumn(_panel, 1);
        Children.Add(_panel);
    }

    /// The picture: the chart, the columns of the plan, the list of the search.
    public UIElement? Stage
    {
        get => _stage.Content as UIElement;
        set => _stage.Content = value;
    }

    /// The panel on the right: the summary or the selected. It keeps no scroll of its own: a new
    /// panel starts from the top.
    public UIElement? Panel
    {
        get => _panel.Content as UIElement;
        set
        {
            _panel.Content = value;
            _panel.ScrollToTop();
        }
    }

    /// The scroll of the panel, for a screen that keeps its place when the panel is drawn again.
    public ScrollViewer PanelScroll => _panel;
}
