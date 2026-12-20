using Aiko.Core.Terminal;

namespace Aiko.Core.Office;

/// One window of an account in the panel of Spend: «5ч  31%  2ч 10м».
public sealed record AccountWindow(string Name, string Percent, LimitStep Step, string Resets);

/// The limits of one agent of an environment in the panel of Spend (AIKO-716): both windows, and under
/// them quiet words when the numbers are old or not there.
public sealed record AccountView(string Agent, IReadOnlyList<AccountWindow> Windows, string Note)
{
    /// A file Aiko cannot read says «нет данных», never a zero. Numbers older than 15 minutes say when
    /// they came and take no colour. Rows: spec/cases/agent-limits, "accounts".
    public static AccountView For(AgentLimit agent, DateTimeOffset now, TimeZoneInfo? zone = null)
    {
        var (id, snapshot) = agent;
        if (!snapshot.HasData)
        {
            return new AccountView(id, [], Strings.SpendNoLimits);
        }

        var old = snapshot.FreshnessAt(now) == DataFreshness.Stale;
        AccountWindow? Window(LimitKind kind) => snapshot.StatusAt(now, kind) is { } status
            ? new AccountWindow(
                CardText.ShortWindowName(kind),
                CardText.Percent(status.Percent),
                old ? LimitStep.Plain : BranchChips.Tone(status.Percent),
                status.IsReset ? Strings.SpendLimitReset : CardText.Countdown(status.Countdown))
            : null;

        return new AccountView(
            id,
            [.. new[] { Window(LimitKind.FiveHour), Window(LimitKind.SevenDay) }.OfType<AccountWindow>()],
            old ? CardText.Format(Strings.TrayLastSeen, CardText.Clock(snapshot.ReceivedAt, zone)) : "");
    }
}
