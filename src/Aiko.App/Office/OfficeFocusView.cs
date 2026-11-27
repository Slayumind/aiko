using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Shared;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// Focus: Today is a promise, Tomorrow a forecast, later this week an intent without a day; the
/// order there is the priority (D-484, D-492). Cards of all decks, each with the icon and colour of
/// its deck. With two environments every column holds a group of each, one under the other, and
/// each group says its own count against its own norm; over Today stands what both took against the
/// sum of their norms (D-491, D-525, D-528). With one environment Today groups its cards by release,
/// and its head says done of taken against the norm. A card is moved by dragging, within its own
/// environment (StackedColumns, D-529). A click opens a card; the must chip is the owner's and is set
/// from the menu of a card. The finish flag closes the day of every environment (D-489);
/// the terminal icon starts a session that plans the day with the agent (D-484).
sealed class OfficeFocusView : OfficeView
{
    private static readonly FocusList[] Lists = [FocusList.Today, FocusList.Tomorrow, FocusList.Week];

    private readonly Grid _root = OfficeParts.Root();
    private readonly StackedColumns _columns;
    private bool _redrawAfterDrag;

    public OfficeFocusView(OfficeScene scene)
        : base(scene)
    {
        _columns = new StackedColumns(
            _root,
            Scene.Stores,
            (store, number, column, before) => Scene.Change(store, o => OfficeDay.SetFocus(o, number, Lists[column], OfficeActor.Owner, before)),
            () =>
            {
                if (_redrawAfterDrag)
                {
                    Refresh();
                }
            });
    }

    private bool Grouped => _columns.Grouped;

    /// The Office folders of the other environments, read only for the count of both (D-491). The
    /// checks program gives its own.
    internal static Func<OfficeStore, IReadOnlyList<string>> OtherOffices { get; set; } = store =>
        OfficeFolders.Others(SettingsStore.LoadEnvironments(), store.Environment).Select(e => e.OfficeFolder!).ToList();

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
        var top = OfficeHeader.Bar(
            OfficeHeader.Crumb(Scene, "location-crosshairs", Strings.OfficeFocus),
            IconAction("square-terminal", Strings.OfficePlanDayTip, Scene.PlanDay),
            IconAction("finish-flag", Strings.OfficeCloseDayTip, CloseDay));
        var columns = OfficeParts.Columns(
        [
            (_columns.Column(TodayHead(today), TodayRows, TodayGroup), 1.2),
            (_columns.Column(Head(Strings.OfficeTomorrow, string.Format(OfficeLook.Culture, Strings.OfficeFocusDay, Strings.OfficeForecast, today.AddDays(1).ToDateTime(TimeOnly.MinValue)), Count(FocusList.Tomorrow)), store => ListRows(store, FocusList.Tomorrow, 1), store => ListGroup(store, FocusList.Tomorrow)), 1),
            (_columns.Column(Head(Strings.OfficeLaterThisWeek, string.Format(OfficeLook.Culture, Strings.OfficeFocusUntil, Strings.OfficeIntent, OfficeDay.WeekStart(today).AddDays(6).ToDateTime(TimeOnly.MinValue)), Count(FocusList.Week)), store => ListRows(store, FocusList.Week, 2), store => ListGroup(store, FocusList.Week)), 1),
        ]);

