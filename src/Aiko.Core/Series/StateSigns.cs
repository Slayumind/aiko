using Aiko.Core.Terminal;

namespace Aiko.Core.Series;

/// The state of a row: one sign left of its name, in every list, on the island and on the tabs
/// (D-552). Every sign is one character, and no two signs share it (D-571). A sign says what the
/// person reads in it, not what happens inside the agent (D-580): a question, a plan to approve and
/// a permission for a command are one sign, the agent asks you. In a row it stands in brackets,
/// «[~]», a column three characters wide; in a count on the island and the tabs it stands alone.
/// The word of the state is only in the tip of the sign.
public enum StateSign
{
    /// `*` a session works.
    Working,

    /// `-` a session sleeps: no program runs.
    Asleep,

    /// `~` the agent made its move and waits for the person.
    YourTurn,

    /// `?` the agent asks the person something and cannot go on without the answer: a question, a
    /// plan to approve, a permission for a command.
    AsksYou,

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

/// The colour of a sign answers one question, is the person needed here (D-584): Quiet nothing
/// happens, Positive it goes on or ended without the person, Caution it waits for the person,
/// Critical a problem that will not go on by itself. Red is danger and problems: a state as well
/// as a delete. The tones are in the order of their importance.
public enum SignTone
{
    Quiet,
    Positive,
    Caution,
    Critical,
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
        StateSign.AsksYou => "?",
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
        StateSign.Working or StateSign.YourTurn or StateSign.Done => SignTone.Positive,
        StateSign.AsksYou => SignTone.Caution,
        StateSign.Stopped or StateSign.Blocked or StateSign.NotAccepted => SignTone.Critical,
        _ => SignTone.Quiet,
    };

    /// The order of the signs where the person is counted (D-584): red first, then yellow, then
    /// green. Tabs, the island, «Ждут тебя», the tray and the sound all take it from here.
    public static IReadOnlyList<StateSign> ByImportance(IEnumerable<StateSign> signs) =>
        [.. signs.OrderByDescending(sign => Tone(sign))];

    /// The most important of the signs, or null for none. Null, not the first sign of the enum: an
    /// empty list once made a quiet window look as if it worked.
    public static StateSign? MostImportant(IEnumerable<StateSign> signs) =>
        ByImportance(signs).Cast<StateSign?>().FirstOrDefault();

    /// The word of the state, for the tip of the sign.
    public static string Word(StateSign sign) => sign switch
    {
        StateSign.Working => Strings.TerminalWorking,
        StateSign.Asleep => Strings.TerminalAsleep,
        StateSign.YourTurn => Strings.SignYourTurn,
        StateSign.AsksYou => Strings.SignAsksYou,
        StateSign.Stopped => Strings.TerminalStopped,
        StateSign.NotAccepted => Strings.SignNotAccepted,
        StateSign.Blocked => Strings.SignBlocked,
        StateSign.Open => Strings.SignOpen,
        _ => Strings.SignDone,
    };

    /// The island and the tabs of the environments count only the signs where the person is
    /// needed: `~ ? /`.
    public static bool NeedsYou(StateSign sign) =>
        sign is StateSign.YourTurn or StateSign.AsksYou or StateSign.Stopped;

    /// The sign of a session row. A row the person has seen has none, as before.
    public static StateSign? Of(RowState state) => state switch
    {
        RowState.Working => StateSign.Working,
        RowState.Waiting => StateSign.AsksYou,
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
    public static StateSign OfSession(TerminalActivity? activity) => activity switch
    {
        null => StateSign.Asleep,
        TerminalActivity.Working => StateSign.Working,
        TerminalActivity.Waiting => StateSign.AsksYou,
        TerminalActivity.Exited => StateSign.Stopped,
        _ => StateSign.YourTurn,
    };

    /// The sign of a card or a release, the one place every screen takes it from: done stays
    /// done; an open session puts its sign where [ ] or # stood; then blocked; then open.
    /// Rows: spec/cases/series, "work".
    /// notAccepted: the judge did not accept an item of the card (D-603); an open session speaks first.
    public static StateSign OfWork(bool done, bool blocked, StateSign? session = null, bool notAccepted = false) =>
        done ? StateSign.Done : session ?? (blocked ? StateSign.Blocked : notAccepted ? StateSign.NotAccepted : StateSign.Open);
}
