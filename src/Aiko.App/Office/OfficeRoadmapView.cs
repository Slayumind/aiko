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
/// mark in caution, and the moves of a release are in the tip of that mark. A click opens the deck
/// at the release.
sealed class OfficeRoadmapView : OfficeView
{
    private static readonly RoadmapColumn[] Order = [RoadmapColumn.ThisMonth, RoadmapColumn.NextMonth, RoadmapColumn.Later];

    private readonly Grid _root = OfficeParts.Root();
    private readonly ColumnDrag _drag;
    private readonly double[] _offsets = new double[3];
    private readonly List<ScrollViewer> _scrolls = [];
    private string? _deck;
    private bool _redrawAfterDrag;

    public OfficeRoadmapView(OfficeScene scene)
        : base(scene)
    {
        _drag = new ColumnDrag(_root);
        _drag.Dropped += (number, column, before) =>
            Store.Change(o => OfficeReleases.Plan(o, number, Order[column], OfficeStore.Today, OfficeActor.Owner, before));
        _drag.Ended += () =>
        {
            if (_redrawAfterDrag)
            {
                Refresh();
            }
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

        var top = OfficeHeader.Bar(OfficeHeader.Crumb(Scene, "flag", Strings.OfficeRoadmap), Filter(office));
        var month = today.ToDateTime(TimeOnly.MinValue);
        var columns = OfficeParts.Columns(
        [
            (Column(office, today, 0, string.Format(CultureInfo.CurrentUICulture, Strings.OfficeThisMonth, month), Strings.OfficePromise), 1),
            (Column(office, today, 1, string.Format(CultureInfo.CurrentUICulture, Strings.OfficeNextMonth, month.AddMonths(1)), Strings.OfficeForecast), 1),
            (Column(office, today, 2, Strings.OfficeLater, Strings.OfficeIntent), 1),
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

    /// "all decks" in a thin frame; a press opens the menu of the decks, and the one picked stays
    /// on the screen alone.
    private FrameworkElement Filter(OfficeData office)
    {
        var chosen = office.FindDeck(_deck);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Text(chosen?.Name ?? Strings.OfficeAllDecks, "TextSmall", "Muted", FontWeights.Normal));
        var chevron = Marks.Line("M0,0 L4,4 L8,0");
        chevron.Margin = new Thickness(6, 1, 0, 0);
        chevron.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(chevron);
        var filter = new PixelBorder
        {
            BorderBrush = Tokens.Brush("Hairline"),
            BorderThickness = new Thickness(1),
            Background = System.Windows.Media.Brushes.Transparent,
            Padding = new Thickness(8, 2, 8, 3),
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = System.Windows.Input.Cursors.Hand,
            ToolTip = Strings.OfficeFilterTip,
            Child = row,
        };
        filter.MouseEnter += (_, _) => filter.Background = Tokens.Brush("Raised");
        filter.MouseLeave += (_, _) => filter.Background = System.Windows.Media.Brushes.Transparent;

        var items = new List<MenuItem>();
        foreach (var deck in office.Decks.Prepend(null))
        {
            var item = new MenuItem { Header = deck?.Name ?? Strings.OfficeAllDecks };
            var code = deck?.Code;
            item.Click += (_, _) =>
            {
                _deck = code;
                Refresh();
            };
            items.Add(item);
        }

        var menu = OfficeParts.Menu([.. items]);
        menu.PlacementTarget = filter;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        filter.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            menu.IsOpen = true;
        };
        return filter;
    }

    private FrameworkElement Column(OfficeData office, DateOnly today, int index, string when, string kind)
    {
        var all = OfficeReleases.Column(office, Order[index], today);
        var shown = all.Where(r => _deck is null || r.Deck == _deck).ToList();

        // The head: "this month · November · promise" and the number of releases on the right.
        var head = new DockPanel { Margin = new Thickness(16, 10, 16, 8) };
        var count = Mono(shown.Count.ToString(CultureInfo.CurrentCulture), "QuietText");
        DockPanel.SetDock(count, Dock.Right);
        head.Children.Add(count);
        var name = Mono("", "QuietText");
        name.Inlines.Add(OfficeLook.Span(when, "Muted"));
        name.Inlines.Add(new Run(" · " + kind));
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        head.Children.Add(name);

        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 16) };
        foreach (var release in shown)
        {
            int? place = Order[index] == RoadmapColumn.Later ? all.ToList().IndexOf(release) + 1 : null;
            panel.Children.Add(ReleaseRow(office, release, today, index, place));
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
        var row = OfficeParts.Row(ReleaseFace(office, release, today, place), new Thickness(16, 7, 16, 7));
        _drag.Watch(row, release.Number, column, () => Scene.Go(new OfficePlace(OfficePage.Deck, release.Deck, release.Number)), () => ReleaseFace(office, release, today, place));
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
        if (release.Criteria.Count > 0)
        {
            parts.Add($"{release.Criteria.Count(c => c.Done)}/{release.Criteria.Count}");
        }

        var sub = Mono(string.Join(" · ", parts), "QuietText");
        sub.TextTrimming = TextTrimming.CharacterEllipsis;
        lines.Add(sub);

        if (Moved(release, today) is { } moved)
        {
            lines.Add(moved);
        }

        return OfficeParts.IconLines(OfficeLook.DeckMark(deck), [.. lines]);
    }

    /// "Moved from October" in caution: a promise from a month that is over, or a release the owner
    /// moved. The tip holds every move.
    private static FrameworkElement? Moved(OfficeRelease release, DateOnly today)
    {
        var from = OfficeReleases.IsOverdue(release, today) ? release.Month : release.Moves.LastOrDefault()?.From;
        if (from is null)
        {
            return null;
        }

        var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
        var mark = Glyph.Draw("pending", GlyphSize.Small, "Caution");
        mark.Margin = new Thickness(0, 0, 5, 0);
        line.Children.Add(mark);
        line.Children.Add(Mono(string.Format(CultureInfo.CurrentUICulture, Strings.OfficeMovedFrom, MonthName(from, genitive: true)), "Caution"));
        if (release.Moves.Count > 0)
        {
            line.ToolTip = string.Join("\n", release.Moves.Select(move => move.To is { } to
                ? string.Format(CultureInfo.CurrentUICulture, Strings.OfficeMove, MonthName(move.From, genitive: true), MonthName(to, genitive: false), move.On.ToDateTime(TimeOnly.MinValue))
                : string.Format(CultureInfo.CurrentUICulture, Strings.OfficeMoveLater, MonthName(move.From, genitive: true), move.On.ToDateTime(TimeOnly.MinValue))));
        }

        return line;
    }

    /// The name of a month of the roadmap ("2026-10"): "октября" after "с", "ноябрь" after "на".
    private static string MonthName(string month, bool genitive)
    {
        if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return month;
        }

        var names = CultureInfo.CurrentUICulture.DateTimeFormat;
        return (genitive ? names.MonthGenitiveNames : names.MonthNames)[date.Month - 1];
    }
}
