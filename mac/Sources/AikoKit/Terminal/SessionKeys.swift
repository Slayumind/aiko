import Foundation

/// What a pair of the keys line of the sessions does (D-557, D-558). The twin of SessionKeyAction
/// in SessionKeys.cs.
public enum SessionKeyAction: String, Sendable, Equatable {
    case toggleList = "ToggleList"
    case new = "New"
    case rename = "Rename"
    /// Opens the question «close?» in the row of the chosen session.
    case close = "Close"
    case find = "Find"
    /// Enter: keeps the new name.
    case save = "Save"
    /// Esc: keeps the old name.
    case cancel = "Cancel"
    /// Space held for half a second: closes the session that asks.
    case holdClose = "HoldClose"
    /// Esc: the session stays, the question goes.
    case keep = "Keep"
    /// The keys of the input: voice and the editor of Claude Code.
    case voice = "Voice"
    case compose = "Compose"
    /// The keys of the input of a command line: a command from Claude Code, the search in the output.
    case askCommand = "AskCommand"
    case findInOutput = "FindInOutput"
    /// The question of the guard (D-594): Y lets the command run once, N refuses it, Esc gives the
    /// keys back to the terminal and the question stays.
    case allowOnce = "AllowOnce"
    case allowSession = "AllowSession"
    case refuse = "Refuse"
    case later = "Later"
    /// The strip about the hooks of an agent (D-649): Enter puts the command of the list into its
    /// line, Esc puts the review off. Put off, the strip comes back with the next start of the session,
    /// and the person can type the command in the agent: a pair without a key would break the rule of
    /// one key for one action.
    case showHooks = "ShowHooks"
    case hooksLater = "HooksLater"
}

/// What the list of sessions is busy with: the keys line answers it.
public enum ListMode: String, Sendable, Equatable, CaseIterable {
    case browse = "Browse"
    /// The name of the chosen session is a field in its row.
    case renaming = "Renaming"
    /// The row of the chosen session asks «close?».
    case closing = "Closing"
    /// The open session waits for a yes to a command that cannot be undone (D-594).
    case guarding = "Guarding"
    /// The open session asks to review the hooks of Aiko in its agent.
    case hooks = "Hooks"
    /// The open session has no program: MainKeys.notStarted stands first, then the keys left here.
    case notStarted = "NotStarted"
}

/// One pair of the keys line and what it does.
public struct SessionKey: Sendable, Equatable {
    public let action: SessionKeyAction
    public let pair: KeyPair

    public init(_ action: SessionKeyAction, _ pair: KeyPair) {
        self.action = action
        self.pair = pair
    }
}

/// The pairs of the one keys line at the bottom of the sessions (D-557, D-589): the keys of the
/// list, then the keys of the input of the chosen session. The twin of SessionKeys.cs: the keys are
/// named with Cmd, where Windows names Ctrl. Rows: spec/cases/terminal-window, "keys".
public enum SessionKeys {
    /// Whose keys stand at the end of the line: the input of the chosen session while its program runs.
    /// A program of a command line that has the whole screen, such as vim or less, reads every key
    /// itself. Rows: spec/cases/terminal-window, "inputs".
    public static func inputOf(_ kind: SessionKind?, runs: Bool, fullScreen: Bool) -> SessionKind? {
        runs && !fullScreen ? kind : nil
    }

    /// The keys line at the bottom of the window. hasSession: the environment has a chosen
    /// session; without one only a new session and the search are left. folded: the list is
    /// folded away, so Cmd+B unfolds it. input: the kind of the chosen session while its program
    /// takes text, whose keys stand at the end of the line; nil when nothing takes text.
    /// agentsRename: the agent takes the key of a new name itself, so the line has no pair for it: a pair
    /// has a key (one key for one action), and the name still changes by a double click.
    public static func of(
        _ mode: ListMode, hasSession: Bool, folded: Bool, input: SessionKind? = nil, agentsRename: Bool = false
    ) -> [SessionKey] {
        switch mode {
        case .closing:
            return [
                SessionKey(.holdClose, KeyPairs.holdToClose),
                SessionKey(.keep, KeyPair(InputMap.key(.back), Strings.keysKeep)),
            ]
        case .guarding:
            return [
                SessionKey(.allowOnce, KeyPair(InputMap.key(.allowOnce), Strings.keysAllowOnce)),
                SessionKey(.allowSession, KeyPair(InputMap.key(.allowSession), Strings.keysAllowSession)),
                SessionKey(.refuse, KeyPair(InputMap.key(.refuse), Strings.keysRefuse, tone: .danger)),
                SessionKey(.later, KeyPair(InputMap.key(.back), Strings.keysLater)),
            ]
        case .hooks:
            return [
                SessionKey(.showHooks, KeyPair(InputMap.key(.open), Strings.keysShowHooks)),
                SessionKey(.hooksLater, KeyPair(InputMap.key(.back), Strings.keysLater)),
            ]
        case .renaming:
            return [
                SessionKey(.save, KeyPair(InputMap.key(.open), Strings.keysSave)),
                SessionKey(.cancel, KeyPairs.cancel),
            ]
        case .notStarted:
            return [closePair, findPair, toggle(folded)]
        case .browse where !hasSession:
            return [newPair, findPair, toggle(folded)]
        case .browse:
            return [
                newPair,
                closePair,
            ] + (agentsRename ? [] : [SessionKey(.rename, KeyPair(InputMap.key(.rename), Strings.keysRename))])
                + (input.map(Self.input) ?? []) + [findPair, toggle(folded)]
        }
    }

    /// The keys of the input: they act on what is written (D-558). Claude Code takes voice and the
    /// editor; a command line asks Claude Code for a command with "#" and finds in its output.
    private static func input(_ kind: SessionKind) -> [SessionKey] {
        kind == .shell
            ? [
                SessionKey(.askCommand, KeyPair(InputMap.key(.askCommand), Strings.keysAskCommand)),
                SessionKey(.findInOutput, KeyPair(InputMap.key(.findInOutput), Strings.keysFindInOutput)),
            ]
            : [
                SessionKey(.voice, KeyPair(InputMap.key(.dictate), Strings.keysDictate)),
                SessionKey(.compose, KeyPair(InputMap.key(.editor), Strings.keysEditor)),
            ]
    }

    /// The left column of the window folds and comes back: with the search a pair of the window, last on every screen (D-595).
    private static func toggle(_ folded: Bool) -> SessionKey {
        SessionKey(.toggleList, PaneWidths.toggle(folded: folded))
    }

    /// A new agent: the key of «to session» on every screen (D-565, D-589, D-595).
    private static var newPair: SessionKey { SessionKey(.new, KeyPair(InputMap.key(.toSession), Strings.keysNewAgent)) }

    private static var closePair: SessionKey { SessionKey(.close, KeyPair(InputMap.key(.closeSession), Strings.keysClose, tone: .danger)) }

    private static var findPair: SessionKey { SessionKey(.find, KeyPairs.search) }
}
