namespace Aiko.Core.Office;

/// The two Offices after a deck moved, and the new numbers of its cards and releases.
public sealed record DeckMoveResult(
    OfficeBook From,
    OfficeBook To,
    IReadOnlyDictionary<int, int> Cards,
    IReadOnlyDictionary<int, int> Releases,
    OfficeRefusal? Refusal = null)
{
    public bool Done => Refusal is null;
}

/// A deck moves to the Office of another environment whole: its code, its cards with comments,
/// repeats and checklists, its releases with criteria and waves, and its archived cards. A number
/// is unique only inside one Office, so the cards and releases take the first free numbers there;
/// the code stays. Blockers between the cards of the deck keep their link; a link to a card that
/// stays behind is dropped on both sides. The links of sessions to the deck stay behind: a session
/// lives in its own environment. Only the owner moves a deck. Rows: spec/cases/deck-move.
public static class OfficeDeckMove
{
    public static DeckMoveResult Move(OfficeBook from, OfficeBook to, string code, OfficeActor actor)
    {
        if (actor == OfficeActor.Agent)
        {
            return Refused(from, to, OfficeRefusal.OwnerOnly);
        }

        if (from.Office.FindDeck(code) is not { } deck)
        {
            return Refused(from, to, OfficeRefusal.NotFound);
        }

        if (to.Office.FindDeck(deck.Code) is not null)
        {
            return Refused(from, to, OfficeRefusal.CodeTaken);
        }

        bool Ours(string? owner) => string.Equals(owner, deck.Code, StringComparison.OrdinalIgnoreCase);

        var releases = from.Office.Releases.Where(r => Ours(r.Deck)).OrderBy(r => r.Number).ToList();
        var releaseNumbers = Numbered(releases.Select(r => r.Number), to.Office.FirstFreeRelease);

        var cards = from.Office.Cards.Where(c => Ours(c.Deck)).ToList();
        // A card half way into the archive may be in both files: the Office copy is the one that moves.
        var archived = from.Archive.Cards.Where(c => Ours(c.Deck) && cards.All(o => o.Number != c.Number)).ToList();
        var cardNumbers = Numbered(cards.Concat(archived).Select(c => c.Number).Order(), to.Office.FirstFreeCard);

        OfficeCard Renumbered(OfficeCard card) => card with
        {
            Number = cardNumbers[card.Number],
            Release = card.Release is { } r && releaseNumbers.TryGetValue(r, out var release) ? release : null,
            Wave = card.Release is { } w && releaseNumbers.ContainsKey(w) ? card.Wave : null,
            Criterion = card.Release is { } c && releaseNumbers.ContainsKey(c) ? card.Criterion : null,
            Blocks = [.. card.Blocks.Where(cardNumbers.ContainsKey).Select(b => cardNumbers[b])],
        };

        // A card that stays lets go of what moved away: the cards it blocked and a release of the deck.
        OfficeCard Left(OfficeCard card)
        {
            var left = card.Blocks.Any(cardNumbers.ContainsKey)
                ? card with { Blocks = [.. card.Blocks.Where(b => !cardNumbers.ContainsKey(b))] }
                : card;
            return left.Release is { } release && releaseNumbers.ContainsKey(release)
                ? left with { Release = null, Wave = null, Criterion = null }
                : left;
        }

        var fromOffice = from.Office with
        {
            Decks = [.. from.Office.Decks.Where(d => !Ours(d.Code))],
            Cards = [.. from.Office.Cards.Where(c => !Ours(c.Deck)).Select(Left)],
            Releases = [.. from.Office.Releases.Where(r => !Ours(r.Deck))],
            Sessions = [.. from.Office.Sessions.Where(s => !Ours(s.Deck))],
        };
        var toOffice = to.Office with
        {
            Decks = [.. to.Office.Decks, deck],
            Cards = [.. to.Office.Cards, .. cards.Select(Renumbered)],
            Releases = [.. to.Office.Releases, .. releases.Select(r => r with { Number = releaseNumbers[r.Number] })],
            NextCard = to.Office.FirstFreeCard + cardNumbers.Count,
            NextRelease = to.Office.FirstFreeRelease + releaseNumbers.Count,
        };

        return new DeckMoveResult(
            new OfficeBook(fromOffice, from.Archive with { Cards = [.. from.Archive.Cards.Where(c => !Ours(c.Deck)).Select(Left)] }),
            new OfficeBook(toOffice, to.Archive with { Cards = [.. to.Archive.Cards, .. archived.Select(Renumbered)] }),
            cardNumbers,
            releaseNumbers);
    }

    /// Old numbers to new ones, in their order, from the first free number on.
    private static Dictionary<int, int> Numbered(IEnumerable<int> numbers, int first) =>
        numbers.Select((number, at) => (number, at)).ToDictionary(x => x.number, x => first + x.at);

    private static DeckMoveResult Refused(OfficeBook from, OfficeBook to, OfficeRefusal refusal) =>
        new(from, to, new Dictionary<int, int>(), new Dictionary<int, int>(), refusal);
}
