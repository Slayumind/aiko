namespace Aiko.Core.Office;

/// The day against the norm (D-491): taken and done here, and taken in all environments against
/// the sum of their norms. Both is shown only when there is another environment.
public sealed record DayLoad(int Taken, int Done, int Norm, int BothTaken, int BothNorm, bool HasOthers)
{
    public bool Over => Taken > Norm;

    public bool BothOver => BothTaken > BothNorm;

    /// Today already holds the norm of all environments: one more card goes over it.
    public bool Full => (HasOthers ? BothTaken >= BothNorm : Taken >= Norm);
}

/// The row of horizons and the day (D-575, D-588): Today is a promise, Tomorrow a forecast, Week an
/// intent for the end of the week, Later the queue. Repeating cards come into the row by themselves
/// (D-507). Nothing here reads a clock: the caller passes the date, so every rule is a test.
public static class OfficeDay
{
    /// The near part of the row: what the Plan shows in the day scale.
    public static readonly Horizon[] Near = [Horizon.Today, Horizon.Tomorrow, Horizon.Week];

    /// The row a card steps along with Shift+←→: Done is reached only by «done» (D-588).
    public static readonly Horizon[] Steps = [Horizon.Today, Horizon.Tomorrow, Horizon.Week, Horizon.Later];

    /// Moves every open card of a release to a horizon at once, each in its order: the nearer
    /// horizon first, then the order there. A card already there keeps its place. Count says how
    /// many cards came.
    public static OfficeResult MoveRelease(OfficeData office, int release, Horizon when, DateTimeOffset now)
    {
        if (office.FindRelease(release) is null)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        var cards = office.Cards
            .Where(c => c.Release == release && !c.Done && c.When != when)
            .OrderBy(c => c.When)
            .ThenBy(c => c.Order)
            .ThenBy(c => c.Number)
            .Select(c => c.Number)
            .ToList();
        foreach (var number in cards)
        {
            office = OfficeCards.Move(office, number, when, now).Office;
        }

        return new OfficeResult(office, Count: cards.Count, Number: release);
    }

    /// One step along the row (Shift+←→): -1 nearer, +1 farther. A done card and a step past Today or
    /// Later are refused: «done» is a decision of its own (D-480).
    public static OfficeResult Step(OfficeData office, int number, int direction, DateTimeOffset now)
    {
        if (office.FindCard(number) is not { } card)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        var at = Array.IndexOf(Steps, card.When) + Math.Sign(direction);
        return card.Done || at < 0 || at >= Steps.Length
            ? OfficeResult.Refused(office, OfficeRefusal.Edge)
            : OfficeCards.Move(office, number, Steps[at], now);
    }

    /// The cards of one horizon in their order. Today also holds the cards done on the day of the
    /// Office: a card done today keeps its tick there until the day is over (D-588).
    public static IReadOnlyList<OfficeCard> List(OfficeData office, Horizon when) =>
        office.Cards
            .Where(c => c.When == when || (when == Horizon.Today && DoneOn(c, office.Day)))
            .OrderBy(c => c.Order)
            .ThenBy(c => c.Number)
            .ToList();

    /// A done card that was done on this day, by the clock of the place it was done in.
    public static bool DoneOn(OfficeCard card, DateOnly? day) =>
        card.Done && card.DoneAt is { } at && day is { } d && DateOnly.FromDateTime(at.DateTime) == d;

    /// The cards of a horizon that are not done: the day lists before a roll, the queue of Later.
    public static IReadOnlyList<OfficeCard> Open(OfficeData office, Horizon when) =>
        office.Cards.Where(c => c.When == when).OrderBy(c => c.Order).ThenBy(c => c.Number).ToList();

    /// How full the day is: cards taken for today and how many of them are done.
    public static (int Taken, int Done) Today(OfficeData office)
    {
        var today = List(office, Horizon.Today);
        return (today.Count, today.Count(c => c.Done));
    }

    /// How full the day is against the norm of this environment and against the sum of the norms
    /// of all environments: the capacity of the person (D-491). Going over is only shown, never refused.
    public static DayLoad Load(OfficeData office, IEnumerable<OfficeData> others)
    {
        var (taken, done) = Today(office);
        var rest = others.ToList();
        return new DayLoad(
            taken,
            done,
            office.DailyNorm,
            taken + rest.Sum(o => Today(o).Taken),
            office.DailyNorm + rest.Sum(o => o.DailyNorm),
            rest.Count > 0);
    }

    /// The most cards a daily norm can hold: a number past it is a typo, not a plan.
    public const int MaxDailyNorm = 50;

    /// Sets how many cards a day holds in this environment (D-491). A norm is at least one card and
    /// at most MaxDailyNorm; a number outside is brought to the nearest end.
    public static OfficeResult SetDailyNorm(OfficeData office, int norm) =>
        new(office with { DailyNorm = Math.Clamp(norm, 1, MaxDailyNorm) });

