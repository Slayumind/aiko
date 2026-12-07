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
    /// Enter held for two seconds: closes the session that asks.
    case holdClose = "HoldClose"
    /// Esc: the session stays, the question goes.
    case keep = "Keep"
    /// The keys of the input: voice and the editor of Claude Code.
    case voice = "Voice"
    case compose = "Compose"
    /// The keys of the input of a command line: a command from Claude Code, the search in the output.
    case askCommand = "AskCommand"
    case findInOutput = "FindInOutput"
}

/// What the list of sessions is busy with: the keys line answers it.
public enum ListMode: String, Sendable, Equatable, CaseIterable {
    case browse = "Browse"
    /// The name of the chosen session is a field in its row.
    case renaming = "Renaming"
    /// The row of the chosen session asks «close?».
    case closing = "Closing"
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

/// The pairs of the keys line at the bottom of the sessions and of the input under the terminal
/// (D-557, D-558). The twin of SessionKeys.cs: the keys are named with Cmd, where Windows names
/// Ctrl. Rows: spec/cases/terminal-window, "keys" and "inputKeys".
public enum SessionKeys {

    /// The keys line at the bottom of the window. hasSession: the environment has a chosen
    /// session; without one only a new session and the search are left. folded: the list is
    /// folded away, so Cmd+B unfolds it.
    public static func of(_ mode: ListMode, hasSession: Bool, folded: Bool) -> [SessionKey] {
        switch mode {
        case .closing:
            return [
                SessionKey(.holdClose, KeyPairs.holdToClose),
                SessionKey(.keep, KeyPair(InputMap.key(.back), Strings.keysKeep)),
            ]
        case .renaming:
            return [
                SessionKey(.save, KeyPair(InputMap.key(.open), Strings.keysSave)),
                SessionKey(.cancel, KeyPairs.cancel),
            ]
        case .browse where !hasSession:
            return [newPair, findPair]
        case .browse:
            return [
                SessionKey(.toggleList, KeyPair(InputMap.key(.togglePanel), folded ? Strings.keysUnfold : Strings.keysFold)),
                newPair,
                SessionKey(.rename, KeyPair(InputMap.key(.rename), Strings.keysRename)),
                SessionKey(.close, KeyPair(InputMap.key(.closeSession), Strings.keysClose, tone: .danger)),
                findPair,
            ]
        }
    }

    /// The keys of the input under the terminal: they act on what is written (D-558). Claude Code
    /// takes voice and the editor; a command line asks Claude Code for a command with "#" and finds
    /// in its output.
    public static func input(_ kind: SessionKind) -> [SessionKey] {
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

    /// The key of a new session on every screen: the list of sessions and a deck (D-565).
    public static let newKey = InputMap.key(.newSession)

    private static var newPair: SessionKey { SessionKey(.new, KeyPair(newKey, Strings.keysNew)) }

    private static var findPair: SessionKey { SessionKey(.find, KeyPair(InputMap.key(.findConversation), Strings.keysFind)) }
}
