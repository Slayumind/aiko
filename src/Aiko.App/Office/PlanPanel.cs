using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.App;

/// The panel at the right of the Plan (DESIGN, «Экран — картинка и панель справа»): without a
/// selection the summary of the day or of the month with the table of decks; with one, only what is
/// selected: a card, a release, a deck or a column. The words are the words of the mockup.
sealed class PlanPanel(PlanLook look, IReadOnlyList<OfficeStore> stores, IReadOnlyList<string> columnNames, Action<PlanPick> select)
{
    /// The inside of the panel of the series, as on the mockups: 16 at the sides, 18 above and below.
    private const double Side = 16;
    private const double Top = 18;

    /// The panel for the board and the selection. day is the board of the day scale: a release
    /// lists its cards in the week's plan in both scales.
    public FrameworkElement Show(PlanBoard board, PlanBoard day, PlanPick? pick, DateOnly today)
    {
        var panel = new StackPanel { Margin = new Thickness(Side, Top, Side, Top) };
        var parts = pick?.Kind switch
        {
            null => board.Scale == PlanScale.Day ? DaySummary(board, today) : MonthSummary(board),
            PlanPickKind.Card => Card(pick.Item!),
            PlanPickKind.Release => Release(pick.Item!, day),
            PlanPickKind.Deck => Deck(board, pick.Deck!),
            _ => Column(board, pick.Column),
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

    private IEnumerable<FrameworkElement> DaySummary(PlanBoard board, DateOnly today)
    {
        var date = today.ToDateTime(TimeOnly.MinValue).ToString(Strings.PlanDateFormat, OfficeLook.Culture);
        yield return PlanLook.Label(string.Format(CultureInfo.CurrentCulture, Strings.PlanTodayDate, date), first: true);
        yield return PlanLook.Pair(Strings.PlanTaken, PlanLook.CountOf(board.Taken, board.Norm), board.Over);
        yield return PlanLook.Pair(Strings.PlanDone, board.Done.ToString(CultureInfo.CurrentCulture));
        yield return PlanLook.Pair(Strings.PlanFree, board.Free.ToString(CultureInfo.CurrentCulture));
        foreach (var load in board.Loads)
        {
            yield return PlanLook.Pair(load.Environment, PlanLook.CountOf(load.Taken, load.Norm), load.Over);
        }

        foreach (var line in DeckTable(board, Strings.PlanColumnToday, Strings.PlanColumnWeek))
        {
            yield return line;
        }
    }

    private IEnumerable<FrameworkElement> MonthSummary(PlanBoard board)
    {
        yield return PlanLook.Label(columnNames[0], first: true);
        yield return PlanLook.Pair(Strings.PlanReleases, string.Format(CultureInfo.CurrentCulture, Strings.PlanGoalsCount, board.Releases, board.Goals));
        yield return PlanLook.Pair(Strings.PlanCriteria, PlanLook.CountOf(board.Ticked, board.Criteria));
        foreach (var line in DeckTable(board, Strings.PlanColumnMonth, Strings.PlanColumnAll))
        {
            yield return line;
        }
    }

    /// The decks of the scale with their rows in the first column and in all; a click selects one.
    private IEnumerable<FrameworkElement> DeckTable(PlanBoard board, string first, string all)
    {
        var head = look.TableLine(null, Strings.PlanDecks, first, all, null);
        head.Margin = new Thickness(0, 30, 0, 2);
        yield return head;
        foreach (var line in board.DeckLines)
        {
            yield return look.TableLine(
                line.Deck,
                look.DeckName(line.Deck),
                line.First.ToString(CultureInfo.CurrentCulture),
                line.All.ToString(CultureInfo.CurrentCulture),
                () => select(PlanPick.OfDeck(line.Deck)));
        }
    }

    /// A card: its deck and release, its title and its checklist.
    private IEnumerable<FrameworkElement> Card(PlanKey key)
    {
        var office = Office(key);
        if (office?.FindCard(key.Number) is not { } card)
        {
            yield break;
        }

        var release = card.Release is { } number ? office.FindRelease(number)?.Name : null;
        yield return Group(card.Deck ?? "", release is null ? look.DeckName(card.Deck ?? "") : look.DeckName(card.Deck ?? "") + " · " + release);
        yield return Title(card.Title);
        var items = Checklist.Items(card.Description);
        if (items.Count == 0)
        {
            yield return PlanLook.Small(Strings.PlanNoChecklist, "Muted");
        }

        foreach (var item in items)
        {
            yield return PlanLook.Item(item.Done, item.Text);
        }
    }

    /// A release or a goal: its deck and kind, name, goal, cards and criteria, and its cards in the
    /// plan of the week.
    private IEnumerable<FrameworkElement> Release(PlanKey key, PlanBoard day)
    {
        var office = Office(key);
        if (office?.FindRelease(key.Number) is not { } release)
        {
            yield break;
        }

        var goal = office.FindDeck(release.Deck)?.Kind == DeckKind.Area;
        yield return Group(release.Deck, look.DeckName(release.Deck) + " · " + (goal ? Strings.PlanGoal : Strings.PlanRelease));
        yield return Title(release.Name);
        if (release.Goal.Length > 0)
        {
            var words = PlanLook.Small(release.Goal, "QuietText");
            words.TextWrapping = TextWrapping.Wrap;
            words.Margin = new Thickness(0, 0, 0, 6);
            yield return words;
        }

        var (done, all) = OfficeReleases.Progress(office, release.Number);
        yield return PlanLook.Pair(Strings.PlanCards, PlanLook.CountOf(done, all));
        yield return PlanLook.Pair(Strings.PlanCriteria, PlanLook.CountOf(release.Criteria.Count(c => c.Done), release.Criteria.Count));
        yield return PlanLook.Label(Strings.PlanCriteria);
        foreach (var criterion in release.Criteria)
        {
            yield return PlanLook.Item(criterion.Done, criterion.Text);
        }

        var cards = day.Rows.Where(row => row.Release == key).ToList();
        if (cards.Count > 0)
        {
            yield return PlanLook.Label(string.Format(CultureInfo.CurrentCulture, Strings.PlanInWeek, cards.Count));
            foreach (var row in cards)
            {
                yield return Line(row, PlanScale.Day, null);
            }
        }
    }

    /// A deck: its rows by the columns of the scale.
    private IEnumerable<FrameworkElement> Deck(PlanBoard board, string deck)
    {
        var name = look.DeckName(deck);
        yield return PlanLook.Label(string.Format(CultureInfo.CurrentCulture, board.Scale == PlanScale.Day ? Strings.PlanDeckWeek : Strings.PlanDeckMonths, name), first: true);
        foreach (var column in board.Columns)
        {
            var rows = column.Rows.Where(row => row.Deck == deck).ToList();
            if (rows.Count == 0)
            {
                continue;
            }

            yield return PlanLook.Label(columnNames[column.Index] + " · " + rows.Count.ToString(CultureInfo.CurrentCulture));
            foreach (var row in rows)
            {
                yield return Line(row, board.Scale, board);
            }
        }
    }

    /// A column: its rows by deck.
    private IEnumerable<FrameworkElement> Column(PlanBoard board, int index)
    {
        var column = board.Columns[index];
        yield return PlanLook.Label(columnNames[index] + " · " + column.Count.ToString(CultureInfo.CurrentCulture), first: true);
        if (column.Count == 0)
        {
            yield return PlanLook.Small(Strings.PlanEmptyColumn, "Muted");
        }

        foreach (var group in column.Groups)
        {
            yield return look.DeckHead(group.Deck, group.Rows.Count, selected: false, () => select(PlanPick.OfDeck(group.Deck)));
            foreach (var row in group.Rows)
            {
                yield return Line(row, board.Scale, board);
            }
        }
    }

    /// A line of a list: the sign of a card or the count of a release; a click selects it when it
    /// stands on the board.
    private FrameworkElement Line(PlanRow row, PlanScale scale, PlanBoard? board)
    {
        var (sign, tone) = scale == PlanScale.Day && row.Sign is { } state
            ? (StateSigns.Text(state), SignMark.Tone(StateSigns.Tone(state)))
            : (PlanLook.Ratio(row), "QuietText");
        Action? click = board is null ? null : () => select(PlanSelection.OfRow(row, scale));
        var line = PlanLook.Line(sign, tone, row.Title, click);
        line.Margin = new Thickness(0, 4, 0, 0);
        return line;
    }

    /// The head of a selected card or release: the icon of its deck and quiet words.
    private FrameworkElement Group(string deck, string words)
    {
        var row = new DockPanel { Margin = new Thickness(0) };
        var icon = look.DeckIcon(deck);
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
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

    private OfficeData? Office(PlanKey key) => stores.FirstOrDefault(store => store.Environment.Name == key.Environment)?.Office;
}
