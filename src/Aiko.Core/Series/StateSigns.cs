using Aiko.Core.Terminal;

namespace Aiko.Core.Series;

/// The state of a row: one sign left of its name, in every list, on the island and on the tabs
/// (D-552). Every sign is one character, and no two signs share it (D-571). In a row it stands in
/// brackets, «[~]», a column three characters wide; in a count on the island and the tabs it stands
/// alone. The word of the state is only in the tip of the sign.
public enum StateSign
{
    /// `*` a session works.
    Working,

    /// `-` a session sleeps: no program runs.
    Asleep,

    /// `~` the agent made its move and waits for the person.
    YourTurn,

    /// `|` a session waits for a permission.
    Permission,

    /// `?` the agent asked a question.
    Question,

    /// `/` a session stopped by itself.
    Stopped,

    /// `!` a checklist item the judge did not accept.
    NotAccepted,

    /// `#` a card is blocked.
    Blocked,

    /// ` ` an item or a card is open: «[ ]» in a row.
    Open,

    /// `x` an item or a card is done: «[x]» in a row.
    Done,
}

/// The colour of a sign, one palette for all (D-552): Caution means the person is needed, Positive
/// means done, Muted means it goes on, Quiet means rest. Red is never a state: it is only delete and
/// close.
public enum SignTone
{
    Muted,
    Quiet,
    Caution,
    Positive,
}

/// The one table of the state signs: the character, the colour and the word of the tip.
/// Rows: spec/cases/series, "signs".
public static class StateSigns
{
    public static string Text(StateSign sign) => sign switch
    {
        StateSign.Working => "*",
        StateSign.Asleep => "-",
        StateSign.YourTurn => "~",
        StateSign.Permission => "|",
        StateSign.Question => "?",
        StateSign.Stopped => "/",
        StateSign.NotAccepted => "!",
        StateSign.Blocked => "#",
        StateSign.Open => " ",
        _ => "x",
    };

    /// The sign as a row shows it: in brackets, as wide as «[x]».
    public static string InRow(StateSign sign) => "[" + Text(sign) + "]";

    public static SignTone Tone(StateSign sign) => sign switch
    {
        StateSign.Working => SignTone.Muted,
        StateSign.Asleep or StateSign.Open => SignTone.Quiet,
        StateSign.Done => SignTone.Positive,
        _ => SignTone.Caution,
    };

    /// The word of the state, for the tip of the sign.
    public static string Word(StateSign sign) => sign switch
    {
        StateSign.Working => Strings.TerminalWorking,
        StateSign.Asleep => Strings.TerminalAsleep,
        StateSign.YourTurn => Strings.SignYourTurn,
        StateSign.Permission => Strings.SignPermission,
        StateSign.Question => Strings.SignQuestion,
        StateSign.Stopped => Strings.TerminalStopped,
        StateSign.NotAccepted => Strings.SignNotAccepted,
        StateSign.Blocked => Strings.SignBlocked,
        StateSign.Open => Strings.SignOpen,
        _ => Strings.SignDone,
    };

    /// The island and the tabs of the environments count only the signs where the person is
    /// needed: `~ | ? /`.
    public static bool NeedsYou(StateSign sign) =>
        sign is StateSign.YourTurn or StateSign.Permission or StateSign.Question or StateSign.Stopped;

    /// The sign of a session row. A row the person has seen has none, as before. A waiting row is
    /// a permission: the hook does not tell a question apart yet.
    public static StateSign? Of(RowState state) => state switch
    {
        RowState.Working => StateSign.Working,
        RowState.Waiting => StateSign.Permission,
        RowState.Done => StateSign.YourTurn,
        RowState.Asleep => StateSign.Asleep,
        RowState.Stopped => StateSign.Stopped,
        _ => null,
    };

    /// The sign of a checklist item: done or open.
    public static StateSign Of(bool done) => done ? StateSign.Done : StateSign.Open;

    /// What an open session is doing, for the row of the card or release it works on. Unlike the
    /// list of sessions it does not care whether the person has seen it: a card says that its
    /// session waits for the person as long as it does. No terminal is a session asleep.
    public static StateSign OfSession(TerminalActivity? activity, bool asks = false) => activity switch
    {
        null => StateSign.Asleep,
        TerminalActivity.Working => StateSign.Working,
        TerminalActivity.Waiting => asks ? StateSign.Question : StateSign.Permission,
        TerminalActivity.Exited => StateSign.Stopped,
        _ => StateSign.YourTurn,
    };

    /// The sign of a card or a release, the one place every screen takes it from: done stays
    /// done; an open session puts its sign where [ ] or # stood; then blocked; then open.
    /// Rows: spec/cases/series, "work".
    public static StateSign OfWork(bool done, bool blocked, StateSign? session = null) =>
        done ? StateSign.Done : session ?? (blocked ? StateSign.Blocked : StateSign.Open);
}
