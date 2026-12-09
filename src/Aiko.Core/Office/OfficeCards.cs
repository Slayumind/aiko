using System.Text.RegularExpressions;

namespace Aiko.Core.Office;

/// The changes of decks and cards. Each one is a pure function: the Office in, the Office after the
/// change or a refusal out. The window and the agent tools both go through here, so a rule such as
/// "no done with an open checklist" holds for both (D-480).
public static partial class OfficeCards
{
    /// A new deck. The decks are the frame of the Office: the agent adds one only when the owner
    /// asked for it (D-469).
    public static OfficeResult AddDeck(OfficeData office, OfficeDeck deck, OfficeActor actor, IReadOnlyCollection<string>? elsewhere = null)
    {
        if (actor == OfficeActor.Agent)
        {
            return OfficeResult.Refused(office, OfficeRefusal.OwnerOnly);
        }

        var code = deck.Code.Trim().ToUpperInvariant();
        if (!DeckCode().IsMatch(code))
        {
            return OfficeResult.Refused(office, OfficeRefusal.BadCode);
        }

        // A code taken in another environment is taken too: one code means one deck in the whole
        // Office (D-529).
        if (office.FindDeck(code) is not null || elsewhere?.Contains(code) == true)
        {
            return OfficeResult.Refused(office, OfficeRefusal.CodeTaken);
        }

        if (string.IsNullOrWhiteSpace(deck.Name))
        {
            return OfficeResult.Refused(office, OfficeRefusal.EmptyTitle);
        }

        return new OfficeResult(office with { Decks = [.. office.Decks, deck with { Code = code, Name = deck.Name.Trim() }] });
    }

    /// A change of the name, kind, icon, colour or description of a deck; its code stays. As with a
    /// new deck, the agent changes one only when the owner asked for it.
    public static OfficeResult EditDeck(OfficeData office, string code, Func<OfficeDeck, OfficeDeck> change, OfficeActor actor)
    {
        if (actor == OfficeActor.Agent)
        {
            return OfficeResult.Refused(office, OfficeRefusal.OwnerOnly);
        }

        if (office.FindDeck(code) is not { } deck)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        var changed = change(deck) with { Code = deck.Code };
        return string.IsNullOrWhiteSpace(changed.Name)
            ? OfficeResult.Refused(office, OfficeRefusal.EmptyTitle)
            : new OfficeResult(office with { Decks = office.Decks.Select(d => d == deck ? changed : d).ToList() });
    }

