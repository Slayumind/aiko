using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Aiko.Core;
using Aiko.Core.Office;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The roadmap: this month is a promise, next month a forecast, later an intent whose order is the
/// priority (D-474, D-482). Releases and goals of all decks, each with the icon and colour of its
/// deck; a goal of an area has the goal chip. With two environments every column holds a group of
/// each, one under the other (D-528, D-529). A filter keeps one deck. A release is moved by dragging,
/// within its own environment; a promise from a month that is over stays in this month with the
/// moved mark in caution, and the moves of a release are in the tip of that mark. A click opens the
/// window of the release, and + opens a new one (D-515).
sealed class OfficeRoadmapView : OfficeView
{
    private static readonly RoadmapColumn[] Order = [RoadmapColumn.ThisMonth, RoadmapColumn.NextMonth, RoadmapColumn.Later];

    private readonly Grid _root = OfficeParts.Root();
    private readonly StackedColumns _columns;
    private readonly DropDown _filter = new() { MinWidth = 150, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = Strings.OfficeFilterTip };
    private List<string> _codes = [];
    private string? _deck;
    private bool _redrawAfterDrag;

    public OfficeRoadmapView(OfficeScene scene)
        : base(scene)
    {
        _columns = new StackedColumns(
            _root,
            Scene.Stores,
            (store, number, column, before) => Scene.Change(store, o => OfficeReleases.Plan(o, number, Order[column], OfficeStore.Today, OfficeActor.Owner, before)),
            () =>
            {
                if (_redrawAfterDrag)
                {
                    Refresh();
                }
            });
        _filter.Picked += index =>
        {
            _deck = index == 0 ? null : _codes.ElementAtOrDefault(index - 1);
            Refresh();
        };
    }

    public override FrameworkElement Root => _root;

    public override void Refresh()
    {
        if (_columns.Dragging)
        {
            _redrawAfterDrag = true;
            return;
        }

        _redrawAfterDrag = false;
        _columns.Begin();
        var today = OfficeStore.Today;
        var decks = Scene.Stores.SelectMany(store => store.Office.Decks).ToList();
        if (_deck is not null && decks.All(d => d.Code != _deck))
        {
            _deck = null;
        }

        // A new release goes to the environment of the deck the filter keeps, or to the first one.
        var owner = Scene.Stores.FirstOrDefault(store => _deck is not null && store.Office.FindDeck(_deck) is not null) ?? Scene.Stores[0];
        var top = OfficeHeader.Bar(OfficeHeader.Crumb(Scene, "flag", Strings.OfficeRoadmap), Filter(decks), IconAction("plus", Strings.OfficeNewRelease, () => Scene.NewRelease(owner, _deck)));
        var month = today.ToDateTime(TimeOnly.MinValue);
        var columns = OfficeParts.Columns(
        [
            (Column(today, 0, Strings.OfficeRoadmapThisMonth, string.Format(OfficeLook.Culture, Strings.OfficeRoadmapWhen, Strings.OfficePromise, month)), 1),
            (Column(today, 1, Strings.OfficeRoadmapNextMonth, string.Format(OfficeLook.Culture, Strings.OfficeRoadmapWhen, Strings.OfficeForecast, month.AddMonths(1))), 1),
            (Column(today, 2, Strings.OfficeRoadmapLater, Strings.OfficeIntent), 1),
        ]);

        _root.Children.Clear();
        _root.Children.Add(top);
        Grid.SetRow(columns, 1);
        _root.Children.Add(columns);
        _columns.End(_root);
    }

    /// "all decks" in the drop-down of the window, as in the archive; the deck picked stays on the
    /// screen alone. The decks of every environment are in it: a code is one deck in the whole
    /// Office (D-529). The bar is drawn anew on each change, so the drop-down leaves the old one.
    private FrameworkElement Filter(IReadOnlyList<OfficeDeck> decks)
    {
        _codes = decks.Select(d => d.Code).ToList();
        _filter.Items = [Strings.OfficeAllDecks, .. decks.Select(d => d.Name)];
        _filter.SelectedIndex = _deck is null ? 0 : 1 + _codes.IndexOf(_deck);
        (_filter.Parent as Panel)?.Children.Remove(_filter);
        return _filter;
    }

    /// The releases of one environment in a column, and the place of each in "later".
    private List<(OfficeRelease Release, int? Place)> Shown(OfficeStore store, int index, DateOnly today)
    {
        var all = OfficeReleases.Column(store.Office, Order[index], today).ToList();
        return all
            .Where(r => _deck is null || r.Deck == _deck)
            .Select(r => (r, Order[index] == RoadmapColumn.Later ? all.IndexOf(r) + 1 : (int?)null))
            .ToList();
    }

    /// The head, as in focus: "This month", "promise · November" under it, the number of releases
    /// on the right; under it a group of each environment.
    private FrameworkElement Column(DateOnly today, int index, string name, string when)
    {
        var head = OfficeParts.ColumnHead(name, Scene.Stores.Sum(store => Shown(store, index, today).Count), OfficeParts.HeadLine(when));
        return _columns.Column(
            head,
            store =>
            {
                var shown = Shown(store, index, today);
                return shown.Count == 0
                    ? [OfficeParts.Empty(Strings.OfficeFocusEmpty)]
                    : shown.Select(r => ReleaseRow(store, r.Release, today, index, r.Place)).ToList();
            },
            store => Mono(Shown(store, index, today).Count.ToString(CultureInfo.CurrentCulture), "QuietText"));
    }

    private UIElement ReleaseRow(OfficeStore store, OfficeRelease release, DateOnly today, int column, int? place)
    {
        var office = store.Office;
        var row = OfficeParts.Row(ReleaseFace(office, release, today, place), OfficeParts.RowPadding);
        _columns.Watch(store, row, release.Number, column, () => Scene.OpenRelease(store, release.Number), () => ReleaseFace(office, release, today, place));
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
