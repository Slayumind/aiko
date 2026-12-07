using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Office;

namespace Aiko.App;

/// The panel at the right of the register of decks and of a deck (D-554, DESIGN «Экран — картинка и
/// панель справа»): only what is selected. Without a selection there is no panel (D-572). The words
/// are the words of the mockup.
sealed class DecksPanel(PlanLook look)
{
    /// The inside of the panel of the series, as on the mockups: 16 at the sides, 18 above and below.
    private const double Side = 16;
    private const double Top = 18;

    /// The selected deck of the register, or null without one.
    public FrameworkElement? Register(DecksRegister register, DeckId? picked) =>
        register.Find(picked) is { } line ? Stack(Deck(line)) : null;

    /// The selected release or card of a deck, or null without one.
    public FrameworkElement? Deck(DeckBoard board, DeckPick? pick) => pick?.Kind switch
    {
        DeckPickKind.Card when board.Find(pick.Number) is { } card => Stack(Card(board, card)),
        DeckPickKind.Release when board.Releases.Concat(board.Shipped).FirstOrDefault(r => r.Number == pick.Number) is { } release => Stack(Release(board, release)),
        _ => null,
    };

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
            yield return ReleaseLine(release);
        }

        if (line.Shipped > 0)
        {
            yield return Afterword(string.Format(CultureInfo.CurrentCulture, line.Area ? Strings.DecksReachedCount : Strings.DecksShippedCount, line.Shipped));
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
    private static FrameworkElement ReleaseLine(OfficeRelease release)
    {
        var count = string.Format(CultureInfo.InvariantCulture, "{0}/{1}", release.Criteria.Count(c => c.Done), release.Criteria.Count);
        var line = PlanLook.Line(count, "QuietText", release.Name + " · " + PlanLook.MonthWord(release.Month), null);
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
