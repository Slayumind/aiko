using System.Globalization;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.Core.Office;

/// A session of the terminal as the window knows it now: what it does, its last hook event and
/// since when, in Unix milliseconds. Event is null when no hook spoke yet.
public sealed record LiveSession(string Id, string Name, TerminalActivity Activity, TerminalEventKind? Event, string Detail, long Since);

/// A line of «Ждут тебя»: the sign, what waits, and quiet «4 м · разрешение · session».
public sealed record WaitingRow(string Session, StateSign Sign, string What, string Meta);

/// The limit of an environment in the summary: «42% · сброс через 2 ч 23 м» in the tone of its
/// tab. Text is empty when nothing is known: no value is an empty place.
public sealed record DashLimit(string Environment, string Text, LimitTone Tone);

/// What the dashboard says about the sessions and the limits (D-549, D-550): the sessions that wait
/// for the owner, only the signs where the owner is needed (`~ || ? x`), the newest first; and the
/// limit closer to its end, as the tab of the environment shows it. Cases:
/// spec/cases/office-dashboard.
public static class DashWaiting
{
    /// The sign of a live session, or null when it does not need the owner.
    public static StateSign? SignOf(TerminalActivity activity, TerminalEventKind? lastEvent) => activity switch
    {
        TerminalActivity.Waiting => lastEvent == TerminalEventKind.AsksQuestion ? StateSign.Question : StateSign.Permission,
        TerminalActivity.Done => StateSign.YourTurn,
        TerminalActivity.Exited => StateSign.Stopped,
        _ => null,
    };

    public static IReadOnlyList<WaitingRow> Rows(IEnumerable<LiveSession> sessions, long now) =>
        [.. sessions
            .Select(session => (Session: session, Sign: SignOf(session.Activity, session.Event)))
            .Where(pair => pair.Sign is not null)
            .OrderByDescending(pair => pair.Session.Since)
            .Select(pair => Row(pair.Session, pair.Sign!.Value, now))];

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

    /// The limit of an environment from its snapshot: the window closer to its end and the time to
    /// its reset, in the tone of the tab.
    public static DashLimit Limit(string environment, LimitSnapshot? snapshot, DateTimeOffset now)
    {
        if (snapshot is null || LimitBadge.For(snapshot, now) is not { } badge || snapshot.StatusAt(now, badge.Kind) is not { } status)
        {
            return new DashLimit(environment, "", LimitTone.Unknown);
        }

        var text = Format(Strings.CardPercent, badge.Percent) + " · " + CardText.Resets(status.Countdown);
        return new DashLimit(environment, text, badge.Tone);
    }

    private static WaitingRow Row(LiveSession session, StateSign sign, long now)
    {
        var what = session.Detail.Length > 0 ? session.Detail : session.Name;
        List<string> meta = [Age(now - session.Since), Word(sign)];
        if (what != session.Name)
        {
            meta.Add(session.Name);
        }

        return new WaitingRow(session.Id, sign, what, string.Join(" · ", meta));
    }

    /// The short word of the state in the quiet line: «разрешение», «вопрос».
    private static string Word(StateSign sign) => sign switch
    {
        StateSign.Permission => Strings.DashWaitPermission,
        StateSign.Question => Strings.DashWaitQuestion,
        StateSign.YourTurn => Strings.DashWaitYourTurn,
        _ => Strings.TerminalStopped,
    };

    private static string Format(string text, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, text, arguments);
}
