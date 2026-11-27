using System.Windows;
using System.Windows.Controls;

namespace Aiko.App;

/// The columns of a screen that shows every environment, as Focus and the roadmap do (D-528): in
/// each column a group of each environment, one under the other, with the name of the environment
/// and what its group counts. With one environment there are no group names.
///
/// Rows are dragged within their own environment (D-529): each environment has its own drag, and a
/// drag finds its column by the pointer, so a row lands in the group of its environment in whatever
/// column it is let go. The scroll of each column is kept when the screen draws itself again.
sealed class StackedColumns
{
    private readonly IReadOnlyList<OfficeStore> _stores;
    private readonly Dictionary<OfficeStore, ColumnDrag> _drags = [];
    private readonly List<ScrollViewer> _scrolls = [];
    private readonly List<double> _offsets = [];

    /// host: the screen. dropped: a row of an environment was let go in a column, before a row or
    /// at the end. ended: a drag is over and the screen may draw itself again.
    public StackedColumns(Panel host, IReadOnlyList<OfficeStore> stores, Action<OfficeStore, int, int, int?> dropped, Action ended)
    {
        _stores = stores;
        foreach (var store in stores)
        {
            var drag = new ColumnDrag(host);
            drag.Dropped += (id, column, before) => dropped(store, id, column, before);
            drag.Ended += ended;
            _drags[store] = drag;
        }
    }

    /// True when the screen shows more than one environment and so names the groups.
    public bool Grouped => _stores.Count > 1;

    public bool Dragging => _drags.Values.Any(drag => drag.Dragging);

    /// The screen starts to draw itself: the scroll of each column is kept, the old columns and
    /// rows are forgotten.
    public void Begin()
    {
        _offsets.Clear();
        _offsets.AddRange(_scrolls.Select(scroll => scroll.VerticalOffset));
        _scrolls.Clear();
        foreach (var drag in _drags.Values)
        {
            drag.Clear();
        }
    }

    /// The columns are on the screen: the layers of the drags go over it, and each column scrolls
    /// back to where it was.
    public void End(Panel root)
    {
        foreach (var drag in _drags.Values)
        {
            root.Children.Add(drag.Layer);
        }

        for (var i = 0; i < _scrolls.Count && i < _offsets.Count; i++)
        {
            _scrolls[i].ScrollToVerticalOffset(_offsets[i]);
        }
    }

    /// One column: its head stays, the groups scroll under it. right says what a group counts, on
    /// the right of its name. The whole column is where a row may land.
    public FrameworkElement Column(FrameworkElement head, Func<OfficeStore, IReadOnlyList<UIElement>> rows, Func<OfficeStore, FrameworkElement> right)
    {
        var groups = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
        var panels = new List<(OfficeStore Store, StackPanel Panel)>();
        foreach (var store in _stores)
        {
            if (Grouped)
            {
                groups.Children.Add(OfficeParts.EnvironmentHead(store.Environment.Name, right(store), lined: panels.Count > 0));
            }

            var panel = new StackPanel();
            foreach (var row in rows(store))
            {
                panel.Children.Add(row);
            }

            groups.Children.Add(panel);
            panels.Add((store, panel));
        }

        var scroll = new ScrollViewer { Content = groups };
        _scrolls.Add(scroll);
        var column = new DockPanel { Background = System.Windows.Media.Brushes.Transparent };
        DockPanel.SetDock(head, Dock.Top);
        column.Children.Add(head);
        column.Children.Add(scroll);
        foreach (var (store, panel) in panels)
        {
            _drags[store].Column(column, panel);
        }

        return column;
    }

    /// A row of an environment in a column. A row that may not move gets only the click.
    public void Watch(OfficeStore store, FrameworkElement row, int id, int column, Action click, Func<FrameworkElement>? copy) =>
        _drags[store].Watch(row, id, column, click, copy);
}
