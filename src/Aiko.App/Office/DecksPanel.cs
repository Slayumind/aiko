using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App;

/// The panel at the right of the register of decks and of a deck (D-554, DESIGN «Экран — картинка и
/// панель справа»): without a selection the summary of the screen, with one only what is selected.
/// The words are the words of the mockup.
sealed class DecksPanel(PlanLook look)
{
    /// The inside of the panel of the series, as on the mockups: 16 at the sides, 18 above and below.
    private const double Side = 16;
    private const double Top = 18;

    /// The register: the summary of all decks, or the selected deck.
    public FrameworkElement Register(DecksRegister register, string? picked, bool both) =>
        Stack(register.Find(picked ?? "") is { } line ? Deck(line) : Summary(register, both));

    /// A deck: its description and releases, or the selected release or card.
    public FrameworkElement Deck(DeckBoard board, DeckPick? pick, Action<DeckPick> select) => Stack(pick?.Kind switch
    {
        DeckPickKind.Card when board.Find(pick.Number) is { } card => Card(board, card),
        DeckPickKind.Release when board.Releases.Concat(board.Shipped).FirstOrDefault(r => r.Number == pick.Number) is { } release => Release(board, release),
        _ => DeckSummary(board, select),
    });

    private static StackPanel Stack(IEnumerable<FrameworkElement> parts)
    {
        var panel = new StackPanel { Margin = new Thickness(Side, Top, Side, Top) };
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

    /// «Колоды · обе среды»: the decks and areas, the open cards, to do, in work and shipped.
    private static IEnumerable<FrameworkElement> Summary(DecksRegister register, bool both)
    {
        yield return PlanLook.Label(both ? Strings.OfficeDecks + " · " + Strings.PlanBothEnvironments : Strings.OfficeDecks, first: true);
        yield return PlanLook.Pair(Strings.DecksCount, string.Format(CultureInfo.CurrentCulture, Strings.DecksAreas, register.Count, register.Areas));
        yield return PlanLook.Pair(Strings.DecksOpen, Number(register.Open));
        yield return PlanLook.Pair(Strings.OfficeColumnTodo, Number(register.Todo));
        yield return PlanLook.Pair(Strings.DecksInWork, string.Format(CultureInfo.CurrentCulture, Strings.DecksInWorkValue, register.InWork));
        yield return PlanLook.Pair(Strings.DecksShipped, Number(register.Shipped));
    }

    /// A deck of the register: its kind, description, cards by status and releases or goals.
    private IEnumerable<FrameworkElement> Deck(DeckLine line)
    {
        yield return Group(line.Deck.Code, line.Deck.Name + " · " + Kind(line.Area));
        foreach (var part in About(line.Deck, line.Backlog, line.Todo, line.Done))
        {
            yield return part;
        }

        var count = line.Releases.Count.ToString(CultureInfo.CurrentCulture);
        yield return PlanLook.Label(string.Format(CultureInfo.CurrentCulture, line.Area ? Strings.DecksGoalsCount : Strings.DecksReleasesCount, count));
        if (line.Releases.Count == 0)
        {
            yield return PlanLook.Small(line.Area ? Strings.DecksNoGoals : Strings.DecksNoReleases, "Muted");
        }

        foreach (var release in line.Releases)
        {
            yield return ReleaseLine(release, null);
        }

        if (line.Shipped > 0)
        {
            yield return Afterword(string.Format(CultureInfo.CurrentCulture, line.Area ? Strings.DecksReachedCount : Strings.DecksShippedCount, line.Shipped));
        }
    }

    /// A deck without a selection: «Aiko · продукт», the description, the cards by status, the
    /// releases not shipped and the names of the shipped ones.
    private IEnumerable<FrameworkElement> DeckSummary(DeckBoard board, Action<DeckPick> select)
    {
        yield return PlanLook.Label(board.Deck.Name + " · " + Kind(board.Area), first: true);
        foreach (var part in About(board.Deck, board.Backlog, board.Todo, board.Done))
        {
            yield return part;
        }

        if (board.Releases.Count > 0)
        {
            yield return PlanLook.Label(board.Area ? Strings.DeckGoals : Strings.DeckReleases);
        }

        foreach (var release in board.Releases)
        {
            yield return ReleaseLine(release, () => select(DeckPick.OfRelease(release.Number)));
        }

        if (board.Shipped.Count > 0)
        {
            var names = string.Join(", ", board.Shipped.Select(r => r.Name));
            yield return Afterword(string.Format(CultureInfo.CurrentCulture, board.Area ? Strings.DeckReachedList : Strings.DeckShippedList, board.Shipped.Count, names));
        }
    }

    /// A release or a goal of the deck: «Aiko · релиз · декабрь», its name, the criteria and its
    /// cards by status.
    private IEnumerable<FrameworkElement> Release(DeckBoard board, OfficeRelease release)
    {
        var kind = board.Area ? Strings.PlanGoal : Strings.PlanRelease;
        yield return Group(board.Deck.Code, board.Deck.Name + " · " + kind + " · " + PlanLook.MonthWord(release.Month));
        yield return Title(release.Name);
        yield return PlanLook.Pair(Strings.PlanCriteria, PlanLook.CountOf(release.Criteria.Count(c => c.Done), release.Criteria.Count));
        foreach (var column in board.Columns)
        {
            var cards = column.Groups.Where(g => g.Release?.Number == release.Number).Sum(g => g.Cards.Count)
                + column.Shipped.Where(s => s.Release.Number == release.Number).Sum(s => s.Cards);
            yield return PlanLook.Pair(OfficeLook.ColumnName(column.Status), Number(cards));
        }
    }

    /// A card: «Aiko · <release>», its title and its checklist.
    private IEnumerable<FrameworkElement> Card(DeckBoard board, DeckCard card)
    {
        var release = board.Releases.Concat(board.Shipped).FirstOrDefault(r => r.Number == card.Group)?.Name;
        yield return Group(board.Deck.Code, release is null ? board.Deck.Name : board.Deck.Name + " · " + release);
        yield return Title(card.Card.Title);
        var items = Checklist.Items(card.Card.Description);
        if (items.Count == 0)
        {
            yield return PlanLook.Small(Strings.PlanNoChecklist, "Muted");
        }

        foreach (var item in items)
        {
            yield return PlanLook.Item(item.Done, item.Text);
        }
    }

    /// The first sentence of the description of a deck and its cards by status.
    private static IEnumerable<FrameworkElement> About(OfficeDeck deck, int backlog, int todo, int done)
    {
        if (OfficeDecks.Lead(deck.Description) is { Length: > 0 } lead)
        {
            var words = PlanLook.Body(lead, "Ink");
            words.TextWrapping = TextWrapping.Wrap;
            words.Margin = new Thickness(0, 6, 0, 10);
            yield return words;
        }

        yield return PlanLook.Pair(Strings.OfficeColumnBacklog, Number(backlog));
        yield return PlanLook.Pair(Strings.OfficeColumnTodo, Number(todo));
        yield return PlanLook.Pair(Strings.OfficeColumnDone, Number(done));
    }

    /// «13/28  Cards & Decks · декабрь»: a click selects the release when it can.
    private static FrameworkElement ReleaseLine(OfficeRelease release, Action? click)
    {
        var count = string.Format(CultureInfo.InvariantCulture, "{0}/{1}", release.Criteria.Count(c => c.Done), release.Criteria.Count);
        var line = PlanLook.Line(count, "QuietText", release.Name + " · " + PlanLook.MonthWord(release.Month), click);
        line.Margin = new Thickness(0, 4, 0, 0);
        return line;
    }

    /// The head of a selected deck, release or card: the icon of its deck and quiet words.
    private FrameworkElement Group(string deck, string words)
    {
        var row = new DockPanel();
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

    private static TextBlock Afterword(string words)
    {
        var text = PlanLook.Small(words, "Muted");
        text.TextWrapping = TextWrapping.Wrap;
        text.Margin = new Thickness(0, 10, 0, 0);
        return text;
    }

    private static string Kind(bool area) => area ? Strings.DecksArea : Strings.DecksProduct;

    private static string Number(int count) => count.ToString(CultureInfo.CurrentCulture);
}
