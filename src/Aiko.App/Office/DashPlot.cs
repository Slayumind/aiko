using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Aiko.App;

/// The zone of the columns of the dashboard (release Cyberlution): the columns stand side by side on
/// its foot and grow with its height. A column is at least LeastColumn wide; past that the zone
/// scrolls sideways and shows a line at the edge that has more (ScrollEdges). Space20 over the
/// columns and Space12 under them. fit gets the height of the zone and the scale of the screen
/// whenever they change, and sets the heights of the bars (DashHeights).
sealed class DashPlot : Border
{
    private readonly Grid _grid = new() { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly ScrollViewer _scroll = new()
    {
        Focusable = false,
        Style = OfficeParts.StyleOf("OverlayScroll"),
        HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
        VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
    };

    private readonly int _count;
    private readonly double _gap;
    private readonly double _least;
    private readonly Action<double, double> _fit;
    private (double Zone, double Screen) _fitted;

    public DashPlot(IReadOnlyList<FrameworkElement> columns, double gap, double least, Action<double, double> fit)
    {
        _count = columns.Count;
        _gap = gap;
        _least = least;
        _fit = fit;
        Background = Brushes.Transparent;
        Padding = new Thickness(OfficeParts.Gutter, Tokens.Get<double>("Space20"), OfficeParts.Gutter, Tokens.Get<double>("Space12"));
        for (var at = 0; at < columns.Count; at++)
        {
            if (at > 0)
            {
                _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(gap) });
            }

            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(columns[at], at * 2);
            _grid.Children.Add(columns[at]);
        }

        _scroll.Content = _grid;
        Child = _scroll;
        ScrollEdges.Attach(_scroll);
        SizeChanged += (_, _) => Fit();
        Loaded += (_, _) => Fit();
    }

    /// The columns fill the width, or stand at their least width and scroll; the bars take the height.
    private void Fit()
    {
        var width = ActualWidth - Padding.Left - Padding.Right;
        _grid.Width = Math.Max(width, (_count * _least) + (Math.Max(0, _count - 1) * _gap));
        var screen = VisualTreeHelper.GetDpi(this).DpiScaleY;
        var fitted = (ActualHeight, screen);
        if (fitted != _fitted && ActualHeight > 0)
        {
            _fitted = fitted;
            _fit(ActualHeight, screen);
        }
    }
}
