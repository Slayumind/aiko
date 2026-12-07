using Aiko.Core.Series;

namespace Aiko.Core.Terminal;

/// What a pair of the keys line of the sessions does (D-557, D-558).
public enum SessionKeyAction
{
    ToggleList,
    New,
    Rename,

    /// Opens the question «close?» in the row of the chosen session.
    Close,
    Find,

    /// Enter: keeps the new name.
    Save,

    /// Esc: keeps the old name.
    Cancel,

    /// Enter held for two seconds: closes the session that asks.
    HoldClose,

    /// Esc: the session stays, the question goes.
    Keep,

    /// The keys of the input: voice and the editor of Claude Code.
    Voice,
    Compose,

    /// The keys of the input of a command line: a command from Claude Code, the search in the output.
    AskCommand,
    FindInOutput,
}

/// What the list of sessions is busy with: the keys line answers it.
public enum ListMode
{
    Browse,

    /// The name of the chosen session is a field in its row.
    Renaming,

    /// The row of the chosen session asks «close?».
    Closing,
}

/// One pair of the keys line and what it does.
public sealed record SessionKey(SessionKeyAction Action, KeyPair Pair);

/// The pairs of the keys line at the bottom of the sessions and of the input under the terminal
/// (D-557, D-558). The keys are named for Windows; the Mac names Cmd. Rows:
/// spec/cases/terminal-window, "keys" and "inputKeys".
public static class SessionKeys
{
    private const string Mod = "Ctrl";

    /// The keys line at the bottom of the window. hasSession: the environment has a chosen
    /// session; without one only a new session and the search are left. folded: the list is
    /// folded away, so Ctrl+B unfolds it.
    public static IReadOnlyList<SessionKey> For(ListMode mode, bool hasSession, bool folded) => mode switch
    {
        ListMode.Closing =>
        [
            new(SessionKeyAction.HoldClose, KeyPairs.HoldToClose),
            new(SessionKeyAction.Keep, new KeyPair("Esc", Strings.KeysKeep)),
        ],
        ListMode.Renaming =>
        [
            new(SessionKeyAction.Save, new KeyPair("Enter", Strings.KeysSave)),
            new(SessionKeyAction.Cancel, KeyPairs.Cancel),
        ],
        _ when !hasSession => [New, Find],
        _ =>
        [
            new(SessionKeyAction.ToggleList, new KeyPair(Mod + "+B", folded ? Strings.KeysUnfold : Strings.KeysFold)),
            New,
            new(SessionKeyAction.Rename, new KeyPair("F2", Strings.KeysRename)),
            new(SessionKeyAction.Close, new KeyPair(Mod + "+Shift+W", Strings.KeysClose, KeyTone.Danger)),
            Find,
        ],
    };

    /// The keys of the input under the terminal: they act on what is written (D-558). Claude Code
    /// takes voice and the editor; a command line asks Claude Code for a command with "#" and finds
    /// in its output.
    public static IReadOnlyList<SessionKey> Input(SessionKind kind) => kind == SessionKind.Shell
        ?
        [
            new(SessionKeyAction.AskCommand, new KeyPair("#", Strings.KeysAskCommand)),
            new(SessionKeyAction.FindInOutput, new KeyPair(Mod + "+Shift+F", Strings.KeysFindInOutput)),
        ]
        :
        [
            new(SessionKeyAction.Voice, new KeyPair(Mod + "+Shift+Space", Strings.KeysDictate)),
            new(SessionKeyAction.Compose, new KeyPair(Mod + "+G", Strings.KeysEditor)),
        ];

    /// The key of a new session on every screen: the list of sessions and a deck (D-565).
    public const string NewKey = Mod + "+Shift+T";

    private static SessionKey New => new(SessionKeyAction.New, new KeyPair(NewKey, Strings.KeysNew));

    private static SessionKey Find => new(SessionKeyAction.Find, new KeyPair(Mod + "+Shift+K", Strings.KeysFind));
}
