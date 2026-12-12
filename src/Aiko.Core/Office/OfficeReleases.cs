using System.Globalization;

namespace Aiko.Core.Office;

/// The three columns of the roadmap (D-474).
public enum RoadmapColumn
{
    ThisMonth,
    NextMonth,
    Later,
}

/// What a shipped release took: its cards, the days from its first card to the ship, and that day.
public sealed record ShipSummary(int Cards, int Days, DateOnly From);

/// Releases of products and goals of areas, and the roadmap by months. A release has no date, only
/// a month: this month is a promise, next month a forecast, later an intent (D-474). The goal, the
/// criteria and the make-up of a release are the owner's; the agent ticks a criterion after its own
/// check (D-469).
public static class OfficeReleases
{
    public const string MonthFormat = "yyyy-MM";

    public static OfficeResult Add(OfficeData office, string deck, string name, string goal, IReadOnlyList<string> criteria, OfficeActor actor)
    {
        if (actor == OfficeActor.Agent)
        {
            return OfficeResult.Refused(office, OfficeRefusal.OwnerOnly);
        }

        if (office.FindDeck(deck) is not { } found)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return OfficeResult.Refused(office, OfficeRefusal.EmptyTitle);
        }

        var release = new OfficeRelease
        {
            Number = office.FirstFreeRelease,
            Deck = found.Code,
            Name = name.Trim(),
            Goal = goal.Trim(),
            Criteria = criteria.Where(c => !string.IsNullOrWhiteSpace(c))
                .Select((c, i) => new ReleaseCriterion { Id = i + 1, Text = c.Trim() })
                .ToList(),
            Order = office.Releases.Where(r => !r.Shipped && r.Month is null).Select(r => r.Order).DefaultIfEmpty(-1).Max() + 1,
        };
        return new OfficeResult(office with { Releases = [.. office.Releases, release], NextRelease = release.Number + 1 }, Number: release.Number);
    }

    public static OfficeResult Edit(OfficeData office, int number, OfficeActor actor, string? name = null, string? goal = null) =>
        Change(office, number, actor, r => r with { Name = name?.Trim() ?? r.Name, Goal = goal?.Trim() ?? r.Goal });

    public static OfficeResult AddCriterion(OfficeData office, int number, string text, OfficeActor actor) =>
        string.IsNullOrWhiteSpace(text)
            ? OfficeResult.Refused(office, OfficeRefusal.EmptyTitle)
            : Change(office, number, actor, r => r with
            {
                Criteria = [.. r.Criteria, new ReleaseCriterion { Id = r.Criteria.Select(c => c.Id).DefaultIfEmpty(0).Max() + 1, Text = text.Trim() }],
            });

    /// New words for a criterion. Its id and its tick stay.
    public static OfficeResult EditCriterion(OfficeData office, int number, int criterion, string text, OfficeActor actor)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return OfficeResult.Refused(office, OfficeRefusal.EmptyTitle);
        }

        if (office.FindRelease(number) is { } release && release.Criteria.All(c => c.Id != criterion))
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        return Change(office, number, actor, r => r with
        {
            Criteria = r.Criteria.Select(c => c.Id == criterion ? c with { Text = text.Trim() } : c).ToList(),
        });
    }

    /// The criterion goes, and the cards of the release that held it let it go too, as with a wave:
    /// a new criterion may get the same id and must not inherit them. An id the release does not
    /// have is refused, as for an edit.
    public static OfficeResult RemoveCriterion(OfficeData office, int number, int criterion, OfficeActor actor)
    {
        if (office.FindRelease(number) is { } release && release.Criteria.All(c => c.Id != criterion))
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        var result = Change(office, number, actor, r => r with { Criteria = r.Criteria.Where(c => c.Id != criterion).ToList() });
        return result.Done
            ? result with { Office = result.Office with { Cards = [.. result.Office.Cards.Select(c => c.Release == number && c.Criterion == criterion ? c with { Criterion = null } : c)] } }
            : result;
    }

    /// A tick is allowed to the agent after its own check; taking a tick off is the owner's. A
    /// shipped release keeps its ticks as they were when it shipped (D-515). Now is the line of what
    /// a person can do from today (D-553); a tick taken off takes it too.
    public static OfficeResult Tick(OfficeData office, int number, int criterion, bool done, OfficeActor actor, string? now = null)
    {
        if (office.FindRelease(number) is not { } release || release.Criteria.All(c => c.Id != criterion))
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        if (release.Shipped)
        {
            return OfficeResult.Refused(office, OfficeRefusal.Shipped);
        }

        if (!done && actor == OfficeActor.Agent)
        {
            return OfficeResult.Refused(office, OfficeRefusal.OwnerOnly);
        }

        // An open blocker holds its criterion; the other criteria take their ticks (D-564).
        if (done && Holders(office, number, criterion) is var held and > 0)
        {
            return OfficeResult.Refused(office, OfficeRefusal.HeldCriterion, held);
        }

        return Replace(office, release with
        {
            Criteria = release.Criteria.Select(c => c.Id == criterion ? c with { Done = done, Now = done ? OfficeText.Line(now) ?? (c.Done ? c.Now : null) : null } : c).ToList(),
        });
    }

    /// Ships a release or marks a goal reached. Only the owner does it (D-497), and only with every
    /// criterion ticked, as a card is done only with its checklist closed (D-480, D-515).
    public static OfficeResult Ship(OfficeData office, int number, DateTimeOffset now, OfficeActor actor, string? fromVersion = null, string? toVersion = null)
    {
        if (actor != OfficeActor.Owner)
        {
            return OfficeResult.Refused(office, OfficeRefusal.OwnerOnly);
        }

        if (office.FindRelease(number) is { Shipped: false } release && release.Criteria.Count(c => !c.Done) is var open and > 0)
        {
            return OfficeResult.Refused(office, OfficeRefusal.OpenCriteria, open);
        }

        return Change(office, number, actor, r => r with { ShippedAt = now, FromVersion = fromVersion, ToVersion = toVersion });
    }

    /// Deletes a release or a goal that is not shipped. Its cards stay in the deck without a
    /// release (D-515). A session that worked on the release keeps only its card, if it had one.
    public static OfficeResult Delete(OfficeData office, int number, OfficeActor actor)
    {
        if (actor == OfficeActor.Agent)
        {
            return OfficeResult.Refused(office, OfficeRefusal.OwnerOnly);
        }

        if (office.FindRelease(number) is not { } release)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        if (release.Shipped)
        {
            return OfficeResult.Refused(office, OfficeRefusal.Shipped);
        }

        return new OfficeResult(
            office with
            {
                Releases = office.Releases.Where(r => r.Number != number).ToList(),
                Cards = office.Cards.Select(c => c.Release == number ? c with { Release = null } : c).ToList(),
                Sessions = office.Sessions
                    .Where(s => s.Release != number || s.Card is not null)
                    .Select(s => s.Release == number ? s with { Release = null } : s)
                    .ToList(),
            },
            Number: number);
    }

    /// Puts a release into a column of the roadmap, above the release before or at the end. A
    /// promise that was not kept is written down as a move (D-474).
    public static OfficeResult Plan(OfficeData office, int number, RoadmapColumn column, DateOnly today, OfficeActor actor, int? before = null)
    {
        if (actor == OfficeActor.Agent)
        {
            return OfficeResult.Refused(office, OfficeRefusal.OwnerOnly);
        }

        if (office.FindRelease(number) is not { } release)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        if (release.Shipped)
        {
            return OfficeResult.Refused(office, OfficeRefusal.Shipped);
        }

        var month = column switch
        {
            RoadmapColumn.ThisMonth => Month(today),
            RoadmapColumn.NextMonth => Month(today.AddMonths(1)),
            _ => null,
        };
        var moves = release.Month is { } promised && IsPast(promised, today) && month != promised
            ? [.. release.Moves, new ReleaseMove { From = promised, To = month, On = today }]
            : release.Moves;
        var moved = release with { Month = month, Moves = moves };

        var others = Column(office, column, today).Where(r => r.Number != number).ToList();
        var at = before is { } above && others.FindIndex(r => r.Number == above) is >= 0 and var index ? index : others.Count;
        others.Insert(at, moved);
        var ordered = others.Select((r, i) => r with { Order = i }).ToDictionary(r => r.Number);
        return new OfficeResult(
            office with { Releases = office.Releases.Select(r => ordered.TryGetValue(r.Number, out var placed) ? placed : r).ToList() },
            Number: number);
    }

    /// The column a release stands in today. A promise from a month that is over stays in this
    /// month until the owner decides (D-474).
    public static RoadmapColumn ColumnOf(OfficeRelease release, DateOnly today) =>
        release.Month is not { } month ? RoadmapColumn.Later
        : month == Month(today.AddMonths(1)) ? RoadmapColumn.NextMonth
        : string.CompareOrdinal(month, Month(today.AddMonths(1))) > 0 ? RoadmapColumn.Later
        : RoadmapColumn.ThisMonth;

    /// The release was promised for a month that is over and is not shipped: it waits for the owner.
    public static bool IsOverdue(OfficeRelease release, DateOnly today) =>
        !release.Shipped && release.Month is { } month && IsPast(month, today);

    /// The releases and goals of one column that are not shipped, in their order.
    public static IReadOnlyList<OfficeRelease> Column(OfficeData office, RoadmapColumn column, DateOnly today, string? deck = null) =>
        office.Releases
            .Where(r => !r.Shipped && ColumnOf(r, today) == column && (deck is null || r.Deck == deck))
            .OrderBy(r => IsOverdue(r, today) ? 0 : 1)
            .ThenBy(r => r.Order)
            .ThenBy(r => r.Number)
            .ToList();

    /// The roadmap of one deck: the releases not shipped, in the order of the three columns.
    public static IReadOnlyList<OfficeRelease> Roadmap(OfficeData office, string deck, DateOnly today) =>
        [.. Column(office, RoadmapColumn.ThisMonth, today, deck),
         .. Column(office, RoadmapColumn.NextMonth, today, deck),
         .. Column(office, RoadmapColumn.Later, today, deck)];

    /// Whether every criterion has its tick: the register of decks and the roadmap then show the
    /// count in Positive. A release without criteria has nothing closed.
    public static bool CriteriaClosed(int done, int all) => all > 0 && done == all;

    /// How many cards of a release are done, for the release window and the tools of the agent.
    public static (int Done, int All) Progress(OfficeData office, int number)
    {
        var cards = office.Cards.Where(c => c.Release == number).ToList();
        return (cards.Count(c => c.Done), cards.Count);
    }

    /// What a shipped release took, for its summary (D-591): its cards, the day its first card was
    /// made, and the days from then to the ship, at least one. Null for a release not shipped.
    public static ShipSummary? Summary(OfficeData office, int number)
    {
        if (office.FindRelease(number) is not { ShippedAt: { } shipped })
        {
            return null;
        }

        var cards = office.Cards.Where(c => c.Release == number).ToList();
        var from = cards.Count > 0 ? cards.Min(c => c.Created) : shipped;
        var days = Math.Max(1, DateOnly.FromDateTime(shipped.Date).DayNumber - DateOnly.FromDateTime(from.Date).DayNumber);
        return new ShipSummary(cards.Count, days, DateOnly.FromDateTime(from.Date));
    }

    public static string Month(DateOnly date) => date.ToString(MonthFormat, CultureInfo.InvariantCulture);

    private static bool IsPast(string month, DateOnly today) => string.CompareOrdinal(month, Month(today)) < 0;

    private static OfficeResult Change(OfficeData office, int number, OfficeActor actor, Func<OfficeRelease, OfficeRelease> change)
    {
        if (actor == OfficeActor.Agent)
        {
            return OfficeResult.Refused(office, OfficeRefusal.OwnerOnly);
        }

        if (office.FindRelease(number) is not { } release)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        if (release.Shipped)
        {
            return OfficeResult.Refused(office, OfficeRefusal.Shipped);
        }

        var changed = change(release);
        return string.IsNullOrWhiteSpace(changed.Name)
            ? OfficeResult.Refused(office, OfficeRefusal.EmptyTitle)
            : Replace(office, changed);
    }

    private static OfficeResult Replace(OfficeData office, OfficeRelease release) =>
        new(office with { Releases = office.Releases.Select(r => r.Number == release.Number ? release : r).ToList() }, Number: release.Number);

    /// The open blockers that hold a criterion of a release: cards of the type blocker, not done,
    /// that name this release and this criterion (D-564).
    public static int Holders(OfficeData office, int release, int criterion) =>
        office.Cards.Count(card => card.Type == CardType.Blocker && !card.Done && card.Release == release && card.Criterion == criterion);
}
