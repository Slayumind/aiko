using System.Globalization;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.Core.Office;

/// The limit of an environment in the summary: «42% · сброс через 2 ч 23 м» in the tone of its
/// tab. Text is empty when nothing is known: no value is an empty place.
public sealed record DashLimit(string Environment, string Text, LimitTone Tone);

/// How long a thing waits, in the words of the guard band, and the limit of an environment closer
/// to its end, as the chip of the environment shows it. Cases: spec/cases/office-dashboard (ages).
public static class DashWaiting
{
    /// How long a thing waits: «<1 м», «4 м», «1 ч», «2 д».
    public static string Age(long milliseconds)
    {
        var minutes = Math.Max(0, milliseconds) / 60_000;
        return minutes switch
        {
            < 1 => Strings.SpanUnderMinute,
            < 60 => Format(Strings.SpanMinutes, minutes),
            < 24 * 60 => Format(Strings.DashAgeHours, minutes / 60),
            _ => Format(Strings.DashAgeDays, minutes / (24 * 60)),
        };
    }

    /// The limit the chip of an environment shows and the time to its reset, in the tone of the tab.
    /// Where the environment has two agents, the name of this one stands first: «Codex 90% · сброс
    /// через 3 ч».
    public static DashLimit Limit(string environment, LimitBadge? limit, DateTimeOffset now)
    {
        if (limit is not { } badge)
        {
            return new DashLimit(environment, "", LimitTone.Unknown);
        }

        var agent = AgentCatalog.Find(badge.Agent) is { } named ? named.Name + " " : "";
        var resets = badge.ResetsAt is { } at ? ResetCountdown.Between(now, at) : ResetCountdown.Reset;
        return new DashLimit(environment, agent + Format(Strings.CardPercent, badge.Percent) + " · " + CardText.Resets(resets), badge.Tone);
    }

    private static string Format(string text, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, text, arguments);
}
