namespace Aiko.Core.Series;

/// What a key does, in the words of the person, on any screen of the window (D-567). One action
/// has one key everywhere: a screen names the actions it offers, and the key comes from here.
/// A key may stand for two actions only on screens that never show both, as R does for a new
/// release on a deck and for bringing a card back in the search.
public enum InputAction
{
    /// Open what is selected.
    Open,

    /// Held for half a second: the answer to a question that deletes or closes (D-589), and the
    /// step that ships a release or reaches a goal (D-591).
    Hold,

    /// Clear the selection, go back a screen, close a window, keep a session, cancel a question.
    Back,

    /// The other view of the screen: day or month, week or 90 days, the next group of the search.
    SwitchView,

    /// Back in time and forward in time on the dashboard.
    Earlier,
    Later,

    /// The neighbour row of a list or a board, up or down (D-585).
    Pick,

    /// The new main thing of the screen: a card, a deck, a folder, a fact.
    New,

    /// A new release, or a new goal of an area.
    NewRelease,

    /// Bring back what was put away: a card from the archive, a copy of the Office.
    Restore,

    Edit,
    Rename,
    Delete,
    Archive,

    /// Mark a card done, or not done again.
    Done,

    /// Put the cards of a release into Today.
    Today,

    /// One step of the selected card or release along its row: nearer or farther (D-588).
    Step,

    Comment,

    /// A shipped release: copy the draft of its notes from the feed (AIKO-626).
    CopyNotes,
    Search,

    /// The window: close a session, fold the side panel, find in the output of a command line,
    /// dictate, the editor, ask a command line.
    CloseSession,
    TogglePanel,
    FindInOutput,
    Dictate,
    Editor,
    AskCommand,

    /// The window: the two branches of the column, Agents and Office (D-595). Their keys live in the
    /// tooltips of the branch chips, not in the keys line.
    Agents,
    Office,

    /// The dashboard: done work or spend (D-595).
    SpendView,

    /// The window: open and close the settings.
    Settings,
    Paste,
    Copy,

    /// Copy what is selected in a terminal; without a selection the key is the program's.
    CopySelection,
    ZoomIn,
    ZoomOut,
    ZoomReset,
    NextSession,
    PreviousSession,

    /// Start a command line where Enter starts Claude Code.
    OpenShell,

    /// Into a session, the one key of a session on every screen (D-589): the session of the
    /// selected card or release, the open one or a new one; a new session in the folder of a deck
    /// with nothing selected on it; a new session from the list of sessions. The palette, where
    /// Ctrl+Enter starts a command line, is never on the same screen.
    ToSession,

    /// A new line in a text: Shift+Enter.
    NewLine,

    /// Take the suggestion of a field: a path, a command.
    Complete,

    /// The settings: one letter per action of a page.
    Update,
    Access,
    SignIn,
    AgentAccount,
    HowToInstall,
    CopyDiagnostics,
    StartOver,
    Quit,
    SetUpCommands,
    VoiceModel,
    OpenAiKey,
    OpenFile,
    ResetId,
    OpenPrivacy,

    /// The other language of the words, on the first run (D-616).
    Language,

    /// The question of the guard before a command that cannot be undone (D-594): let it run once,
    /// let its kind run for the rest of the session (D-598), or refuse. Only the keys line of that
    /// question offers them.
    AllowOnce,
    AllowSession,
    Refuse,
}

/// The key of each action, as the keys line writes it. Ctrl on Windows, Cmd on the Mac (the twin
/// in InputMap.swift). Rows: spec/cases/input-map.
public static partial class InputMap
{
    /// The modifier of the window's own keys on this platform.
    public const string Mod = "Ctrl";

