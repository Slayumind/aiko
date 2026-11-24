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
/// order there is the priority (D-484, D-492). Cards of all decks of the environment, each with the
/// icon and colour of its deck. Over Today: done of taken against the norm of this environment, and
/// taken in both environments against the sum of their norms (D-491). A card is moved by dragging;
/// a click opens it; the must chip is the owner's and is set from the menu of a card. The finish
/// flag closes the day (D-489); the terminal icon starts a session that plans the day with the
/// agent (D-484).
sealed class OfficeFocusView : OfficeView
{
    private static readonly FocusList[] Lists = [FocusList.Today, FocusList.Tomorrow, FocusList.Week];

    private readonly Grid _root = OfficeParts.Root();
    private readonly ColumnDrag _drag;
    private readonly double[] _offsets = new double[3];
    private readonly List<ScrollViewer> _scrolls = [];
    private bool _redrawAfterDrag;

    public OfficeFocusView(OfficeScene scene)
        : base(scene)
    {
        _drag = new ColumnDrag(_root);
        _drag.Dropped += (number, column, before) => Store.Change(o => OfficeDay.SetFocus(o, number, Lists[column], before));
        _drag.Ended += () =>
        {
            if (_redrawAfterDrag)
            {
                Refresh();
            }
        };
    }

    /// The Office folders of the other environments, read only for the count of both (D-491). The
    /// checks program gives its own.
    internal static Func<OfficeStore, IReadOnlyList<string>> OtherOffices { get; set; } = store =>
        SettingsStore.LoadEnvironments().Environments
            .Where(e => e.Name != store.Environment.Name && e.OfficeFolder is { } folder && !string.Equals(Path.GetFullPath(folder), Path.GetFullPath(store.Folder), StringComparison.OrdinalIgnoreCase))
            .Select(e => e.OfficeFolder!)
            .ToList();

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

