import Foundation

/// What a key does, in the words of the person, on any screen of the window (D-567). One action
/// has one key everywhere: a screen names the actions it offers, and the key comes from here.
/// A key may stand for two actions only on screens that never show both. The twin of InputMap.cs.
public enum InputAction: String, CaseIterable, Sendable {
    case open
    /// Held for half a second: the answer to a question that deletes or closes (D-589).
    case hold
    case back
    case switchView
    case earlier
    case later
    case pick
    case new
    case newRelease
    case restore
    case edit
    case rename
    case delete
    case archive
    case done
    case today
    /// One step of the selected card or release along its row: nearer or farther (D-588).
    case step
    case comment
    /// A shipped release: copy the draft of its notes from the feed (AIKO-626).
    case copyNotes
    case search
    case closeSession
    case togglePanel
    case findInOutput
    case dictate
    case editor
    case askCommand
    /// The window: the two branches of the column, Agents and Office (D-595). Their keys live in the
    /// tips of the branch chips, not in the keys line.
    case agents
    case office
    /// The dashboard: done work or spend (D-595).
    case spendView
    case settings
    case paste
    case copy
    case copySelection
    case zoomIn
    case zoomOut
    case zoomReset
    case nextSession
    case previousSession
    case openShell
    /// Into a session, the one key of a session on every screen (D-589).
    case toSession
    case newLine
    case complete
    case update
    case access
    case signIn
    case agentAccount
    case howToInstall
    case copyDiagnostics
    case startOver
    case quit
    case setUpCommands
    case voiceModel
    case openAiKey
    case openFile
    case resetId
    case openPrivacy

    /// The other language of the words, on the first run (D-616).
    case language
    /// The question of the guard before a command that cannot be undone (D-594): let it run once,
    /// let its kind run for the rest of the session (D-598), or refuse. Only the keys line of that
    /// question offers them.
    case allowOnce
    case allowSession
    case refuse
}

/// The key of each action, as the keys line writes it: Cmd on the Mac where Windows has Ctrl.
/// Rows: spec/cases/input-map.
public enum InputMap {
    /// The modifier of the window's own keys on this platform.
    public static let mod = "Cmd"

    public static func key(_ action: InputAction) -> String {
        switch action {
        case .open: "Enter"
        case .hold: "Space"
        case .back: "Esc"
        case .switchView: "Tab"
        case .earlier: "←"
        case .later: "→"
        case .pick: "↑↓"
        case .new: "N"
        case .newRelease: "R"
        case .restore: "R"
        case .edit: "E"
        case .rename: "F2"
        case .delete: "Del"
        case .archive: "A"
        case .done: "D"
        case .today: "F"
        case .step: "Shift+←→"
        case .comment: "C"
        case .copyNotes: "C"
        case .search: mod + "+Shift+K"
        case .closeSession: mod + "+Shift+W"
        case .togglePanel: mod + "+B"
        case .findInOutput: mod + "+Shift+F"
        case .dictate: mod + "+Shift+Space"
        case .editor: mod + "+G"
        case .askCommand: "#"
        case .agents: mod + "+1"
        case .office: mod + "+2"
        case .spendView: "V"
        case .settings: mod + "+,"
        case .paste: mod + "+V"
        case .copy: mod + "+Shift+C"
        case .copySelection: mod + "+C"
        case .zoomIn: mod + "++"
        case .zoomOut: mod + "+-"
        case .zoomReset: mod + "+0"
        case .nextSession: mod + "+Tab"
        case .previousSession: mod + "+Shift+Tab"
        case .openShell: mod + "+Enter"
        case .toSession: mod + "+Enter"
        case .newLine: "Shift+Enter"
        case .complete: "Tab"
        case .update: "U"
        case .access: "L"
        case .signIn: "L"
        case .agentAccount: "C"
        case .howToInstall: "O"
        case .copyDiagnostics: "C"
        case .startOver: "Z"
        case .quit: "Q"
        case .setUpCommands: "T"
        case .voiceModel: "M"
        case .openAiKey: "K"
        case .openFile: "O"
        case .resetId: "I"
        case .openPrivacy: "P"
        case .language: "G"
        case .allowOnce: "Y"
        case .allowSession: mod + "+Y"
        case .refuse: "N"
        }
    }

    /// A pair of the keys line for an action: its key and the words of this screen.
    public static func pair(_ action: InputAction, _ verb: String, tone: KeyTone = .normal) -> KeyPair {
        KeyPair(key(action), verb, tone: tone)
    }

    /// The action of a key on a screen that offers these actions, or nil.
    public static func actionOf(_ key: String, _ offered: [InputAction]) -> InputAction? {
        offered.first { Self.key($0) == key }
    }

    /// A text with {key:search} in it, filled with the keys of the actions (D-576). The twin of
    /// InputMap.Fill.
    public static func fill(_ text: String) -> String {
        var filled = text
        var from = filled.startIndex
        while let open = filled.range(of: "{key:", range: from..<filled.endIndex),
              let close = filled[open.upperBound...].firstIndex(of: "}") {
            let name = String(filled[open.upperBound..<close]).lowercased()
            guard let action = InputAction.allCases.first(where: { $0.rawValue.lowercased() == name }) else {
                from = filled.index(after: close)
                continue
            }
            let key = key(action)
            filled.replaceSubrange(open.lowerBound...close, with: key)
            from = filled.index(open.lowerBound, offsetBy: key.count)
        }
        return filled
    }
}
