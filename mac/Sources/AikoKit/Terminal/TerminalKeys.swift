import Foundation

/// What Cmd and a key do in the terminal window (D-353, D-425), with Shift or without. none leaves
/// the key to the program in the terminal. The twin of TerminalKeys.cs, where the key is Ctrl.
public enum TerminalKeyAction: String, Sendable, Equatable {
    case none
    case toggleSettings
    case compose
    case paste
    case copy
    case zoomIn
    case zoomOut
    case zoomReset
    /// Cmd+Enter out of the Office: a new session, its folder picked in the palette (D-589).
    case newSession
    case palette
    case find
    case nextSession
    case previousSession
    case voice
    /// Cmd+B: the list of sessions folds away and comes back (D-558).
    case toggleList
    /// Cmd+Shift+W: the chosen session asks «close?» in its row (D-557).
    case closeSession
    /// F2: the name of the chosen session becomes a field in its row (D-557).
    case rename
    /// Cmd+1 and Cmd+2: the branches of the window, Agents and Office (D-595).
    case agents
    case office
}

/// What the window knows when a key comes.
public struct TerminalKeyState: Sendable, Equatable {
    public let settingsOpen: Bool
    public let claudeSession: Bool
    public let inTerminal: Bool
    public let hasSelection: Bool
    /// A screen of the Office is open, which hears Cmd+Enter itself.
    public let inOffice: Bool
    /// The agent of the chosen session needs the key itself (AgentDescription.ownKeys).
    public let agentsKey: Bool
    /// A program of the command line has the whole screen, such as vim or less, and there is no field to
    /// type or dictate into.
    public let fullScreen: Bool

    public init(
        settingsOpen: Bool, claudeSession: Bool, inTerminal: Bool, hasSelection: Bool, inOffice: Bool = false,
        agentsKey: Bool = false, fullScreen: Bool = false
    ) {
        self.settingsOpen = settingsOpen
        self.claudeSession = claudeSession
        self.inTerminal = inTerminal
        self.hasSelection = hasSelection
        self.inOffice = inOffice
        self.agentsKey = agentsKey
        self.fullScreen = fullScreen
    }
}

/// What the keys of the terminal window do. The keys come from the input map (D-576): this table
/// only says when an action of the window works. Keys are named without the platform: a letter, a
/// digit, or Comma, Plus, Minus, Tab, Space, Enter. Rows: spec/cases/terminal-keys. The twin of TerminalKeys.cs.
public enum TerminalKeys {
    /// The actions of the window that a key with Cmd starts.
    private static let window: [InputAction] = [
        .settings, .editor, .paste, .copySelection, .copy, .zoomIn, .zoomOut, .zoomReset, .toSession, .search,
        .findInOutput, .nextSession, .previousSession, .dictate, .togglePanel, .closeSession, .agents, .office,
    ]

    public static func action(_ key: String, shift: Bool, _ state: TerminalKeyState) -> TerminalKeyAction {
        // Cmd+= and Cmd++ are one key of the keyboard, with Shift or without (D-384).
        let name = InputMap.mod + "+" + (shift && key != "Plus" ? "Shift+" : "") + bare(key)
        let action = InputMap.actionOf(name, window)

        // The settings open and close with their key at any time (D-374); a branch leaves them.
        switch action {
        case .settings: return .toggleSettings
        case .agents: return .agents
        case .office: return .office
        default: break
        }

        // While the settings are open the keys of the sessions wait; zoom still works.
        if state.settingsOpen && ![.zoomIn, .zoomOut, .zoomReset].contains(action) {
            return .none
        }

        switch action {
        // A long text for Claude Code in the editor (D-370).
        case .editor where state.claudeSession: return .compose
        // A picture goes as a picture, a file as its path, text as text (D-370).
        case .paste where state.inTerminal: return .paste
        // With a selection the key copies; without one it goes to the program.
        case .copySelection where state.inTerminal && state.hasSelection: return .copy
        case .copy: return .copy
        case .zoomIn: return .zoomIn
        case .zoomOut: return .zoomOut
        case .zoomReset: return .zoomReset
        // The one key of a session (D-589): in the Office the screen hears it.
        case .toSession where !state.inOffice: return .newSession
        case .search: return .palette
        // The search in the output of a command line (D-358).
        case .findInOutput where !state.fullScreen: return .find
        case .nextSession: return .nextSession
        case .previousSession: return .previousSession
        case .dictate where !state.fullScreen: return .voice
        // The keys of the session list, named in the keys line at the bottom (D-557, D-558).
        case .togglePanel: return .toggleList
        case .closeSession: return .closeSession
        default: return .none
        }
    }

    /// A key without Cmd that the window takes before the program: only the key of a new name of
    /// the chosen session (D-557), and not from an agent that needs it or a program that has the whole
    /// screen. Rows: spec/cases/terminal-keys, "plain".
    public static func plain(_ key: String, _ state: TerminalKeyState) -> TerminalKeyAction {
        key == InputMap.key(.rename) && !state.settingsOpen && !((state.agentsKey || state.fullScreen) && state.inTerminal) ? .rename : .none
    }

    /// The name of a key in the input map: Comma, Plus and Minus are written as the signs.
    private static func bare(_ key: String) -> String {
        switch key {
        case "Comma": ","
        case "Plus": "+"
        case "Minus": "-"
        default: key
        }
    }
}
