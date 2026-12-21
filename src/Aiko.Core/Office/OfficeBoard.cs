using System.Globalization;
using Aiko.Core.Series;

namespace Aiko.Core.Office;

/// One group of a column of the deck screen: the cards of one release or goal, or of none.
public sealed record BoardGroup(OfficeRelease? Release, IReadOnlyList<OfficeCard> Cards);

/// A card of the deck screen (D-554): its sign (# blocked, [x] done, [ ] open), its checklist and
/// Group, the release of the group it stands in, null for the cards without a release.
public sealed record DeckCard(OfficeCard Card, StateSign Sign, int Ticked, int Total, int? Group)
{
    /// «2/5» of the checklist on the right; a done card and a card without a checklist show none.
    public string? Meta => Sign == StateSign.Done || Total == 0 ? null : string.Format(CultureInfo.InvariantCulture, "{0}/{1}", Ticked, Total);
}

/// The cards of one release or goal in one column, or of none; Meta is «13/28» of its criteria.
public sealed record DeckGroup(OfficeRelease? Release, IReadOnlyList<DeckCard> Cards)
{
    public string? Meta => Release is null ? null : string.Format(CultureInfo.InvariantCulture, "{0}/{1}", Release.Criteria.Count(c => c.Done), Release.Criteria.Count);
}

/// A shipped release folded into one line at the end of Done, with the count of its done cards.
public sealed record DeckShipped(OfficeRelease Release, int Cards);

/// One column of a deck, one horizon of the row: its groups, and in Done the shipped releases folded.
public sealed record DeckColumn(Horizon When, IReadOnlyList<DeckGroup> Groups, IReadOnlyList<DeckShipped> Shipped)
{
    public IReadOnlyList<DeckCard> Cards => [.. Groups.SelectMany(group => group.Cards)];

    /// The cards the column shows: the folded ones of shipped releases are not counted.
    public int Count => Groups.Sum(group => group.Cards.Count);

    /// The cards of the column with the folded ones of shipped releases: the number of its head, the
    /// same as the register of decks counts.
    public int Total => Count + Shipped.Sum(shipped => shipped.Cards);

    /// The bar over the column (AIKO-762): one division per card shown, lit when done; the cards of
    /// one release stand together, a little apart from the next release.
    public IReadOnlyList<BarBlock> Bar => StepBars.Layout([.. Groups.SelectMany(group => group.Cards.Select(card =>
        new BarItem(group.Release?.Number.ToString(CultureInfo.InvariantCulture) ?? "", card.Card.Done ? 1 : 0)))]);

    /// The cards of the column that are done: in Today, the ones done today.
    public int Done => Groups.Sum(group => group.Cards.Count(card => card.Card.Done));

    /// The card after this one in its group, null for the last or for a card of another column: a
    /// card let go there stays where it was.
    public int? NextInGroup(DeckCard card)
    {
        var cards = Cards.ToList();
        var at = cards.FindIndex(c => c.Card.Number == card.Card.Number);
        return at < 0 ? null : cards.Skip(at + 1).FirstOrDefault(c => c.Group == card.Group)?.Card.Number;
    }
}

/// The deck screen (D-588): five columns of the row, the releases or goals not shipped in roadmap
/// order and the shipped ones from the newest.
public sealed record DeckBoard(
    OfficeDeck Deck,
    IReadOnlyList<DeckColumn> Columns,
    int Total,
    IReadOnlyList<OfficeRelease> Releases,
    IReadOnlyList<OfficeRelease> Shipped)
{
    public bool Area => Deck.Kind == DeckKind.Area;

    public DeckCard? Find(int card) => Columns.SelectMany(column => column.Cards).FirstOrDefault(c => c.Card.Number == card);
}

/// The deck screen (D-588): a column for each horizon of the row, and inside each column the cards
/// grouped by releases and goals in the order of the roadmap, then the cards without a release,
/// then the shipped releases from the newest (D-477, D-554). A group with no cards in the column is
/// not shown.
public static class OfficeBoard
{
    public static readonly Horizon[] Row = [Horizon.Today, Horizon.Tomorrow, Horizon.Week, Horizon.Later, Horizon.Done];

    /// The deck screen: the groups of Groups in each column, but in Done the cards of a shipped
    /// release fold into one line per release. Today holds the cards done today with their tick;
    /// Done the others, the newest first. Null when the deck is not in this Office.
    /// Cases: spec/cases/office-decks.
    public static DeckBoard? Board(OfficeData office, string deck, DateOnly today, Func<string, StateSign?>? sessions = null)
    {
        if (office.FindDeck(deck) is not { } found)
        {
            return null;
        }

        var shipped = office.Releases
            .Where(r => r.Shipped && r.Deck == found.Code)
            .OrderByDescending(r => r.ShippedAt)
            .ThenByDescending(r => r.Number)
            .ToList();
        var columns = Row.Select(when => Column(office, found.Code, when, shipped, today, sessions)).ToList();
        return new DeckBoard(found, columns, office.Cards.Count(c => c.Deck == found.Code), OfficeReleases.Roadmap(office, found.Code, today), shipped);
    }

