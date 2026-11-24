namespace Aiko.Core.Office;

/// The day against the norm (D-491): taken and done here, and taken in all environments against
/// the sum of their norms. Both is shown only when there is another environment.
public sealed record DayLoad(int Taken, int Done, int Norm, int BothTaken, int BothNorm, bool HasOthers)
{
    public bool Over => Taken > Norm;

    public bool BothOver => BothTaken > BothNorm;
}

/// Focus and the day: Today is a promise, Tomorrow a forecast, later this week an intent without a
/// day (D-492). Repeating cards come into focus by themselves (D-507). Nothing here reads a clock:
/// the caller passes the date, so every rule is a test.
public static class OfficeDay
{
    /// Takes the card into a focus list, above the card before or at the end. A card from the
    /// backlog moves to To do: focus is a plan of work. A must card leaves Today only by the
    /// owner's hand (D-484), so every caller says who acts.
    public static OfficeResult SetFocus(OfficeData office, int number, FocusList list, OfficeActor actor, int? before = null)
    {
        if (office.FindCard(number) is not { } card)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        if (card.Status == CardStatus.Done)
        {
            return OfficeResult.Refused(office, OfficeRefusal.DoneCard);
        }

        if (list != FocusList.Today && KeepsMust(card, actor))
        {
            return OfficeResult.Refused(office, OfficeRefusal.OwnerOnly);
        }

        var others = List(office, list).Where(c => c.Number != number).ToList();
        var at = before is { } above && others.FindIndex(c => c.Number == above) is >= 0 and var index ? index : others.Count;
        var moved = card with
        {
            Status = CardStatus.Todo,
            Position = card.Status == CardStatus.Todo ? card.Position : OfficeCards.EndOf(office, card.Deck, CardStatus.Todo),
            Focus = new CardFocus { List = list, Must = list == FocusList.Today && card.Focus?.Must == true },
        };
        others.Insert(at, moved);
        return new OfficeResult(Reorder(office, others), Number: number);
    }

    /// Takes every open card of a release into a focus list at once, as "focus-set --release" did on
    /// the site: To do before Backlog, each in its order in the deck. A card already in that list
    /// keeps its place. Count says how many cards came in.
    public static OfficeResult FocusRelease(OfficeData office, int release, FocusList list, OfficeActor actor)
    {
        if (office.FindRelease(release) is null)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        var cards = office.Cards
            .Where(c => c.Release == release && c.Status != CardStatus.Done && c.Focus?.List != list)
            .OrderBy(c => c.Status == CardStatus.Todo ? 0 : 1)
            .ThenBy(c => c.Position)
            .Select(c => c.Number)
            .ToList();
        foreach (var number in cards)
        {
            office = SetFocus(office, number, list, actor).Office;
        }

        return new OfficeResult(office, Count: cards.Count, Number: release);
    }

    /// Takes the card out of focus. A must card stays in Today unless the owner takes it out (D-484).
    public static OfficeResult ClearFocus(OfficeData office, int number, OfficeActor actor) =>
        office.FindCard(number) is not { } card ? OfficeResult.Refused(office, OfficeRefusal.NotFound)
        : KeepsMust(card, actor) ? OfficeResult.Refused(office, OfficeRefusal.OwnerOnly)
        : OfficeCards.Replace(office, card with { Focus = null });

    /// The must mark is the owner's: only he sets it and only he takes a must card out of Today
    /// before it is done (D-484). The agent may not, even on his word.
    public static bool KeepsMust(OfficeCard card, OfficeActor actor) => actor != OfficeActor.Owner && card.Focus?.Must == true;

    /// The must mark is the owner's: the agent never sets it (D-484).
    public static OfficeResult SetMust(OfficeData office, int number, bool must, OfficeActor actor)
    {
        if (actor != OfficeActor.Owner)
        {
            return OfficeResult.Refused(office, OfficeRefusal.OwnerOnly);
        }

        if (office.FindCard(number) is not { Focus: { } focus } card)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        return must && focus.List != FocusList.Today
            ? SetMust(SetFocus(office, number, FocusList.Today, actor).Office, number, must, actor)
            : OfficeCards.Replace(office, card with { Focus = focus with { Must = must } });
    }

    /// The cards of one focus list in their order, done ones included.
    public static IReadOnlyList<OfficeCard> List(OfficeData office, FocusList list) =>
        office.Cards.Where(c => c.Focus?.List == list).OrderBy(c => c.Focus!.Order).ThenBy(c => c.Number).ToList();

