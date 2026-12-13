using System.Globalization;
using Aiko.Core.Terminal;

namespace Aiko.Core.Office;

/// What one part of the summary line says.
public enum DashPartKind
{
    /// The cards of the Plan that are not done yet: today, tomorrow and the week.
    Planned,

    /// The cards taken for today against the norm of the day of all environments.
    Today,

    /// The fullest limit of an environment.
    Limit,

    /// The agents that asked the person and wait for the answer.
    Waiting,
}

/// One part: quiet words and a value. Environment and Percent are set for a limit, Over for a day
/// past its norm.
public sealed record DashPart(DashPartKind Kind, string Words, string Value, string? Environment = null, int? Percent = null, bool Over = false);

/// The line over the picture of this week (D-615): «в плане 41 · сегодня взято 14, свободно 6 ·
/// Personal 31% · ждёт ответа ? 1». The numbers of the plan are those of the Plan, the limit is the
/// one on the chip of the environment, and who waits is who shows `?` on the chip of the agents. A
/// part with nothing to say is not there. Cases: spec/cases/office-dashboard (summaries).
public static class DashSummary
{
    public static IReadOnlyList<DashPart> Parts(PlanBoard plan, IReadOnlyList<(string Environment, int? Percent)> limits, SessionCounts sessions)
    {
        var today = plan.Columns[0];
        return
        [
            new DashPart(DashPartKind.Planned, Strings.DashPlanned, Number(plan.Rows.Count(row => !row.Done))),
            new DashPart(DashPartKind.Today, Strings.DashToday, TodayWords(today.Count, plan.Norm), Over: today.Over),
            .. limits.Where(limit => limit.Percent is not null)
                .Select(limit => new DashPart(DashPartKind.Limit, limit.Environment, Number(limit.Percent!.Value) + "%", limit.Environment, limit.Percent)),
            .. sessions.Waiting > 0 ? [new DashPart(DashPartKind.Waiting, Strings.DashAsks, Number(sessions.Waiting))] : Array.Empty<DashPart>(),
        ];
    }

    /// The line stands over the week that goes now. Over a past one it would speak of other days than
    /// the picture does.
    public static bool Shown(DashBoard board) => board is { Scale: DashScale.Week, Back: 0 };

    /// «взято 14, свободно 6»; a full day names the norm instead: «взято 25, норма 20».
    private static string TodayWords(int taken, int norm) => taken < norm
        ? string.Format(CultureInfo.InvariantCulture, Strings.DashTakenFree, taken, norm - taken)
        : string.Format(CultureInfo.InvariantCulture, Strings.DashTakenNorm, taken, norm);

    private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);
}