    /// The card a dragged one lands above: the first card of its own group at or after the card it
    /// was let go before. Null is the end of its group (Drop finds it).
    public static int? Before(DeckColumn column, DeckCard moved, int? letGoBefore)
    {
        var cards = column.Cards;
        var from = letGoBefore is { } number ? cards.ToList().FindIndex(c => c.Card.Number == number) : -1;
        return from < 0 ? null : cards.Skip(from).FirstOrDefault(c => c.Group == moved.Group && c.Card.Number != moved.Card.Number)?.Card.Number;
    }

    /// The cards of one deck in one column of the row, in their order. Done shows the newest first,
    /// without the cards done today: they stand in Today.
    public static IReadOnlyList<OfficeCard> Cards(OfficeData office, string? deck, Horizon when) =>
        when == Horizon.Done
            ? [.. office.Cards.Where(c => c.Deck == deck && c.Done && !OfficeDay.DoneOn(c, office.Day)).OrderByDescending(c => c.DoneAt).ThenByDescending(c => c.Number)]
            : [.. OfficeDay.List(office, when).Where(c => c.Deck == deck)];

    public static IReadOnlyList<BoardGroup> Groups(OfficeData office, string deck, Horizon when, DateOnly today)
    {
        var code = office.FindDeck(deck)?.Code ?? deck;
        var column = Cards(office, code, when);
        var shipped = office.Releases
            .Where(r => r.Shipped && r.Deck == code)
            .OrderByDescending(r => r.ShippedAt)
            .ThenByDescending(r => r.Number);

        var groups = new List<BoardGroup>();
        foreach (var release in OfficeReleases.Roadmap(office, code, today))
        {
            Add(groups, release, column.Where(c => GroupOf(office, c) == release.Number));
        }

        // A card whose release is gone or belongs to another deck stands with the cards without one.
        Add(groups, null, column.Where(c => GroupOf(office, c) is null));
        foreach (var release in shipped)
        {
            Add(groups, release, column.Where(c => GroupOf(office, c) == release.Number));
        }

        return groups;
    }

    /// A card let go in a column of the deck screen. It stays in its group (its release), so it
    /// lands above the card before of its group, or at the end of its group when before is null,
    /// which is not always the end of the column. Done keeps the checklist rule of Move (D-480).
    public static OfficeResult Drop(OfficeData office, int number, Horizon when, int? before, DateTimeOffset now)
    {
        if (office.FindCard(number) is not { } card)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        if (before is not null || when == Horizon.Done)
        {
            return OfficeCards.Move(office, number, when, now, before);
        }

        var key = GroupOf(office, card);
        var column = Cards(office, card.Deck, when).Where(c => c.Number != number && !c.Done).ToList();
        var last = column.FindLastIndex(c => GroupOf(office, c) == key);
        if (last >= 0 && last + 1 < column.Count)
        {
            return OfficeCards.Move(office, number, when, now, column[last + 1].Number);
        }

        if (when != card.When)
        {
            return OfficeCards.Move(office, number, when, now);
        }

        // The end of its own column: Move keeps the place of a card that stays in its horizon.
        return OfficeCards.Replace(office, card with { Order = OfficeDay.End(office, when) });
    }

    /// The group a card stands in: its release when the release is of its deck, else none.
    public static int? GroupOf(OfficeData office, OfficeCard card) =>
        card.Release is { } r && office.FindRelease(r) is { } release && release.Deck == card.Deck ? r : null;

    /// The card waits for a blocker that is not done.
    public static bool IsBlocked(OfficeData office, int number) => OfficeCards.BlockersOf(office, number).Count > 0;

    private static void Add(List<BoardGroup> groups, OfficeRelease? release, IEnumerable<OfficeCard> cards)
    {
        var list = cards.ToList();
        if (list.Count > 0)
        {
            groups.Add(new BoardGroup(release, list));
        }
    }

    private static DeckColumn Column(OfficeData office, string deck, Horizon when, IReadOnlyList<OfficeRelease> shipped, DateOnly today, Func<string, StateSign?>? sessions)
    {
        var fold = when == Horizon.Done;
        var groups = Groups(office, deck, when, today)
            .Where(group => !fold || group.Release?.Shipped != true)
            .Select(group => new DeckGroup(group.Release, [.. group.Cards.Select(card => Card(office, card, group.Release?.Number, sessions))]))
            .ToList();
        IReadOnlyList<DeckShipped> folded = fold
            ? [.. shipped.Select(release => new DeckShipped(release, office.Cards.Count(c => c.Deck == deck && c.Done && GroupOf(office, c) == release.Number)))]
            : [];
        return new DeckColumn(when, groups, folded);
    }

    private static DeckCard Card(OfficeData office, OfficeCard card, int? group, Func<string, StateSign?>? sessions)
    {
        var checklist = Checklist.Items(card.Description);
        var session = OfficeSessions.SignOf(office, WorkKind.Card, card.Number, sessions);
        return new DeckCard(card, StateSigns.OfWork(card.Done, IsBlocked(office, card.Number), session), checklist.Count(i => i.Done), checklist.Count, group);
    }
}
