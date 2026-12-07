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
            archived.Add(office.FindCard(number)! with { ArchivedAt = now, Focus = null });
            office = OfficeCards.Without(office, number);
        }

        return new OfficeBookResult(new OfficeBook(office, book.Archive with { Cards = [.. book.Archive.Cards, .. archived] }));
    }

    /// Brings a card back to the column of its deck it stood in before the archive (D-555). A done
    /// card with open checklist items is not done, so it comes back to To do (D-480). A deck or a release that is gone leaves the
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
        var status = card.Status == CardStatus.Done && Checklist.Open(card.Description) > 0 ? CardStatus.Todo : card.Status;
        var back = card with
        {
            ArchivedAt = null,
            Deck = deck,
            Release = release,
            Status = status,
            DoneAt = status == CardStatus.Done ? card.DoneAt ?? card.ArchivedAt : null,
            Position = OfficeCards.EndOf(office, deck, status),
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

    /// The archive as the window lists it: newest first, found by the title of the card or of its
    /// release as the person types (D-485). A deck code keeps only the cards of that deck.
    public static IReadOnlyList<OfficeCard> Search(OfficeArchive archive, string? query, Func<int, string?> releaseName, string? deck = null)
    {
        var text = query?.Trim() ?? "";
        return archive.Cards
            .Where(c => deck is null || string.Equals(c.Deck, deck, StringComparison.OrdinalIgnoreCase))
            .Where(c => text.Length == 0
                || c.Title.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                || (c.Release is { } r && releaseName(r) is { } name && name.Contains(text, StringComparison.CurrentCultureIgnoreCase)))
            .OrderByDescending(c => c.ArchivedAt)
            .ThenByDescending(c => c.Number)
            .ToList();
    }

    /// The listed cards cut into months, in the order they come (D-485). The month is the one of
    /// the clock the card was archived by: a card archived late on the 31st stays in its month.
    public static IReadOnlyList<ArchiveMonth> Months(IReadOnlyList<OfficeCard> cards)
    {
        var months = new List<ArchiveMonth>();
        var start = 0;
        for (var i = 1; i <= cards.Count; i++)
        {
            if (i == cards.Count || MonthOf(cards[i]) != MonthOf(cards[start]))
            {
                months.Add(new ArchiveMonth(MonthOf(cards[start]), cards.Skip(start).Take(i - start).ToList()));
                start = i;
            }
        }

        return months;
    }

    private static DateOnly MonthOf(OfficeCard card) =>
        card.ArchivedAt is { } at ? new DateOnly(at.Year, at.Month, 1) : DateOnly.MinValue;
}

/// The archived cards of one month. Month is its first day; a card without a date of archiving
/// falls into DateOnly.MinValue.
public sealed record ArchiveMonth(DateOnly Month, IReadOnlyList<OfficeCard> Cards);