        var top = OfficeHeader.Bar(
            OfficeHeader.Crumb(Scene, "location-crosshairs", Strings.OfficeFocus),
            OfficeHeader.Action("square-terminal", Strings.OfficePlanDayTip, Scene.PlanDay),
            OfficeHeader.Action("finish-flag", Strings.OfficeCloseDayTip, () => Store.Change(o => new OfficeResult(OfficeDay.CloseDay(o)))));
        var columns = OfficeParts.Columns(
        [
            (Column(0, TodayHead(office, today), TodayRows(office)), 1.2),
            (Column(1, Head(Strings.OfficeTomorrow, string.Format(CultureInfo.CurrentUICulture, Strings.OfficeFocusDay, Strings.OfficeForecast, today.AddDays(1).ToDateTime(TimeOnly.MinValue)), OfficeDay.List(office, FocusList.Tomorrow).Count), ListRows(office, FocusList.Tomorrow, 1)), 1),
            (Column(2, Head(Strings.OfficeLaterThisWeek, string.Format(CultureInfo.CurrentUICulture, Strings.OfficeFocusUntil, Strings.OfficeIntent, OfficeDay.WeekStart(today).AddDays(6).ToDateTime(TimeOnly.MinValue)), OfficeDay.List(office, FocusList.Week).Count), ListRows(office, FocusList.Week, 2)), 1),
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

    /// One column: its head stays, the cards scroll under it.
    private FrameworkElement Column(int index, FrameworkElement head, IReadOnlyList<UIElement> rows)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
        foreach (var row in rows)
        {
            panel.Children.Add(row);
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

    /// The name of a column, its kind and day under it, and on the right how many cards it holds.
    private static FrameworkElement Head(string name, string when, int? count, params UIElement[] below)
    {
        var first = new DockPanel();
        if (count is { } n && n > 0)
        {
            var number = Mono(n.ToString(CultureInfo.CurrentCulture), "QuietText");
            DockPanel.SetDock(number, Dock.Right);
            first.Children.Add(number);
        }

        first.Children.Add(Text(name, "TextBody", "Ink", FontWeights.Medium));
        var head = new StackPanel { Margin = new Thickness(16, 12, 16, 6) };
        head.Children.Add(first);
        var kind = Mono(when, "QuietText");
        kind.Margin = new Thickness(0, 2, 0, 0);
        head.Children.Add(kind);
        foreach (var line in below)
        {
            head.Children.Add(line);
        }

        return head;
    }

    private FrameworkElement TodayHead(OfficeData office, DateOnly today)
    {
        var load = OfficeDay.Load(office, OtherDays(today));
        var count = Mono(string.Format(CultureInfo.CurrentCulture, Strings.OfficeFocusCount, load.Done, load.Taken, load.Norm), load.Over ? "Caution" : "QuietText");
        count.Margin = new Thickness(0, 6, 0, 0);
        var lines = new List<UIElement> { count };
        if (load.HasOthers)
        {
            lines.Add(Mono(string.Format(CultureInfo.CurrentCulture, Strings.OfficeFocusBoth, load.BothTaken, load.BothNorm), load.BothOver ? "Caution" : "QuietText"));
        }

        var when = string.Format(CultureInfo.CurrentUICulture, Strings.OfficeFocusDay, Strings.OfficePromise, today.ToDateTime(TimeOnly.MinValue));
        return Head(Strings.OfficeToday, when, null, [.. lines]);
    }

    /// The days of the other environments, read only. A folder that cannot be read counts as none.
    private IReadOnlyList<OfficeData> OtherDays(DateOnly today)
    {
        var days = new List<OfficeData>();
        foreach (var folder in OtherOffices(Store))
        {
            try
            {
                days.Add(OfficeDisk.Read(folder, today).Office);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Log.Write($"office focus: {e.GetType().Name}");
            }
        }

        return days;
    }

    /// Today: the cards grouped by release or goal, as in a deck; a group comes where its first card
    /// stands, so the order of the day stays.
    private List<UIElement> TodayRows(OfficeData office)
    {
        var cards = OfficeDay.List(office, FocusList.Today);
        if (cards.Count == 0)
        {
            return [Empty(Strings.OfficeFocusEmptyToday)];
        }

        var rows = new List<UIElement>();
        foreach (var group in cards.GroupBy(c => c.Release is { } r && office.FindRelease(r) is not null ? r : (int?)null))
        {
            var name = group.Key is { } number ? office.FindRelease(number)!.Name : Strings.OfficeNoRelease;
            var line = new DockPanel { Margin = new Thickness(16, 10, 16, 3) };
            var count = Mono(group.Count().ToString(CultureInfo.CurrentCulture), "QuietText");
            DockPanel.SetDock(count, Dock.Right);
            line.Children.Add(count);
            var title = Mono(name, "Muted");
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            line.Children.Add(title);
            rows.Add(line);
            rows.AddRange(group.Select(card => CardRow(office, card, 0, null)));
        }

        return rows;
    }

    private List<UIElement> ListRows(OfficeData office, FocusList list, int column)
    {
        var cards = OfficeDay.List(office, list);
        return cards.Count == 0
            ? [Empty(Strings.OfficeFocusEmpty)]
            : cards.Select((card, i) => CardRow(office, card, column, list == FocusList.Week ? i + 1 : null)).ToList<UIElement>();
    }

    private static TextBlock Empty(string text)
    {
        var empty = Text(text, "TextSmall", "QuietText", FontWeights.Normal);
        empty.TextWrapping = TextWrapping.Wrap;
        empty.Margin = new Thickness(16, 10, 16, 10);
        empty.MaxWidth = 380;
        empty.HorizontalAlignment = HorizontalAlignment.Left;
        return empty;
    }

    /// A card: the icon of its deck, the place in "later this week", a tick when done, the title
    /// with the must chip, and the type under it.
    private UIElement CardRow(OfficeData office, OfficeCard card, int column, int? place)
    {
        var row = OfficeParts.Row(CardFace(office, card, place), new Thickness(16, 5, 16, 5));
        var done = card.Status == CardStatus.Done;
        _drag.Watch(row, card.Number, column, () => Scene.OpenCard(card.Number), done ? null : () => CardFace(office, card, place));
        if (!done)
        {
            var must = card.Focus?.Must == true;
            var item = new MenuItem { Header = must ? Strings.OfficeMustOff : Strings.OfficeMustOn };
            item.Click += (_, _) => Store.Change(o => OfficeDay.SetMust(o, card.Number, !must, OfficeActor.Owner));
            row.ContextMenu = OfficeParts.Menu(item);
        }

        return row;
    }

    private static FrameworkElement CardFace(OfficeData office, OfficeCard card, int? place)
    {
        var done = card.Status == CardStatus.Done;
        var before = new List<Inline>();
        if (place is { } n)
        {
            before.Add(OfficeLook.Span($"{n}. ", "QuietText"));
        }

        if (done)
        {
            before.Add(OfficeLook.Span("✓ ", "Positive"));
        }

        var title = OfficeLook.WrappedWithChip(card.Title, card.Focus?.Must == true && !done ? Strings.OfficeMust : null, done ? "QuietText" : "Ink", before);
        var lines = new List<UIElement> { title };
        if (OfficeLook.TypeTag(card.Type) is { } tag)
        {
            tag.Margin = new Thickness(0, 2, 0, 0);
            lines.Add(tag);
        }

        return OfficeParts.IconLines(OfficeLook.DeckMark(office.FindDeck(card.Deck)), [.. lines]);
    }
}
