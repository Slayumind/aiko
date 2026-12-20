using Aiko.Core.Series;

namespace Aiko.Core.Terminal;

/// What a pair of the keys line of the sessions does (D-557, D-558).
public enum SessionKeyAction
{
    ToggleList,
    New,

    /// Opens the question «close?» in the row of the chosen session.
    Close,

    /// F2: the name of the chosen session becomes a field. It worked and was not in the line.
    Rename,
    Find,

    /// Enter: keeps the new name.
    Save,

    /// Esc: keeps the old name.
    Cancel,

    /// Space held for half a second: closes the session that asks.
    HoldClose,

    /// Esc: the session stays, the question goes.
    Keep,

    /// The keys of the input: voice and the editor of Claude Code.
    Voice,
    Compose,

    /// The keys of the input of a command line: a command from Claude Code, the search in the output.
    AskCommand,
    FindInOutput,

    /// The question of the guard (D-594): Y lets the command run once, N refuses it, Esc gives the
    /// keys back to the terminal and the question stays.
    AllowOnce,
    AllowSession,
    Refuse,
    Later,

    /// The strip about the hooks of an agent (D-649): Enter puts the command of the list into its
    /// line, Esc puts the review off; put off, the same words stand first in the line.
    ShowHooks,
    HooksLater,
}

/// What the list of sessions is busy with: the keys line answers it.
public enum ListMode
{
    Browse,

    /// The name of the chosen session is a field in its row.
    Renaming,

    /// The row of the chosen session asks «close?».
    Closing,

    /// The open session waits for a yes to a command that cannot be undone (D-594).
    Guarding,

    /// The open session asks to review the hooks of Aiko in its agent.
    Hooks,

    /// The review was put off: the usual keys, with the way back first.
    HooksLater,
}

/// One pair of the keys line and what it does.
public sealed record SessionKey(SessionKeyAction Action, KeyPair Pair);

/// The pairs of the one keys line at the bottom of the sessions (D-557, D-589): the keys of the
/// list, then the keys of the input of the chosen session. The keys are named for Windows; the Mac
/// names Cmd. Rows: spec/cases/terminal-window, "keys".
public static class SessionKeys
{

    /// The keys line at the bottom of the window. hasSession: the environment has a chosen
    /// session; without one only a new session and the search are left. folded: the list is
    /// folded away, so Ctrl+B unfolds it. input: the kind of the chosen session while its program
    /// takes text, whose keys stand at the end of the line; null when nothing takes text. agentsRename:
    /// the agent takes the key of a new name itself, so the line has no pair for it: a pair has a key
    /// (one key for one action), and the name still changes by a double click.
    public static IReadOnlyList<SessionKey> For(ListMode mode, bool hasSession, bool folded, SessionKind? input = null, bool agentsRename = false) => mode switch
    {
        ListMode.Closing =>
        [
            new(SessionKeyAction.HoldClose, KeyPairs.HoldToClose),
            new(SessionKeyAction.Keep, new KeyPair(InputMap.Key(InputAction.Back), Strings.KeysKeep)),
        ],
        ListMode.Guarding =>
        [
            new(SessionKeyAction.AllowOnce, new KeyPair(InputMap.Key(InputAction.AllowOnce), Strings.KeysAllowOnce)),
            new(SessionKeyAction.AllowSession, new KeyPair(InputMap.Key(InputAction.AllowSession), Strings.KeysAllowSession)),
            new(SessionKeyAction.Refuse, new KeyPair(InputMap.Key(InputAction.Refuse), Strings.KeysRefuse, KeyTone.Danger)),
            new(SessionKeyAction.Later, new KeyPair(InputMap.Key(InputAction.Back), Strings.KeysLater)),
        ],
        ListMode.Hooks =>
        [
            new(SessionKeyAction.ShowHooks, new KeyPair(InputMap.Key(InputAction.Open), Strings.KeysShowHooks)),
            new(SessionKeyAction.HooksLater, new KeyPair(InputMap.Key(InputAction.Back), Strings.KeysLater)),
        ],
        ListMode.HooksLater =>
        [
            new(SessionKeyAction.ShowHooks, new KeyPair("", Strings.KeysShowHooks)),
            .. For(ListMode.Browse, hasSession, folded, input, agentsRename),
        ],
        ListMode.Renaming =>
        [
            new(SessionKeyAction.Save, new KeyPair(InputMap.Key(InputAction.Open), Strings.KeysSave)),
            new(SessionKeyAction.Cancel, KeyPairs.Cancel),
        ],
        _ when !hasSession => [Toggle(folded), New, Find],
        _ =>
        [
            Toggle(folded),
            New,
            new(SessionKeyAction.Close, new KeyPair(InputMap.Key(InputAction.CloseSession), Strings.KeysClose, KeyTone.Danger)),
            .. agentsRename ? Array.Empty<SessionKey>() : [new(SessionKeyAction.Rename, new KeyPair(InputMap.Key(InputAction.Rename), Strings.KeysRename))],
            Find,
            .. input is { } kind ? Input(kind) : [],
        ],
    };

    /// The keys of the input: they act on what is written (D-558). Claude Code takes voice and the
    /// editor; a command line asks Claude Code for a command with "#" and finds in its output.
    private static IReadOnlyList<SessionKey> Input(SessionKind kind) => kind == SessionKind.Shell
        ?
        [
            new(SessionKeyAction.AskCommand, new KeyPair(InputMap.Key(InputAction.AskCommand), Strings.KeysAskCommand)),
            new(SessionKeyAction.FindInOutput, new KeyPair(InputMap.Key(InputAction.FindInOutput), Strings.KeysFindInOutput)),
        ]
        :
        [
            new(SessionKeyAction.Voice, new KeyPair(InputMap.Key(InputAction.Dictate), Strings.KeysDictate)),
            new(SessionKeyAction.Compose, new KeyPair(InputMap.Key(InputAction.Editor), Strings.KeysEditor)),
        ];

    /// The left column of the window folds and comes back, first on every screen (D-595).
    private static SessionKey Toggle(bool folded) => new(SessionKeyAction.ToggleList, PaneWidths.WithToggle([], folded)[0]);

    /// A new agent: the key of «to session» on every screen (D-565, D-589, D-595).
    private static SessionKey New => new(SessionKeyAction.New, new KeyPair(InputMap.Key(InputAction.ToSession), Strings.KeysNewAgent));

    private static SessionKey Find => new(SessionKeyAction.Find, KeyPairs.Search);
}
