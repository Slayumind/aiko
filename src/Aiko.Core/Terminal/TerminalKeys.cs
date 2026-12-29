using Aiko.Core.Series;

namespace Aiko.Core.Terminal;

/// What Ctrl and a key do in the terminal window (D-353), with Shift or without. None leaves the
/// key to the program in the terminal.
public enum TerminalKeyAction
{
    None,
    ToggleSettings,
    Compose,
    Paste,
    Copy,
    ZoomIn,
    ZoomOut,
    ZoomReset,
    /// Ctrl+Enter out of the Office: a new session, its folder picked in the palette (D-589).
    NewSession,
    Palette,
    Find,
    NextSession,
    PreviousSession,
    Voice,

    /// Ctrl+B: the list of sessions folds away and comes back (D-558).
    ToggleList,

    /// Ctrl+Shift+W: the chosen session asks «close?» in its row (D-557).
    CloseSession,

    /// F2: the name of the chosen session becomes a field in its row (D-557).
    Rename,

    /// Ctrl+1 and Ctrl+2: the branches of the window, Agents and Office (D-595).
    Agents,
    Office,
}

/// What the window knows when a key comes.
/// InOffice: a screen of the Office is open, which hears Ctrl+Enter itself. AgentsKey: the agent of the
/// chosen session needs the key itself (AgentDescription.OwnKeys). FullScreen: a program of the command
/// line has the whole screen, such as vim or less, and there is no field to type or dictate into.
public readonly record struct TerminalKeyState(
    bool SettingsOpen, bool ClaudeSession, bool InTerminal, bool HasSelection, bool InOffice = false, bool AgentsKey = false, bool FullScreen = false);

/// What the keys of the terminal window do. The keys come from the input map (D-576): this table
/// only says when an action of the window works. Keys are named without the platform: a letter, a
/// digit, or Comma, Plus, Minus, Tab, Space, Enter. Rows: spec/cases/terminal-keys.
public static class TerminalKeys
{
    /// The actions of the window that a key with Ctrl starts.
    private static readonly InputAction[] Window =
    [
        InputAction.Settings, InputAction.Editor, InputAction.Paste, InputAction.CopySelection, InputAction.Copy,
        InputAction.ZoomIn, InputAction.ZoomOut, InputAction.ZoomReset, InputAction.ToSession, InputAction.Search,
        InputAction.FindInOutput, InputAction.NextSession, InputAction.PreviousSession, InputAction.Dictate,
        InputAction.TogglePanel, InputAction.CloseSession, InputAction.Agents, InputAction.Office,
    ];

    public static TerminalKeyAction For(string key, bool shift, TerminalKeyState state)
    {
        // Ctrl+= and Ctrl++ are one key of the keyboard, with Shift or without (D-384).
        var name = InputMap.Mod + "+" + (shift && key != "Plus" ? "Shift+" : "") + Bare(key);
        var action = InputMap.ActionOf(name, Window);

        // The settings open and close with their key at any time (D-374); a branch leaves them.
        switch (action)
        {
            case InputAction.Settings:
                return TerminalKeyAction.ToggleSettings;
            case InputAction.Agents:
                return TerminalKeyAction.Agents;
            case InputAction.Office:
                return TerminalKeyAction.Office;
        }

        // While the settings are open the keys of the sessions wait: the fields of a page take
        // Ctrl+C and Ctrl+V themselves, and nothing changes behind the settings. Zoom still works.
        if (state.SettingsOpen && action is not (InputAction.ZoomIn or InputAction.ZoomOut or InputAction.ZoomReset))
        {
            return TerminalKeyAction.None;
        }

        return action switch
        {
            // A long text for Claude Code in the editor, as the rich input of Warp (D-370).
            InputAction.Editor when state.ClaudeSession => TerminalKeyAction.Compose,

            // A picture goes as a picture, a file as its path, text as text (D-370).
            InputAction.Paste when state.InTerminal => TerminalKeyAction.Paste,

            // With a selection Ctrl+C copies, as in Windows Terminal; without one it stops the program.
            InputAction.CopySelection when state.InTerminal && state.HasSelection => TerminalKeyAction.Copy,
            InputAction.Copy => TerminalKeyAction.Copy,
            InputAction.ZoomIn => TerminalKeyAction.ZoomIn,
            InputAction.ZoomOut => TerminalKeyAction.ZoomOut,
            InputAction.ZoomReset => TerminalKeyAction.ZoomReset,
            // The one key of a session (D-589): in the Office the screen hears it, for the
            // selected card or the deck; out of it a new session starts.
            InputAction.ToSession when !state.InOffice => TerminalKeyAction.NewSession,
            InputAction.Search => TerminalKeyAction.Palette,

            // The search in the output of a command line (D-358); Claude Code keeps its own keys.
            InputAction.FindInOutput when !state.FullScreen => TerminalKeyAction.Find,
            InputAction.NextSession => TerminalKeyAction.NextSession,
            InputAction.PreviousSession => TerminalKeyAction.PreviousSession,
            InputAction.Dictate when !state.FullScreen => TerminalKeyAction.Voice,

            // The keys of the session list, named in the keys line at the bottom (D-557, D-558).
            InputAction.TogglePanel => TerminalKeyAction.ToggleList,
            InputAction.CloseSession => TerminalKeyAction.CloseSession,
            _ => TerminalKeyAction.None,
        };
    }

    /// A key without Ctrl that the window takes before the program: only the key of a new name of
    /// the chosen session (D-557), and not from an agent that needs it or a program that has the whole
    /// screen. Everything else goes to the terminal. Rows: spec/cases/terminal-keys, "plain".
    public static TerminalKeyAction Plain(string key, TerminalKeyState state) =>
        key == InputMap.Key(InputAction.Rename) && !state.SettingsOpen && !((state.AgentsKey || state.FullScreen) && state.InTerminal) ? TerminalKeyAction.Rename : TerminalKeyAction.None;

    /// The name of a key in the input map: Comma, Plus and Minus are written as the signs.
    private static string Bare(string key) => key switch
    {
        "Comma" => ",",
        "Plus" => "+",
        "Minus" => "-",
        _ => key,
    };
}
