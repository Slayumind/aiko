namespace Aiko.Core.Office;

/// One group of a column of the deck screen: the cards of one release or goal, or of none.
public sealed record BoardGroup(OfficeRelease? Release, IReadOnlyList<OfficeCard> Cards);

/// The deck screen (D-477): three columns of statuses, and inside each column the cards grouped by
/// releases and goals in the order of the roadmap, then the cards without a release, then the
/// shipped releases from the newest. A group with no cards in the column is not shown.
public static class OfficeBoard
{
    public static IReadOnlyList<BoardGroup> Groups(OfficeData office, string deck, CardStatus status, DateOnly today)
    {
        var code = office.FindDeck(deck)?.Code ?? deck;
        var column = OfficeCards.Column(office, code, status);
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
    /// which is not always the end of the column. Done keeps the checklist rule of Place (D-480).
    /// Only the window drags, so the owner acts.
    public static OfficeResult Drop(OfficeData office, int number, CardStatus status, int? before, DateTimeOffset now)
    {
        if (office.FindCard(number) is not { } card)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        if (before is not null)
        {
            return OfficeCards.Place(office, number, status, now, OfficeActor.Owner, before);
        }

        var key = GroupOf(office, card);
        var column = OfficeCards.Column(office, card.Deck, status).Where(c => c.Number != number).ToList();
        var last = column.FindLastIndex(c => GroupOf(office, c) == key);
        if (last >= 0 && last + 1 < column.Count)
        {
            return OfficeCards.Place(office, number, status, now, OfficeActor.Owner, column[last + 1].Number);
        }

        if (status != card.Status)
        {
            return OfficeCards.Place(office, number, status, now, OfficeActor.Owner);
        }

        // The end of its own column: Place keeps the place of a card that stays in its column.
        return OfficeCards.Replace(office, card with { Position = OfficeCards.EndOf(office, card.Deck, status) });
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
}
