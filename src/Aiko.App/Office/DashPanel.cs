using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.App;

/// The panel at the right of the dashboard (D-550): without a selection the summary of today or of
/// this month, the limits, the table of decks and the sessions that wait; with one, only what is
/// selected: a day or a month, a card, a release or a deck, its list grouped by deck. Spend has no
/// journal yet (AIKO-602): one quiet line says so, and its column of the table stays empty.
sealed class DashPanel(PlanLook look, IReadOnlyList<DashOffice> offices, Action<DashPick> select, Action<string> openSession)
{
    /// The inside of the panel of the series, as on the mockups: 16 at the sides, 18 above and below.
    private const double Side = 16;
    private const double Top = 18;

    /// The column of the sign of a waiting row.
    private const double WaitSign = 16;

    public FrameworkElement Show(DashBoard board, DashPick? pick, DashToday today, IReadOnlyList<DashLimit> limits, IReadOnlyList<WaitingRow> waiting, DateTimeOffset now)
    {
        var panel = new StackPanel { Margin = new Thickness(Side, Top, Side, Top) };
        var parts = pick?.Kind switch
        {
            null => Summary(board, today, limits, waiting, now),
            DashPickKind.Column => Column(board, pick.Column),
            DashPickKind.Deck => Deck(board, pick.Deck!),
            _ => board.Scale == DashScale.Week ? Card(board, pick.Item!) : Release(pick.Item!),
        };
        foreach (var part in parts)
        {
            if (panel.Children.Count > 0 && part.Margin == default)
            {
                part.Margin = new Thickness(0, 4, 0, 0);
            }

            panel.Children.Add(part);
        }

        return panel;
    }

    private IEnumerable<FrameworkElement> Summary(DashBoard board, DashToday today, IReadOnlyList<DashLimit> limits, IReadOnlyList<WaitingRow> waiting, DateTimeOffset now)
    {
        var date = now.ToString("ddd", OfficeLook.Culture);
        if (board.Scale == DashScale.Week)
        {
            yield return PlanLook.Label(string.Format(CultureInfo.CurrentCulture, Strings.PlanTodayDate, date), first: true);
            yield return PlanLook.Pair(Strings.PlanDone, string.Format(CultureInfo.CurrentCulture, Strings.DashDoneNorm, today.Done, today.Norm));
            foreach (var limit in limits)
            {
                yield return Limit(limit);
            }
        }
        else
        {
            yield return PlanLook.Label(DashLook.Capital(DashLook.Month(DateOnly.FromDateTime(now.DateTime))), first: true);
            yield return PlanLook.Pair(Strings.PlanDone, string.Format(CultureInfo.CurrentCulture, Strings.DashDoneShipped, today.Done, today.Shipped));
        }

        yield return PlanLook.Label(Strings.DashSpendNotKept);
        foreach (var line in DeckTable(board))
        {
            yield return line;
        }

        foreach (var line in Waiting(waiting))
        {
            yield return line;
        }
    }

    /// «Aiko  42% · сброс через 2 ч 23 м» in ink: only the tab of the title bar takes the colour of
    /// a limit near its end (mock-dash).
    private static FrameworkElement Limit(DashLimit limit)
    {
        var pair = (Grid)PlanLook.Pair(limit.Environment, limit.Text);
        pair.Children.OfType<TextBlock>().Last().TextWrapping = TextWrapping.Wrap;
        return pair;
    }

    /// The decks of the window with what they did, «Другое» last; a click selects a deck. The
    /// spend column has no journal yet and stays empty.
    private IEnumerable<FrameworkElement> DeckTable(DashBoard board)
    {
        var week = board.Scale == DashScale.Week;
        var head = look.TableLine(null, week ? Strings.DashDecksWeek : Strings.DashDecksQuarter, Strings.DashColumnDone, Strings.DashColumnSpend, null);
        head.Margin = new Thickness(0, 30, 0, 2);
        yield return head;
        var lines = board.DeckLines;
        if (lines.All(line => line.Deck.Length == 0))
        {
            yield return Note(Strings.DashEmptyWindow);
        }

        foreach (var line in lines)
        {
            var named = line.Deck.Length > 0 ? look.DeckName(line.Deck) : Strings.PlanOther;
            var done = line.Done > 0 ? line.Done.ToString(CultureInfo.CurrentCulture) : "";
            Action? click = line.Done > 0 ? () => select(DashPick.OfDeck(line.Deck)) : null;
            yield return look.TableLine(line.Deck, named, done, "", click);
        }
    }