        _root.Children.Clear();
        _root.Children.Add(top);
        Grid.SetRow(columns, 1);
        _root.Children.Add(columns);
        _columns.End(_root);
    }

    /// The day ends in every environment at once: the day is one for the person (D-521).
    private void CloseDay()
    {
        foreach (var store in Scene.Stores)
        {
            Scene.Change(store, o => new OfficeResult(OfficeDay.CloseDay(o)));
        }
    }

    /// The cards of a list in all environments, for the number in the head of a column.
    private int Count(FocusList list) => Scene.Stores.Sum(store => OfficeDay.List(store.Office, list).Count);

    /// The count of an environment's Today: done of taken against its norm, in the colour of waiting
    /// when it took more than the norm.
    private static FrameworkElement TodayGroup(OfficeStore store)
    {
        var load = OfficeDay.Load(store.Office, []);
        return Mono(string.Format(CultureInfo.CurrentCulture, Strings.OfficeFocusGroup, load.Done, load.Taken, load.Norm), load.Over ? "Caution" : "QuietText");
    }

    private static FrameworkElement ListGroup(OfficeStore store, FocusList list) =>
        Mono(OfficeDay.List(store.Office, list).Count.ToString(CultureInfo.CurrentCulture), "QuietText");

    /// The name of a column, its kind and day under it, and on the right how many cards it holds.
    private static FrameworkElement Head(string name, string when, int? count, params UIElement[] below) =>
        OfficeParts.ColumnHead(name, count, [OfficeParts.HeadLine(when), .. below]);

    /// Over Today: with one environment, done of taken against its norm, and the count of both when
    /// another environment has an Office the window does not show; with two, only the count of both,
    /// as each group says its own (D-528).
    private FrameworkElement TodayHead(DateOnly today)
    {
        var first = Scene.Stores[0];
        var others = Grouped ? Scene.Stores.Skip(1).Select(store => store.Office).ToList() : OtherDays(today);
        var load = OfficeDay.Load(first.Office, others);
        var lines = new List<UIElement>();
        if (!Grouped)
        {
            lines.Add(OfficeParts.HeadLine(string.Format(CultureInfo.CurrentCulture, Strings.OfficeFocusCount, load.Done, load.Taken, load.Norm), load.Over ? "Caution" : "QuietText"));
        }

        if (load.HasOthers)
        {
            lines.Add(OfficeParts.HeadLine(string.Format(CultureInfo.CurrentCulture, Strings.OfficeFocusBoth, load.BothTaken, load.BothNorm), load.BothOver ? "Caution" : "QuietText"));
        }

        if (lines.Count > 0 && lines[0] is FrameworkElement line)
        {
            line.Margin = new Thickness(0, OfficeParts.RowStep, 0, 0);
        }

        var when = string.Format(OfficeLook.Culture, Strings.OfficeFocusDay, Strings.OfficePromise, today.ToDateTime(TimeOnly.MinValue));
        return Head(Strings.OfficeToday, when, null, [.. lines]);
    }

    /// The days of the other environments, read only, by the rule the agent tools count them
    /// with (OfficeDisk.ReadOthers): a missing or unreadable Office counts as none.
    private IReadOnlyList<OfficeData> OtherDays(DateOnly today) =>
        OtherOffices(Scene.Stores[0]).Select(folder => OfficeDisk.ReadOther(folder, today)).OfType<OfficeData>().ToList();

    /// Today of one environment. With one environment the cards are grouped by release or goal, as
    /// in a deck; a group comes where its first card stands, so the order of the day stays. With two
    /// the environments are the groups, and each card says its release under its title (D-528).
    private List<UIElement> TodayRows(OfficeStore store)
    {
        var office = store.Office;
        var cards = OfficeDay.List(office, FocusList.Today);
        if (cards.Count == 0)
        {
            return [OfficeParts.Empty(Strings.OfficeFocusEmpty)];
        }

        if (Grouped)
        {
            return cards.Select(card => CardRow(store, card, 0, null, withRelease: true)).ToList<UIElement>();
        }

        var rows = new List<UIElement>();
        foreach (var group in cards.GroupBy(c => c.Release is { } r && office.FindRelease(r) is not null ? r : (int?)null))
        {
            var name = group.Key is { } number ? office.FindRelease(number)!.Name : Strings.OfficeNoRelease;
            var title = Mono(name, "Muted");
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            rows.Add(OfficeParts.GroupHead(title, group.Count()));
            rows.AddRange(group.Select(card => CardRow(store, card, 0, null)));
        }

        return rows;
    }

    private List<UIElement> ListRows(OfficeStore store, FocusList list, int column)
    {
        var cards = OfficeDay.List(store.Office, list);
        return cards.Count == 0
            ? [OfficeParts.Empty(Strings.OfficeFocusEmpty)]
            : cards.Select((card, i) => CardRow(store, card, column, list == FocusList.Week ? i + 1 : null)).ToList<UIElement>();
    }

    /// A card: the icon of its deck, the place in "later this week", a tick when done, the title
    /// with the must chip, and the type under it.
    private UIElement CardRow(OfficeStore store, OfficeCard card, int column, int? place, bool withRelease = false)
    {
        var office = store.Office;
        var row = OfficeParts.Row(CardFace(office, card, place, withRelease), OfficeParts.RowPadding);
        var done = card.Status == CardStatus.Done;
        _columns.Watch(store, row, card.Number, column, () => Scene.OpenCard(store, card.Number), done ? null : () => CardFace(office, card, place, withRelease));
        if (!done)
        {
            var must = card.Focus?.Must == true;
            var item = new MenuItem { Header = must ? Strings.OfficeMustOff : Strings.OfficeMustOn };
            item.Click += (_, _) => Scene.Change(store, o => OfficeDay.SetMust(o, card.Number, !must, OfficeActor.Owner));
            row.ContextMenu = OfficeParts.Menu(item);
        }

        return row;
    }

    private static FrameworkElement CardFace(OfficeData office, OfficeCard card, int? place, bool withRelease)
    {
        var done = card.Status == CardStatus.Done;
        var before = new List<Inline>();
        if (place is { } n)
        {
            before.Add(OfficeLook.Span($"{n}. ", "QuietText"));
        }

        if (done)
        {
            before.Add(OfficeLook.Tick());
        }

        var title = OfficeLook.WrappedWithChip(card.Title, card.Focus?.Must == true && !done ? Strings.OfficeMust : null, done ? "QuietText" : "Ink", before);
        var lines = new List<UIElement> { title };
        if (withRelease && card.Release is { } number && office.FindRelease(number) is { } release)
        {
            var name = Mono(release.Name, "QuietText");
            name.FontSize = Tokens.Get<double>("TextTiny");
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.Margin = new Thickness(0, 2, 0, 0);
            lines.Add(name);
        }

        if (OfficeLook.TypeTag(card.Type) is { } tag)
        {
            tag.Margin = new Thickness(0, 2, 0, 0);
            lines.Add(tag);
        }

        return OfficeParts.IconLines(OfficeLook.DeckMark(office.FindDeck(card.Deck)), [.. lines]);
    }
}
