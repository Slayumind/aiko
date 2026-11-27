using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Aiko.Core;
using Aiko.Core.Office;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The roadmap: this month is a promise, next month a forecast, later an intent whose order is the
/// priority (D-474, D-482). Releases and goals of all decks of the environment, each with the icon
/// and colour of its deck; a goal of an area has the goal chip. A filter keeps one deck. A release
/// is moved by dragging; a promise from a month that is over stays in this month with the moved
/// mark in caution, and the moves of a release are in the tip of that mark. A click opens the
/// window of the release, and + opens a new one (D-515).
sealed class OfficeRoadmapView : OfficeView
{
    private static readonly RoadmapColumn[] Order = [RoadmapColumn.ThisMonth, RoadmapColumn.NextMonth, RoadmapColumn.Later];

    private readonly Grid _root = OfficeParts.Root();
    private readonly ColumnDrag _drag;
    private readonly double[] _offsets = new double[3];
    private readonly List<ScrollViewer> _scrolls = [];
    private readonly DropDown _filter = new() { MinWidth = 150, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = Strings.OfficeFilterTip };
    private List<string> _codes = [];
    private string? _deck;
    private bool _redrawAfterDrag;

    public OfficeRoadmapView(OfficeScene scene)
        : base(scene)
    {
        _drag = new ColumnDrag(_root);
        _drag.Dropped += (number, column, before) =>
            Scene.Change(Store, o => OfficeReleases.Plan(o, number, Order[column], OfficeStore.Today, OfficeActor.Owner, before));
        _drag.Ended += () =>
        {
            if (_redrawAfterDrag)
            {
                Refresh();
            }
        };
        _filter.Picked += index =>
        {
            _deck = index == 0 ? null : _codes.ElementAtOrDefault(index - 1);
            Refresh();
        };
    }

    public override FrameworkElement Root => _root;

    public override void Refresh()
    {
        if (_drag.Dragging)
        {
            _redrawAfterDrag = true;
            return;
        }

        _redrawAfterDrag = false;
        for (var i = 0; i < _scrolls.Count; i++)
        {
            _offsets[i] = _scrolls[i].VerticalOffset;
        }

        _scrolls.Clear();
        _drag.Clear();
        var office = Store.Office;
        var today = OfficeStore.Today;

        if (_deck is not null && office.FindDeck(_deck) is null)
        {
            _deck = null;
        }

        var top = OfficeHeader.Bar(OfficeHeader.Crumb(Scene, "flag", Strings.OfficeRoadmap), Filter(office), IconAction("plus", Strings.OfficeNewRelease, () => Scene.NewRelease(Store, _deck)));
        var month = today.ToDateTime(TimeOnly.MinValue);
        var columns = OfficeParts.Columns(
        [
            (Column(office, today, 0, Strings.OfficeRoadmapThisMonth, string.Format(OfficeLook.Culture, Strings.OfficeRoadmapWhen, Strings.OfficePromise, month)), 1),
            (Column(office, today, 1, Strings.OfficeRoadmapNextMonth, string.Format(OfficeLook.Culture, Strings.OfficeRoadmapWhen, Strings.OfficeForecast, month.AddMonths(1))), 1),
            (Column(office, today, 2, Strings.OfficeRoadmapLater, Strings.OfficeIntent), 1),
        ]);

        _root.Children.Clear();
        _root.Children.Add(top);
        Grid.SetRow(columns, 1);
        _root.Children.Add(columns);
        _root.Children.Add(_drag.Layer);
        for (var i = 0; i < _scrolls.Count; i++)
        {
            _scrolls[i].ScrollToVerticalOffset(_offsets[i]);
        }
    }

    /// "all decks" in the drop-down of the window, as in the archive; the deck picked stays on the
    /// screen alone. The bar is drawn anew on each change, so the drop-down leaves the old one.
    private FrameworkElement Filter(OfficeData office)
    {
        _codes = office.Decks.Select(d => d.Code).ToList();
        _filter.Items = [Strings.OfficeAllDecks, .. office.Decks.Select(d => d.Name)];
        _filter.SelectedIndex = _deck is null ? 0 : 1 + _codes.IndexOf(_deck);
        (_filter.Parent as Panel)?.Children.Remove(_filter);
        return _filter;
    }
    private FrameworkElement Column(OfficeData office, DateOnly today, int index, string name, string when)
    {
        var all = OfficeReleases.Column(office, Order[index], today);
        var shown = all.Where(r => _deck is null || r.Deck == _deck).ToList();

        // The head, as in focus: "This month", "promise · November" under it, the number of
        // releases on the right.
        var head = OfficeParts.ColumnHead(name, shown.Count, OfficeParts.HeadLine(when));

        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
        foreach (var release in shown)
        {
            int? place = Order[index] == RoadmapColumn.Later ? all.ToList().IndexOf(release) + 1 : null;
            panel.Children.Add(ReleaseRow(office, release, today, index, place));
        }

        if (shown.Count == 0)
        {
            panel.Children.Add(OfficeParts.Empty(Strings.OfficeFocusEmpty));
        }

        var scroll = new ScrollViewer { Content = panel };
        _scrolls.Add(scroll);
        var column = new DockPanel { Background = System.Windows.Media.Brushes.Transparent };
        DockPanel.SetDock(head, Dock.Top);
        column.Children.Add(head);
        column.Children.Add(scroll);
        _drag.Column(column, panel);
        return column;
    }

    private UIElement ReleaseRow(OfficeData office, OfficeRelease release, DateOnly today, int column, int? place)
    {
        var row = OfficeParts.Row(ReleaseFace(office, release, today, place), OfficeParts.RowPadding);
        _drag.Watch(row, release.Number, column, () => Scene.OpenRelease(Store, release.Number), () => ReleaseFace(office, release, today, place));
        return row;
    }

    /// A release: the icon of its deck, the name with the goal chip for an area, the place, the deck
    /// and the criteria under it, and the moved mark.
    private static FrameworkElement ReleaseFace(OfficeData office, OfficeRelease release, DateOnly today, int? place)
    {
        var deck = office.FindDeck(release.Deck);
        var lines = new List<UIElement>
        {
            OfficeLook.WrappedWithChip(release.Name, deck?.Kind == DeckKind.Area ? Strings.OfficeGoal : null, "Ink"),
        };

        var parts = new List<string>();
        if (place is { } n)
        {
            parts.Add(n.ToString(CultureInfo.CurrentCulture));
        }

        parts.Add(deck?.Name ?? release.Deck);
        var sub = Mono(string.Join(" · ", parts), "QuietText");
        if (release.Criteria.Count > 0)
        {
            // In the words of the release window, so the same look means the same thing there; all
            // ticked is Positive, as in the register of decks.
            var done = release.Criteria.Count(c => c.Done);
            var all = release.Criteria.Count;
            sub.Inlines.Add(new System.Windows.Documents.Run(" · "));
            sub.Inlines.Add(OfficeLook.Span(
                string.Format(CultureInfo.CurrentCulture, Strings.OfficeCriteriaCount, done, all),
                OfficeReleases.CriteriaClosed(done, all) ? "Positive" : "QuietText"));
        }

        sub.TextTrimming = TextTrimming.CharacterEllipsis;
        lines.Add(sub);

        if (OfficeLook.Moved(release, today) is { } moved)
        {
            lines.Add(moved);
        }

        return OfficeParts.IconLines(OfficeLook.DeckMark(deck), [.. lines]);
    }
}
