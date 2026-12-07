namespace Aiko.Core.Series;

/// What a key does, in the words of the person, on any screen of the window (D-567). One action
/// has one key everywhere: a screen names the actions it offers, and the key comes from here.
/// A key may stand for two actions only on screens that never show both, as R does for a new
/// release on a deck and for bringing a card back in the search.
public enum InputAction
{
    /// Open what is selected, or answer a question held for two seconds.
    Open,

    /// Clear the selection, go back a screen, close a window, keep a session, cancel a question.
    Back,

    /// The other view of the screen: day or month, week or 90 days, the next group of the search.
    SwitchView,

    /// Back in time and forward in time on the dashboard; up and down a list.
    Earlier,
    Later,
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

    /// Tick an item of a checklist or a criterion.
    Tick,

    /// Mark a card done, or not done again.
    Done,

    /// Ship a release or reach a goal.
    Ship,

    /// Put the cards of a release into Today.
    Today,

    Comment,
    Search,

    /// The window: a new session, close a session, fold the side panel,
    /// find in the output of a command line, dictate, the editor, ask a command line.
    NewSession,
    CloseSession,
    TogglePanel,
    FindInOutput,
    Dictate,
    Editor,
    AskCommand,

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

    /// Take the current item of a checklist or a criterion out.
    RemoveItem,

    /// Start a command line where Enter starts Claude Code.
    OpenShell,

    /// Go into the session of the selected card or release: the open one, or a new one when none
    /// runs. The palette, where Ctrl+Enter starts a command line, is never on the same screen.
    ToSession,

    /// A new line in a text: Shift+Enter.
    NewLine,

    /// Take the suggestion of a field: a path, a command.
    Complete,

    /// The settings: one letter per action of a page.
    Update,
    Access,
    SignIn,
    CopyDiagnostics,
    StartOver,
    Quit,
    SetUpCommands,
    VoiceModel,
    OpenAiKey,
    OpenFile,
    ResetId,
    OpenPrivacy,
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
        InputAction.Tick => "Space",
        InputAction.Done => "D",
        InputAction.Ship => "S",
        InputAction.Today => "F",
        InputAction.Comment => "C",
        InputAction.Search => Mod + "+Shift+K",
        InputAction.NewSession => Mod + "+Shift+T",
        InputAction.CloseSession => Mod + "+Shift+W",
        InputAction.TogglePanel => Mod + "+B",
        InputAction.FindInOutput => Mod + "+Shift+F",
        InputAction.Dictate => Mod + "+Shift+Space",
        InputAction.Editor => Mod + "+G",
        InputAction.AskCommand => "#",
        InputAction.Settings => Mod + "+,",
        InputAction.Paste => Mod + "+V",
        InputAction.Copy => Mod + "+Shift+C",
        InputAction.CopySelection => Mod + "+C",
        InputAction.ZoomIn => Mod + "++",
        InputAction.ZoomOut => Mod + "+-",
        InputAction.ZoomReset => Mod + "+0",
        InputAction.NextSession => Mod + "+Tab",
        InputAction.PreviousSession => Mod + "+Shift+Tab",
        InputAction.RemoveItem => Mod + "+Del",
        InputAction.OpenShell => Mod + "+Enter",
        InputAction.ToSession => Mod + "+Enter",
        InputAction.NewLine => "Shift+Enter",
        InputAction.Complete => "Tab",
        InputAction.Update => "U",
        InputAction.Access => "L",
        InputAction.SignIn => "L",
        InputAction.CopyDiagnostics => "C",
        InputAction.StartOver => "Z",
        InputAction.Quit => "Q",
        InputAction.SetUpCommands => "T",
        InputAction.VoiceModel => "M",
        InputAction.OpenAiKey => "K",
        InputAction.OpenFile => "O",
        InputAction.ResetId => "I",
        InputAction.OpenPrivacy => "P",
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
        KeyHole().Replace(text, hole => Enum.TryParse<InputAction>(hole.Groups[1].Value, ignoreCase: true, out var action) ? Key(action) : hole.Value);

    [System.Text.RegularExpressions.GeneratedRegex(@"\{key:(\w+)\}")]
    private static partial System.Text.RegularExpressions.Regex KeyHole();
}