    /// How full the day is: cards taken for today and how many of them are done.
    public static (int Taken, int Done) Today(OfficeData office)
    {
        var today = List(office, FocusList.Today);
        return (today.Count, today.Count(c => c.Status == CardStatus.Done));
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

    /// The owner ends the day: what is not done goes to tomorrow (D-484).
    public static OfficeData CloseDay(OfficeData office)
    {
        var carried = List(office, FocusList.Today).Where(c => c.Status != CardStatus.Done).ToList();
        var tomorrow = List(office, FocusList.Tomorrow).Concat(carried.Select(c => c with { Focus = c.Focus! with { List = FocusList.Tomorrow } }));
        return Reorder(office, tomorrow.ToList());
    }

    /// Brings focus to this date. On a new day Tomorrow becomes Today, what was not done today stays
    /// in Today, done cards leave focus, and on a new week "later this week" is cleared. Then the
    /// repeating cards whose day has come step in. Safe to call on every read.
    public static OfficeData Roll(OfficeData office, DateOnly today)
    {
        var rolled = office;
        if (office.Day is { } day && today > day)
        {
            var newWeek = WeekStart(today) > WeekStart(day);

            // What was not done stays a promise, ahead of what was planned for the new day.
            var todayList = List(office, FocusList.Today).Concat(List(office, FocusList.Tomorrow))
                .Select(card => Shift(card, newWeek))
                .Where(card => card.Focus is not null)
                .ToList();
            var cards = office.Cards.Select(card => Shift(card, newWeek)).ToList();
            rolled = Reorder(office with { Cards = cards }, todayList);
        }

        return Arrive(rolled with { Day = today }, today);
    }

    /// Skips this time of a repeating card: it leaves focus and comes back next time, with no debt.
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
                Status = CardStatus.Backlog,
                Focus = null,
                DoneAt = null,
                RepeatsOn = NextRepeat(card.Repeat, today),
            });
    }

    /// Turns the repeat on or off. A card that starts repeating comes into focus at once: a daily one
    /// today, a weekly one this week.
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
                : card.Status == CardStatus.Done || card.Focus is not null ? NextRepeat(repeat, today)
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

    private static OfficeCard Shift(OfficeCard card, bool newWeek)
    {
        // A repeating card done on an earlier day waits in the backlog for its next time.
        if (card.Status == CardStatus.Done && card.Repeat != CardRepeat.None && card.RepeatsOn is not null)
        {
            return card with { Status = CardStatus.Backlog, DoneAt = null, Focus = null };
        }

        if (card.Focus is not { } focus)
        {
            return card;
        }

        if (card.Status == CardStatus.Done)
        {
            return card with { Focus = null };
        }

        return focus.List switch
        {
            FocusList.Tomorrow => card with { Focus = focus with { List = FocusList.Today } },
            FocusList.Week when newWeek => card with { Focus = null },
            _ => card,
        };
    }

    /// Repeating cards whose day has come: a daily one joins Today at the end, a weekly one comes
    /// first in "later this week" (D-507). Each time starts with its checklist open again (D-518).
    /// Only a card out of focus comes back: a card still in focus is this time, not yet done, and
    /// keeps its ticks, its must mark and its place. Either way the next day is set at once, so a
    /// time that was not done comes back on its next day (D-520). Arrive is not a person: it acts
    /// as the agent, so it could never take a must card out of Today.
    private static OfficeData Arrive(OfficeData office, DateOnly today)
    {
        // An older Office cleared the day when the card came; such a card gets its next day here.
        foreach (var lost in office.Cards.Where(c => c.Repeat != CardRepeat.None && c.RepeatsOn is null && c.Status != CardStatus.Done).ToList())
        {
            office = OfficeCards.Replace(office, lost with { RepeatsOn = NextRepeat(lost.Repeat, today) }).Office;
        }

        var due = office.Cards
            .Where(c => c.Repeat != CardRepeat.None && c.RepeatsOn is { } on && on <= today && c.Status != CardStatus.Done)
            .OrderBy(c => c.Number)
            .ToList();
        foreach (var card in due)
        {
            var next = NextRepeat(card.Repeat, today);
            if (card.Focus is not null)
            {
                office = OfficeCards.Replace(office, card with { RepeatsOn = next }).Office;
                continue;
            }

            var settled = OfficeCards.Replace(office, card with { RepeatsOn = next, Description = Checklist.Reset(card.Description) }).Office;
            var list = card.Repeat == CardRepeat.Daily ? FocusList.Today : FocusList.Week;
            var first = list == FocusList.Week ? List(settled, FocusList.Week).Where(c => c.Number != card.Number).FirstOrDefault()?.Number : null;
            office = SetFocus(settled, card.Number, list, OfficeActor.Agent, first).Office;
        }

        return office;
    }

    /// Writes the order of one list as 0, 1, 2… for the cards given; other cards stay as they are.
    private static OfficeData Reorder(OfficeData office, IReadOnlyList<OfficeCard> ordered)
    {
        var byNumber = ordered.Select((card, index) => card with { Focus = card.Focus! with { Order = index } })
            .ToDictionary(c => c.Number);
        var cards = office.Cards.Select(c => byNumber.TryGetValue(c.Number, out var placed) ? placed : c).ToList();
        cards.AddRange(byNumber.Values.Where(p => office.Cards.All(c => c.Number != p.Number)));
        return office with { Cards = cards };
    }
}