    /// Brings the row to this date. On a new day Tomorrow becomes Today behind what was not done
    /// today; on a new week what was not done of Week goes first in Later (D-588). A repeating card
    /// done on an earlier day waits in Later for its next time. Then the repeating cards whose day
    /// has come step in. Safe to call on every read.
    public static OfficeData Roll(OfficeData office, DateOnly today)
    {
        var rolled = office;
        if (office.Day is { } day && today > day)
        {
            var newWeek = WeekStart(today) > WeekStart(day);
            var promise = Open(office, Horizon.Today).Concat(Open(office, Horizon.Tomorrow))
                .Select((card, index) => card with { When = Horizon.Today, Order = index });
            var missed = newWeek ? Open(office, Horizon.Week) : [];
            var head = Head(office);
            var back = missed.Select((card, index) => card with { When = Horizon.Later, Order = head - missed.Count + index });
            var end = End(office, Horizon.Later);
            var waiting = office.Cards
                .Where(c => c.Done && c.Repeat != CardRepeat.None && c.RepeatsOn is not null)
                .Select((card, index) => card with { When = Horizon.Later, DoneAt = null, Order = end + index });
            var changed = promise.Concat(back).Concat(waiting).ToDictionary(c => c.Number);
            rolled = office with
            {
                Cards = office.Cards.Select(c => changed.TryGetValue(c.Number, out var moved) ? moved : c).ToList(),
                Carried = newWeek ? missed.Count : office.Carried,
            };
        }

        return Arrive(rolled with { Day = today }, today);
    }

    /// Skips this time of a repeating card: it goes to Later and comes back next time, with no debt.
    public static OfficeResult Skip(OfficeData office, int number, DateOnly today)
    {
        if (office.FindCard(number) is not { } card)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        return card.Repeat == CardRepeat.None
            ? OfficeResult.Refused(office, OfficeRefusal.NotRepeating)
            : OfficeCards.Replace(office, card with
            {
                When = Horizon.Later,
                Order = card.When == Horizon.Later ? card.Order : End(office, Horizon.Later),
                DoneAt = null,
                RepeatsOn = NextRepeat(card.Repeat, today),
            });
    }

    /// Turns the repeat on or off. A card that starts repeating comes into the row at once: a daily
    /// one today, a weekly one this week.
    public static OfficeResult SetRepeat(OfficeData office, int number, CardRepeat repeat, DateOnly today)
    {
        if (office.FindCard(number) is not { } card)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        var changed = card with
        {
            Repeat = repeat,
            RepeatsOn = repeat == CardRepeat.None || card.Repeat == repeat ? card.RepeatsOn
                : card.When != Horizon.Later ? NextRepeat(repeat, today)
                : today,
        };
        if (repeat == CardRepeat.None)
        {
            changed = changed with { RepeatsOn = null };
        }

        return new OfficeResult(Arrive(OfficeCards.Replace(office, changed).Office, today), Number: number);
    }

    /// The day a repeating card comes back after it was done or skipped on this day.
    public static DateOnly? NextRepeat(CardRepeat repeat, DateOnly from) => repeat switch
    {
        CardRepeat.Daily => from.AddDays(1),
        CardRepeat.Weekly => WeekStart(from).AddDays(7),
        _ => null,
    };

    /// Monday of the week of this date.
    public static DateOnly WeekStart(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    /// The order just past the last card of a horizon.
    internal static double End(OfficeData office, Horizon when) =>
        office.Cards.Where(c => c.When == when).Select(c => c.Order).DefaultIfEmpty(-1).Max() + 1;

    /// The order of the first card of Later: what comes back from the week stands above it.
    private static double Head(OfficeData office) =>
        office.Cards.Where(c => c.When == Horizon.Later).Select(c => c.Order).DefaultIfEmpty(0).Min();

    /// Repeating cards whose day has come: a daily one joins Today at the end, a weekly one comes
    /// first in Week (D-507). Each time starts with its checklist open again (D-518). Only a card in
    /// Later comes back: a card nearer in the row is this time, not yet done, and keeps its ticks and
    /// its place. Either way the next day is set at once, so a time that was not done comes back on
    /// its next day (D-520).
    private static OfficeData Arrive(OfficeData office, DateOnly today)
    {
        // An older Office cleared the day when the card came; such a card gets its next day here.
        foreach (var lost in office.Cards.Where(c => c.Repeat != CardRepeat.None && c.RepeatsOn is null && !c.Done).ToList())
        {
            office = OfficeCards.Replace(office, lost with { RepeatsOn = NextRepeat(lost.Repeat, today) }).Office;
        }

        var due = office.Cards
            .Where(c => c.Repeat != CardRepeat.None && c.RepeatsOn is { } on && on <= today && !c.Done)
            .OrderBy(c => c.Number)
            .ToList();
        foreach (var card in due)
        {
            var next = NextRepeat(card.Repeat, today);
            if (card.When != Horizon.Later)
            {
                office = OfficeCards.Replace(office, card with { RepeatsOn = next }).Office;
                continue;
            }

            var settled = OfficeCards.Replace(office, card with { RepeatsOn = next, Description = Checklist.Reset(card.Description) }).Office;
            var when = card.Repeat == CardRepeat.Daily ? Horizon.Today : Horizon.Week;
            var first = when == Horizon.Week ? Open(settled, Horizon.Week).FirstOrDefault()?.Number : null;
            office = OfficeCards.Move(settled, card.Number, when, default, first).Office;
        }

        return office;
    }
}