    /// «Ждут тебя · 3» and a row per session that needs the owner; a click opens it.
    private IEnumerable<FrameworkElement> Waiting(IReadOnlyList<WaitingRow> rows)
    {
        var title = rows.Count == 0 ? Strings.DashWaitingNone : string.Format(CultureInfo.CurrentCulture, Strings.DashWaitingTitle, rows.Count);
        var label = PlanLook.Label(title);
        label.Margin = new Thickness(0, 20, 0, 0);
        yield return label;
        if (rows.Count == 0)
        {
            yield return Note(Strings.DashNobodyWaits);
        }

        foreach (var row in rows)
        {
            yield return WaitRow(row);
        }
    }

    private FrameworkElement WaitRow(WaitingRow row)
    {
        var grid = new Grid { Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 7, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(WaitSign + PlanLook.SignGap) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var mark = PlanLook.Lined(SignMark.Create(row.Sign));
        mark.HorizontalAlignment = HorizontalAlignment.Center;
        mark.VerticalAlignment = VerticalAlignment.Top;
        mark.Width = WaitSign;
        grid.Children.Add(mark);
        var words = new StackPanel();
        var what = PlanLook.Small(row.What, "Muted");
        what.TextTrimming = TextTrimming.CharacterEllipsis;
        words.Children.Add(what);
        var meta = PlanLook.Small(row.Meta, "QuietText");
        meta.TextTrimming = TextTrimming.CharacterEllipsis;
        words.Children.Add(meta);
        Grid.SetColumn(words, 1);
        grid.Children.Add(words);
        grid.ToolTip = row.What;
        Brighten(grid, what);
        PlanLook.OnClick(grid, () => openSession(row.Session));
        return grid;
    }

    /// A day or a month: «вс, 6 декабря · закрыто 16» or «декабрь · 2 выпуска», and its list by
    /// deck.
    private IEnumerable<FrameworkElement> Column(DashBoard board, int index)
    {
        var column = board.Columns[index];
        var week = board.Scale == DashScale.Week;
        var title = week
            ? string.Format(CultureInfo.CurrentCulture, Strings.DashDayClosed, DashLook.Weekday(column.Day), DashLook.LongDate(column.Day), column.Count)
            : DashLook.Month(column.Day) + " · " + OfficeLook.Counted(column.Count, Strings.DashShippedOne, Strings.DashShippedFew, Strings.DashShippedMany);
        yield return PlanLook.Label(title, first: true);
        if (column.Count == 0)
        {
            yield return Note(week ? Strings.DashEmptyDay : Strings.DashEmptyMonth);
        }

        // One deck closed the whole day: the title already says its count.
        var counted = column.Groups.Count(group => group.Items.Count > 0) > 1;
        foreach (var line in ByDeck(column.Groups, board.Scale, null, counted))
        {
            yield return line;
        }
    }

    /// A deck: «Aiko за 7 дней» and what it did in the window.
    private IEnumerable<FrameworkElement> Deck(DashBoard board, string deck)
    {
        var format = board.Scale == DashScale.Week ? Strings.DashDeckWeek : Strings.DashDeckQuarter;
        yield return PlanLook.Label(string.Format(CultureInfo.CurrentCulture, format, look.DeckName(deck)), first: true);
        var items = board.Items.Where(item => item.Deck == deck).OrderBy(item => item.At).ToList();
        foreach (var line in ByDeck([new DashGroup(deck, items)], board.Scale, deck, counted: true))
        {
            yield return line;
        }
    }

    /// The groups of a list: the head of each deck, a click selects the deck, then its lines.
    private IEnumerable<FrameworkElement> ByDeck(IReadOnlyList<DashGroup> groups, DashScale scale, string? picked, bool counted)
    {
        foreach (var group in groups.Where(group => group.Items.Count > 0))
        {
            yield return look.DeckHead(group.Deck, counted ? group.Items.Count : null, group.Deck == picked, () => select(DashPick.OfDeck(group.Deck)));
            foreach (var item in group.Items)
            {
                yield return Line(item, scale);
            }
        }
    }

    /// A line of a list: the title muted, ink under the mouse, and quiet when it was done: the time
    /// of a card, the day and the cards of a release. A click selects it.
    private FrameworkElement Line(DashItem item, DashScale scale)
    {
        var text = PlanLook.Small("", "Muted");
        text.TextWrapping = TextWrapping.Wrap;
        var title = new Run(scale == DashScale.Week ? item.Title : ReleaseTitle(item.Key, " "));
        text.Inlines.Add(title);
        var when = scale == DashScale.Week
            ? DashLook.Time(item.At)
            : DashLook.LongDate(DateOnly.FromDateTime(item.At.ToLocalTime().DateTime)) + " · " + OfficeLook.Cards(Cards(item.Key).Count);
        text.Inlines.Add(new Run(" " + when) { Foreground = Tokens.Brush("QuietText") });
        var holder = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 6, 0, 0), Child = text };
        var ink = new SolidColorBrush(((SolidColorBrush)Tokens.Brush("Muted")).Color);
        title.Foreground = ink;
        Widgets.FadeOnHover(holder, ink, "Muted", "Ink");
        PlanLook.OnClick(holder, () => select(DashPick.OfItem(item.Key)));
        return holder;
    }

    /// A card: its deck and release with the time it was closed, its title and its checklist.
    private IEnumerable<FrameworkElement> Card(DashBoard board, PlanKey key)
    {
        if (board.Find(key) is not { } item || Office(key) is not { } office || FindCard(office, key.Number) is not { } card)
        {
            yield break;
        }

        var release = card.Release is { } number ? office.Office.FindRelease(number)?.Name : null;
        var deck = look.DeckName(item.Deck);
        yield return Group(item.Deck, release is null ? deck : deck + " · " + release, DashLook.Time(item.At));
        yield return Title(card.Title);
        var checklist = Checklist.Items(card.Description);
        if (checklist.Count == 0)
        {
            yield return Note(Strings.PlanNoChecklist);
        }

        foreach (var point in checklist)
        {
            yield return PlanLook.Item(point.Done, point.Text);
        }
    }

    /// A release: its deck and the day it shipped, its name and version, and its cards.
    private IEnumerable<FrameworkElement> Release(PlanKey key)
    {
        if (Office(key)?.Office.FindRelease(key.Number) is not { ShippedAt: { } shipped } release)
        {
            yield break;
        }

        var day = DashLook.LongDate(DateOnly.FromDateTime(shipped.ToLocalTime().DateTime));
        yield return Group(release.Deck, look.DeckName(release.Deck), string.Format(CultureInfo.CurrentCulture, Strings.DashShippedOn, day));
        yield return Title(ReleaseTitle(key, " · "));
        foreach (var card in Cards(key))
        {
            yield return PlanLook.Item(card.Status == CardStatus.Done, card.Title);
        }
    }

    /// The head of a selected card or release: the icon of its deck, quiet words, and when at the
    /// right.
    private FrameworkElement Group(string deck, string words, string when)
    {
        var row = new DockPanel();
        var icon = look.DeckIcon(deck);
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        var right = PlanLook.Small(when, "QuietText");
        right.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(right, Dock.Right);
        row.Children.Add(right);
        var text = PlanLook.Small(words, "Muted");
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        row.Children.Add(text);
        return row;
    }

    private static TextBlock Title(string title)
    {
        var text = PlanLook.Small(title, "Ink");
        text.TextWrapping = TextWrapping.Wrap;
        text.Margin = new Thickness(0, 6, 0, 4);
        return text;
    }

    private static TextBlock Note(string words)
    {
        var text = PlanLook.Small(words, "Muted");
        text.TextWrapping = TextWrapping.Wrap;
        return text;
    }

    /// The name of a release with its version when it has one.
    private string ReleaseTitle(PlanKey key, string between) =>
        Office(key)?.Office.FindRelease(key.Number) is { } release
            ? release.ToVersion is { Length: > 0 } version ? release.Name + between + version : release.Name
            : "";

    private IReadOnlyList<OfficeCard> Cards(PlanKey release) =>
        Office(release) is { } office ? OfficeDashboard.CardsOf(office, release.Number) : [];

    private DashOffice? Office(PlanKey key) => offices.FirstOrDefault(office => office.Environment == key.Environment);

    private static OfficeCard? FindCard(DashOffice office, int number) =>
        office.Office.FindCard(number) ?? office.Archive.Cards.FirstOrDefault(card => card.Number == number);

    private static void Brighten(UIElement over, TextBlock text)
    {
        var ink = new SolidColorBrush(((SolidColorBrush)Tokens.Brush("Muted")).Color);
        text.Foreground = ink;
        Widgets.FadeOnHover(over, ink, "Muted", "Ink");
    }
}