    /// A new card goes to the end of its horizon, Later when none is said (D-588). A card for a
    /// release joins it only when the owner asked: the make-up of a release is his (D-469).
    public static OfficeResult Add(
        OfficeData office,
        string? deck,
        string title,
        DateTimeOffset now,
        OfficeActor actor,
        string description = "",
        CardType type = CardType.Task,
        Horizon when = Horizon.Later,
        int? release = null)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return OfficeResult.Refused(office, OfficeRefusal.EmptyTitle);
        }

        var code = deck is null ? null : office.FindDeck(deck)?.Code;
        if (deck is not null && code is null)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        if (release is { } number && ReleaseProblem(office, number, actor) is { } problem)
        {
            return OfficeResult.Refused(office, problem);
        }

        var card = new OfficeCard
        {
            Number = office.FirstFreeCard,
            Deck = code,
            Title = title.Trim(),
            Description = description.Trim(),
            Type = type,
            When = when,
            Release = release,
            Order = OfficeDay.End(office, when),
            Created = now,
            DoneAt = when == Horizon.Done ? now : null,
        };
        return new OfficeResult(office with { Cards = [.. office.Cards, card], NextCard = card.Number + 1 }, Number: card.Number);
    }

    public static OfficeResult Edit(OfficeData office, int number, string? title = null, string? description = null, CardType? type = null)
    {
        if (office.FindCard(number) is not { } card)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        if (title is not null && string.IsNullOrWhiteSpace(title))
        {
            return OfficeResult.Refused(office, OfficeRefusal.EmptyTitle);
        }

        // A blocker that blocks cards keeps its type: the cards it blocks would lose their reason.
        if (type is { } newType && newType != CardType.Blocker && card.Blocks.Count > 0)
        {
            return OfficeResult.Refused(office, OfficeRefusal.BlockLoop);
        }

        return Replace(office, card with
        {
            Title = title?.Trim() ?? card.Title,
            Description = description?.Trim() ?? card.Description,
            Type = type ?? card.Type,
        });
    }

    /// Puts the card into a release of its deck, or takes it out with null.
    /// The card goes into a release of any deck, and may name the criterion it serves (D-564).
    /// Taking the card out of its release takes the criterion too.
    public static OfficeResult SetRelease(OfficeData office, int number, int? release, OfficeActor actor, int? criterion = null)
    {
        if (office.FindCard(number) is not { } card)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        if (actor == OfficeActor.Agent)
        {
            return OfficeResult.Refused(office, OfficeRefusal.OwnerOnly);
        }

        if (release is { } wanted && ReleaseProblem(office, wanted, actor) is { } problem)
        {
            return OfficeResult.Refused(office, problem);
        }

        if (criterion is { } id && (release is not { } chosen || office.FindRelease(chosen)?.Criteria.All(c => c.Id != id) != false))
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        // A wave belongs to its release: a card that leaves the release leaves the wave (D-592).
        return Replace(office, card with { Release = release, Criterion = release is null ? null : criterion, Wave = release == card.Release ? card.Wave : null });
    }

    /// Moves a card to a horizon (D-588), above the card before in it or at its end; a card that
    /// stays in its horizon with no before keeps its place. Done needs a closed checklist (D-480)
    /// and keeps the order, so a card done today keeps its place in Today until the day is over. A
    /// card that leaves Done is open again and loses its line of what changed. Now is the time of
    /// «done»; changed is that line, kept only when the card becomes done.
    public static OfficeResult Move(OfficeData office, int number, Horizon when, DateTimeOffset now, int? before = null, string? changed = null)
    {
        if (office.FindCard(number) is not { } card)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        if (when == Horizon.Done && !card.Done && Checklist.Open(card.Description) is > 0 and var open)
        {
            return OfficeResult.Refused(office, OfficeRefusal.OpenChecklist, open);
        }

        var order = before is { } above && office.FindCard(above) is { } next && next.Number != number && next.When == when
            ? Between(office, card, next)
            : card.When == when && before is null ? card.Order
            : when == Horizon.Done ? card.Order
            : OfficeDay.End(office, when);

        // Any move ends a wait for the judge: the owner decided, or the agent took the card back (D-603).
        var moved = card with { When = when, Order = order, Judging = null };
        if (when == Horizon.Done && !card.Done)
        {
            moved = moved with
            {
                DoneAt = now,
                Changed = OfficeText.Line(changed),
                RepeatsOn = OfficeDay.NextRepeat(card.Repeat, DateOnly.FromDateTime(now.DateTime)),
            };
        }
        else if (when != Horizon.Done)
        {
            moved = moved with { DoneAt = null, Changed = null };
        }

        return Replace(office, moved);
    }

    /// Marks a card done: the same change whoever makes it.
    public static OfficeResult Done(OfficeData office, int number, DateTimeOffset now) =>
        Move(office, number, Horizon.Done, now);

    public static OfficeResult Comment(OfficeData office, int number, string body, string author, DateTimeOffset now)
    {
        if (office.FindCard(number) is not { } card)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            return OfficeResult.Refused(office, OfficeRefusal.EmptyTitle);
        }

        return Replace(office, card with { Comments = [.. card.Comments, new OfficeComment { At = now, Author = author, Body = body.Trim() }] });
    }

    public static OfficeResult SetChecklistItem(OfficeData office, int number, int index, bool done) =>
        ChangeDescription(office, number, d => Checklist.Set(d, index, done));

    public static OfficeResult RemoveChecklistItem(OfficeData office, int number, int index) =>
        ChangeDescription(office, number, d => Checklist.Remove(d, index));

    public static OfficeResult AddChecklistItem(OfficeData office, int number, string text) =>
        string.IsNullOrWhiteSpace(text)
            ? OfficeResult.Refused(office, OfficeRefusal.EmptyTitle)
            : ChangeDescription(office, number, d => Checklist.Add(d, text));

    /// The blocker blocks these cards. A card cannot block itself, and cards cannot block each
    /// other in a loop, also through a third card.
    public static OfficeResult Block(OfficeData office, int blocker, IReadOnlyList<int> cards)
    {
        if (office.FindCard(blocker) is not { } card || cards.Any(n => office.FindCard(n) is null))
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        var wanted = card.Blocks.Union(cards).ToList();
        if (wanted.Contains(blocker) || cards.Any(n => Reaches(office, n, blocker)))
        {
            return OfficeResult.Refused(office, OfficeRefusal.BlockLoop);
        }

        return Replace(office, card with { Type = CardType.Blocker, Blocks = wanted });
    }

    public static OfficeResult Unblock(OfficeData office, int blocker, IReadOnlyList<int> cards) =>
        office.FindCard(blocker) is not { } card
            ? OfficeResult.Refused(office, OfficeRefusal.NotFound)
            : Replace(office, card with { Blocks = card.Blocks.Except(cards).ToList() });

    /// The open blockers of a card.
    public static IReadOnlyList<OfficeCard> BlockersOf(OfficeData office, int number) =>
        office.Cards.Where(c => c.Blocks.Contains(number) && !c.Done).ToList();

    /// Deleting a card is the owner's word (D-469). It also leaves the lists of the blockers.
    public static OfficeResult Delete(OfficeData office, int number, OfficeActor actor)
    {
        if (actor == OfficeActor.Agent)
        {
            return OfficeResult.Refused(office, OfficeRefusal.OwnerOnly);
        }

        return office.FindCard(number) is null
            ? OfficeResult.Refused(office, OfficeRefusal.NotFound)
            : new OfficeResult(Without(office, number), Number: number);
    }

    internal static OfficeData Without(OfficeData office, int number) =>
        office with
        {
            Cards = office.Cards
                .Where(c => c.Number != number)
                .Select(c => c.Blocks.Contains(number) ? c with { Blocks = c.Blocks.Where(b => b != number).ToList() } : c)
                .ToList(),
            Sessions = office.Sessions.Select(s => s.Card == number ? s with { Card = null } : s).ToList(),
        };

    internal static OfficeResult Replace(OfficeData office, OfficeCard card) =>
        new(office with { Cards = office.Cards.Select(c => c.Number == card.Number ? card : c).ToList() }, Number: card.Number);

    private static OfficeRefusal? ReleaseProblem(OfficeData office, int number, OfficeActor actor) =>
        actor == OfficeActor.Agent ? OfficeRefusal.OwnerOnly
        : office.FindRelease(number) is not { } release ? OfficeRefusal.NotFound
        : release.Shipped ? OfficeRefusal.Shipped
        : null;

    private static OfficeResult ChangeDescription(OfficeData office, int number, Func<string, string> change) =>
        office.FindCard(number) is not { } card
            ? OfficeResult.Refused(office, OfficeRefusal.NotFound)
            : Replace(office, card with { Description = change(card.Description) });

    /// The order between the card next and the card just above it in its horizon, in the whole
    /// environment: a deck shows its own cards in the same order.
    private static double Between(OfficeData office, OfficeCard moving, OfficeCard next)
    {
        var above = office.Cards
            .Where(c => c.When == next.When && c.Number != moving.Number && (c.Order < next.Order || (c.Order == next.Order && c.Number < next.Number)))
            .Select(c => c.Order)
            .DefaultIfEmpty(next.Order - 2)
            .Max();
        return above == next.Order ? next.Order - 0.5 : (above + next.Order) / 2;
    }

    /// Whether the cards that start blocks lead to target through the blocks between them.
    private static bool Reaches(OfficeData office, int start, int target)
    {
        var seen = new HashSet<int>();
        var queue = new Queue<int>([start]);
        while (queue.TryDequeue(out var number))
        {
            if (number == target)
            {
                return true;
            }

            if (seen.Add(number) && office.FindCard(number) is { } card)
            {
                foreach (var next in card.Blocks)
                {
                    queue.Enqueue(next);
                }
            }
        }

        return false;
    }

    [GeneratedRegex("^[A-Z][A-Z0-9]{1,5}$")]
    private static partial Regex DeckCode();
}
