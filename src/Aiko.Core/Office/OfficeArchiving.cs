namespace Aiko.Core.Office;

/// Moves between the Office and its archive. One archive for all decks of an environment (D-470);
/// archiving and deleting are the owner's word (D-469).
public static class OfficeArchiving
{
    public static OfficeBookResult Archive(OfficeBook book, IReadOnlyList<int> numbers, DateTimeOffset now, OfficeActor actor)
    {
        if (actor == OfficeActor.Agent)
        {
            return new OfficeBookResult(book, OfficeRefusal.OwnerOnly);
        }

        if (numbers.Count == 0 || numbers.Any(n => book.Office.FindCard(n) is null))
        {
            return new OfficeBookResult(book, OfficeRefusal.NotFound);
        }

        var office = book.Office;
        var archived = new List<OfficeCard>();
        foreach (var number in numbers.Distinct())
        {
            archived.Add(office.FindCard(number)! with { ArchivedAt = now });
            office = OfficeCards.Without(office, number);
        }

        return new OfficeBookResult(new OfficeBook(office, book.Archive with { Cards = [.. book.Archive.Cards, .. archived] }));
    }

    /// Brings a card back to the horizon it stood in before the archive (D-555), at its end. A done
    /// card with open checklist items is not done, so it comes back to Later (D-480). A deck or a release that is gone leaves the
    /// card in the inbox or without a release. A move that stopped halfway can leave the card in
    /// both files (ArchiveFirst): then the card of the Office stays as it is and the archive only
    /// lets its copy go, so the Office never holds one number twice.
    public static OfficeBookResult Restore(OfficeBook book, int number)
    {
        if (book.Archive.Cards.FirstOrDefault(c => c.Number == number) is not { } card)
        {
            return new OfficeBookResult(book, OfficeRefusal.NotFound);
        }

        var left = book.Archive with { Cards = book.Archive.Cards.Where(c => c.Number != number).ToList() };
        var office = book.Office;
        if (office.FindCard(number) is not null)
        {
            return new OfficeBookResult(book with { Archive = left });
        }

        var deck = office.FindDeck(card.Deck)?.Code;
        var release = card.Release is { } r && office.FindRelease(r) is { } found && found.Deck == deck ? card.Release : null;
        var when = card.Done && Checklist.Open(card.Description) > 0 ? Horizon.Later : card.When;
        var back = card with
        {
            ArchivedAt = null,
            Deck = deck,
            Release = release,
            When = when,
            DoneAt = when == Horizon.Done ? card.DoneAt ?? card.ArchivedAt : null,
            Order = OfficeDay.End(office, when),
        };
        return new OfficeBookResult(new OfficeBook(office with { Cards = [.. office.Cards, back] }, left));
    }

    /// Which file a change writes first when it moves cards between the two: the one that receives
    /// them. A write that stops halfway then leaves a card in both files, never in none. True when
    /// the archive gains a card, so archive.json goes first.
    public static bool ArchiveFirst(OfficeArchive before, OfficeArchive after) =>
        after.Cards.Any(card => before.Cards.All(c => c.Number != card.Number));

    /// Deletes a card from the archive for good, after the dialog in the window (D-485).
    public static OfficeBookResult Delete(OfficeBook book, int number, OfficeActor actor)
    {
        if (actor == OfficeActor.Agent)
        {
            return new OfficeBookResult(book, OfficeRefusal.OwnerOnly);
        }

        return book.Archive.Cards.All(c => c.Number != number)
            ? new OfficeBookResult(book, OfficeRefusal.NotFound)
            : new OfficeBookResult(book with { Archive = book.Archive with { Cards = book.Archive.Cards.Where(c => c.Number != number).ToList() } });
    }
}