    public static string Key(InputAction action) => action switch
    {
        InputAction.Open => "Enter",
        InputAction.Hold => "Space",
        InputAction.Back => "Esc",
        InputAction.SwitchView => "Tab",
        InputAction.Earlier => "←",
        InputAction.Later => "→",
        InputAction.Pick => "↑↓",
        InputAction.New => "N",
        InputAction.NewRelease => "R",
        InputAction.Restore => "R",
        InputAction.Edit => "E",
        InputAction.Rename => "F2",
        InputAction.Delete => "Del",
        InputAction.Archive => "A",
        InputAction.Done => "D",
        InputAction.Today => "F",
        InputAction.Step => "Shift+←→",
        InputAction.Comment => "C",
        InputAction.CopyNotes => "C",
        InputAction.Search => Mod + "+Shift+K",
        InputAction.CloseSession => Mod + "+Shift+W",
        InputAction.TogglePanel => Mod + "+B",
        InputAction.FindInOutput => Mod + "+Shift+F",
        InputAction.Dictate => Mod + "+Shift+Space",
        InputAction.Editor => Mod + "+G",
        InputAction.AskCommand => "#",
        InputAction.Agents => Mod + "+1",
        InputAction.Office => Mod + "+2",
        InputAction.SpendView => "V",
        InputAction.Settings => Mod + "+,",
        InputAction.Paste => Mod + "+V",
        InputAction.Copy => Mod + "+Shift+C",
        InputAction.CopySelection => Mod + "+C",
        InputAction.ZoomIn => Mod + "++",
        InputAction.ZoomOut => Mod + "+-",
        InputAction.ZoomReset => Mod + "+0",
        InputAction.NextSession => Mod + "+Tab",
        InputAction.PreviousSession => Mod + "+Shift+Tab",
        InputAction.OpenShell => Mod + "+Enter",
        InputAction.ToSession => Mod + "+Enter",
        InputAction.NewLine => "Shift+Enter",
        InputAction.Complete => "Tab",
        InputAction.Update => "U",
        InputAction.Access => "L",
        InputAction.SignIn => "L",
        InputAction.AgentAccount => "C",
        InputAction.HowToInstall => "O",
        InputAction.CopyDiagnostics => "C",
        InputAction.StartOver => "Z",
        InputAction.Quit => "Q",
        InputAction.SetUpCommands => "T",
        InputAction.VoiceModel => "M",
        InputAction.OpenAiKey => "K",
        InputAction.OpenFile => "O",
        InputAction.ResetId => "I",
        InputAction.OpenPrivacy => "P",
        InputAction.Language => "G",
        InputAction.AllowOnce => "Y",
        InputAction.AllowSession => Mod + "+Y",
        InputAction.Refuse => "N",
        _ => throw new ArgumentOutOfRangeException(nameof(action)),
    };

    /// A pair of the keys line for an action: its key and the words of this screen.
    public static KeyPair Pair(InputAction action, string verb, KeyTone tone = KeyTone.Normal) => new(Key(action), verb, tone);

    /// The action of a key on a screen that offers these actions, or null.
    public static InputAction? ActionOf(string key, IEnumerable<InputAction> offered) =>
        offered.Cast<InputAction?>().FirstOrDefault(action => Key(action!.Value) == key);

    /// A text with {key:search} in it, filled with the keys of the actions: a text of the window
    /// never names a key by hand, so it cannot say another key than the one that works (D-576).
    public static string Fill(string text) =>
        KeyHole().Replace(text, hole => Enum.TryParse<InputAction>(hole.Groups[1].Value, ignoreCase: true, out var action) ? OnOneLine(Key(action)) : hole.Value);

    /// A key inside a sentence: WPF ends a line before the plus, and «Ctrl» and «+Shift+K» read as two
    /// keys. A word joiner on both sides of every sign holds them together. The Mac wraps such a key whole.
    private static string OnOneLine(string key) =>
        string.Concat(key.Select((letter, at) => at > 0 && !(char.IsLetterOrDigit(letter) && char.IsLetterOrDigit(key[at - 1])) ? "\u2060" + letter : letter.ToString()));

    [System.Text.RegularExpressions.GeneratedRegex(@"\{key:(\w+)\}")]
    private static partial System.Text.RegularExpressions.Regex KeyHole();
}
