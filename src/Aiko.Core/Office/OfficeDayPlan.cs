namespace Aiko.Core.Office;

/// The Office of one environment as the day plan sees it. Here is the environment of the session.
public sealed record DayPlanOffice(string Environment, OfficeData Office, bool Here);

/// Why a card is offered for today, from the strongest reason to the weakest.
public enum DayPlanReason
{
    /// It is in "later this week": the order there is the priority (D-492).
    LaterThisWeek,

    /// Its release is promised for this month (D-474).
    ReleaseThisMonth,

    /// It is in To do.
    ToDo,
}

public sealed record DayPlanPick(string Environment, bool Here, OfficeCard Card, DayPlanReason Reason);

/// Norm is the sum of the daily norms of all environments, Taken the cards already in Today in
/// all of them (D-491).
public sealed record DayPlan(int Norm, int Taken, IReadOnlyList<DayPlanPick> Picks)
{
    public int Free => Math.Max(0, Norm - Taken);
}

/// "Plan the day" (D-469): a proposal of cards for Today that fits the norm of the person, read
/// from the Offices of both environments. It plans only Today: a promise for a weekday does not
/// exist (D-492). Nothing changes until the owner agrees and the agent takes the cards.
public static class OfficeDayPlan
{
    public static DayPlan Propose(IReadOnlyList<DayPlanOffice> offices, DateOnly today)
    {
        var norm = offices.Sum(o => o.Office.DailyNorm);
        var taken = offices.Sum(o => OfficeDay.Today(o.Office).Taken);
        var free = Math.Max(0, norm - taken);

        var picks = offices
            .SelectMany(o => Candidates(o, today).Select((pick, index) => (Pick: pick, Index: index)))
            .OrderBy(p => p.Pick.Reason)
            .ThenBy(p => p.Pick.Here ? 0 : 1)
            .ThenBy(p => p.Index)
            .Select(p => p.Pick)
            .Take(free)
            .ToList();
        return new DayPlan(norm, taken, picks);
    }

    /// The cards of one Office that could go into Today, each once, in the order of their reason.
    private static IEnumerable<DayPlanPick> Candidates(DayPlanOffice source, DateOnly today)
    {
        var office = source.Office;
        var free = office.Cards
            .Where(c => c.Status != CardStatus.Done
                && c.Focus?.List is not (FocusList.Today or FocusList.Tomorrow)
                && OfficeCards.BlockersOf(office, c.Number).Count == 0)
            .ToList();

        var week = free.Where(c => c.Focus?.List == FocusList.Week).OrderBy(c => c.Focus!.Order).ThenBy(c => c.Number);

        var releases = OfficeReleases.Column(office, RoadmapColumn.ThisMonth, today)
            .Select((r, i) => (r.Number, i))
            .ToDictionary(p => p.Number, p => p.i);
        var promised = free
            .Where(c => c.Focus is null && c.Release is { } r && releases.ContainsKey(r) && c.Status == CardStatus.Todo)
            .OrderBy(c => releases[c.Release!.Value])
            .ThenBy(c => c.Position)
            .ThenBy(c => c.Number);

        var todo = free
            .Where(c => c.Focus is null && c.Status == CardStatus.Todo && !(c.Release is { } r && releases.ContainsKey(r)))
            .OrderBy(c => c.Deck ?? "")
            .ThenBy(c => c.Position)
            .ThenBy(c => c.Number);

        return week.Select(c => Pick(source, c, DayPlanReason.LaterThisWeek))
            .Concat(promised.Select(c => Pick(source, c, DayPlanReason.ReleaseThisMonth)))
            .Concat(todo.Select(c => Pick(source, c, DayPlanReason.ToDo)));
    }

    private static DayPlanPick Pick(DayPlanOffice source, OfficeCard card, DayPlanReason reason) =>
        new(source.Environment, source.Here, card, reason);
}
