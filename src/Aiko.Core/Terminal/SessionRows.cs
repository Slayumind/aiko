namespace Aiko.Core.Terminal;

/// What the mark of a session in the list says (D-293, D-299).
public enum RowState
{
    Working,

    /// A request waits for the person.
    Waiting,

    /// The turn ended and the person has not looked yet.
    Done,

    /// The turn ended and the person has seen it. The row has no mark.
    Read,

    /// No process runs for the session. The second line says when it was used last.
    Asleep,

    /// The program ended by itself (D-351): Enter brings Claude Code back.
    Stopped,
}

/// How long ago a session was used, as the second line of a sleeping row says it.
public enum UsedDay
{
    /// Only the time is shown.
    Today,
    Yesterday,

    /// The date is shown.
    Earlier,
}

/// What a running terminal is doing, as far as Aiko knows it.
public enum TerminalActivity
{
    /// It runs and waits for nothing in particular.
    Idle,
    Working,

    /// Claude Code asks the person something.
    Waiting,

    /// A turn ended and the person has not looked yet.
    Done,

    /// The program ended by itself.
    Exited,
}

/// A terminal that runs for a session, or ran and ended. Line is the last thing it did, in the
/// words of the second line of the row; empty when nothing is known.
public sealed record LiveTerminal(TerminalActivity Activity, string Line)
{
    /// When the terminal came to its activity, in seconds since 1970; zero when nothing is known.
    public long Since { get; init; }

    /// The program of the session could not start (StartProblem): a problem of the row, not a sleep.
    public static LiveTerminal NotStarted => new(TerminalActivity.Exited, Strings.TerminalRowNotStarted);
}

public sealed record SessionRow(string Id, string Name, RowState State, string Line, long LastUsed)
{
    public SessionKind Kind { get; init; } = SessionKind.Agent;

    /// The id of the agent, whose sign stands under the sign of the state (D-661). Empty for a
    /// command line.
    public string Agent { get; init; } = "";

    /// Since when the row is in its state, in seconds since 1970: for a sleeping session when it
    /// was used last. Zero when nothing is known.
    public long Since { get; init; }
}

/// How long a row is in its state, in the one unit the right of the row shows (D-557).
public enum WaitUnit
{
    UnderMinute,
    Minutes,
    Hours,
    Days,
}

/// The time at the right of a row: "4 h", "12 m".
public readonly record struct WaitTime(WaitUnit Unit, int Count);

public sealed record RowGroup(string Folder, string Name, IReadOnlyList<SessionRow> Rows);

/// The list of sessions of one environment as rows, and the count for the tab of the environment.
public static class SessionRows
{
    /// Whether the program of a session with this state still runs: closing the session then
    /// stops it, and the tick that closes it says so (D-531).
    public static bool Runs(RowState state) => state is not (RowState.Asleep or RowState.Stopped);

    /// Whether the name and the second line of a row are quiet: a sleeping session steps back, as
    /// the names of the folders do (D-538).
    public static bool Quiet(RowState state) => state == RowState.Asleep;

    /// The sign left of the name (D-552), from the one table of StateSigns.
    public static Series.StateSign? Sign(SessionRow row) => Series.StateSigns.Of(row.State);

    /// The time at the right of a row (D-557): how long it waits for the person, for the signs
    /// `~ ? /`, or how long it sleeps, for `-`. A working row and a row with no sign show
    /// nothing: the sign already says "now". Null when there is nothing to show.
    /// Rows: spec/cases/terminal-window, "times".
    public static WaitTime? Time(SessionRow row, long nowSeconds)
    {
        if (Sign(row) is not { } sign || !(Series.StateSigns.NeedsYou(sign) || sign == Series.StateSign.Asleep) || row.Since <= 0)
        {
            return null;
        }

        var seconds = Math.Max(0, nowSeconds - row.Since);
        return seconds switch
        {
            < 60 => new WaitTime(WaitUnit.UnderMinute, 0),
            < 3600 => new WaitTime(WaitUnit.Minutes, (int)(seconds / 60)),
            < 86400 => new WaitTime(WaitUnit.Hours, (int)(seconds / 3600)),
            _ => new WaitTime(WaitUnit.Days, (int)(seconds / 86400)),
        };
    }

    /// The time in the words of the strings: "4 h", "<1 m".
    public static string TimeText(WaitTime time) => time.Unit switch
    {
        WaitUnit.UnderMinute => Strings.SpanUnderMinute,
        WaitUnit.Minutes => string.Format(System.Globalization.CultureInfo.InvariantCulture, Strings.SpanMinutes, time.Count),
        WaitUnit.Hours => string.Format(System.Globalization.CultureInfo.InvariantCulture, Strings.SpanHours, time.Count),
        _ => string.Format(System.Globalization.CultureInfo.InvariantCulture, Strings.SpanDays, time.Count),
    };

    /// The second line of a row (D-661): what the session did last, or its state in a word. A
    /// command line says what it is: its sign and its name say the rest.
    /// Rows: spec/cases/terminal-window, "says".
    public static string Says(SessionRow row) =>
        row.Line.Length > 0 ? row.Line
        : row.Kind == SessionKind.Shell ? Strings.TerminalRowShell
        : row.State switch
        {
            RowState.Working => Strings.TerminalEventThinking,
            RowState.Waiting => Strings.TerminalEventAsksQuestion,
            RowState.Done => Strings.TerminalRowAnswered,
            RowState.Asleep => Strings.TerminalRowAsleep,
            RowState.Stopped => Strings.TerminalStopped,
            _ => Strings.TerminalRowReady,
        };

    /// The question in a row that is asked to close (D-557): a working session is stopped by the
    /// close, and the question says so. A session that waits or sleeps loses nothing.
    public static string CloseQuestion(RowState state) =>
        state == RowState.Working ? Strings.TerminalStopAndCloseAsk : Strings.TerminalCloseAsk;

    /// live gives the terminal of a session, or null when none was started. pinned is the Office
    /// folder of the environment: its group comes first, also with no rows (D-496). bound are the
    /// project folders of the environment: they stay in the list with no rows too (D-557).
    public static IReadOnlyList<RowGroup> For(TerminalSessions sessions, string environment, Func<string, LiveTerminal?> live, string? pinned = null, IReadOnlyList<string>? bound = null) =>
        [.. sessions.Groups(environment, pinned, bound).Select(group => new RowGroup(
            group.Folder,
            group.Name,
            [.. group.Sessions.Select(session => Row(session, live(session.Id)))]))];

    /// How many sessions of the environment wait for the person.
    public static int Waiting(TerminalSessions sessions, string environment, Func<string, LiveTerminal?> live) =>
        Counts(sessions, environment, live).Waiting;

    /// What the open sessions of the environment do: the numbers on its tab (D-587).
    public static SessionCounts Counts(TerminalSessions sessions, string environment, Func<string, LiveTerminal?> live) =>
        SessionCounts.Of(sessions.Open(environment).Select(session => (session.Id, live(session.Id)?.Activity ?? TerminalActivity.Idle)));

    /// The day a session was used on, counted by the clock of the person: offsetMinutes is how far
    /// that clock is from UTC. A time that is still to come reads as today.
    public static UsedDay DayOf(long usedSeconds, long nowSeconds, int offsetMinutes)
    {
        const long Day = 86400;
        var shift = offsetMinutes * 60L;
        var days = Math.Max(0, FloorDay(nowSeconds + shift, Day) - FloorDay(usedSeconds + shift, Day));
        return days switch
        {
            0 => UsedDay.Today,
            1 => UsedDay.Yesterday,
            _ => UsedDay.Earlier,
        };
    }

    private static long FloorDay(long seconds, long day) => (seconds - (((seconds % day) + day) % day)) / day;

    private static SessionRow Row(TerminalSession session, LiveTerminal? terminal)
    {
        var state = terminal?.Activity switch
        {
            null => RowState.Asleep,
            TerminalActivity.Working => RowState.Working,
            TerminalActivity.Waiting => RowState.Waiting,
            TerminalActivity.Done => RowState.Done,
            TerminalActivity.Exited => RowState.Stopped,
            _ => RowState.Read,
        };

        // A sleeping session says when it was used, not what it did last.
        var asleep = state == RowState.Asleep;
        return new SessionRow(session.Id, session.Name, state, asleep ? "" : terminal?.Line ?? "", session.LastUsed)
        {
            Kind = session.Kind,
            Agent = session.Kind == SessionKind.Shell ? "" : session.Agent,
            Since = asleep ? session.LastUsed : terminal?.Since ?? 0,
        };
    }
}
