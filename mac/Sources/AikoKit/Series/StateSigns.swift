import Foundation

/// The state of a row: one sign left of its name, in every list, on the island and on the tabs
/// (D-552). Every sign is one character, and no two signs share it (D-571). In a row it stands in
/// brackets, «[~]», a column three characters wide; in a count on the island and the tabs it stands
/// alone. The word of the state is only in the tip of the sign. The twin of StateSign in
/// StateSigns.cs.
public enum StateSign: String, Sendable, CaseIterable {
    /// `*` a session works.
    case working = "Working"
    /// `-` a session sleeps: no program runs.
    case asleep = "Asleep"
    /// `~` the agent made its move and waits for the person.
    case yourTurn = "YourTurn"
    /// `|` a session waits for a permission.
    case permission = "Permission"
    /// `?` the agent asked a question.
    case question = "Question"
    /// `/` a session stopped by itself.
    case stopped = "Stopped"
    /// `!` a checklist item the judge did not accept.
    case notAccepted = "NotAccepted"
    /// `#` a card is blocked.
    case blocked = "Blocked"
    /// ` ` an item or a card is open: «[ ]» in a row.
    case open = "Open"
    /// `x` an item or a card is done: «[x]» in a row.
    case done = "Done"
}

/// The colour of a sign, one palette for all (D-552): caution means the person is needed, positive
/// means done, muted means it goes on, quiet means rest. Red is never a state.
public enum SignTone: String, Sendable {
    case muted = "Muted"
    case quiet = "Quiet"
    case caution = "Caution"
    case positive = "Positive"
}

/// The one table of the state signs: the character, the colour and the word of the tip.
/// Rows: spec/cases/series, "signs". The twin of StateSigns.cs.
public enum StateSigns {
    public static func text(_ sign: StateSign) -> String {
        switch sign {
        case .working: "*"
        case .asleep: "-"
        case .yourTurn: "~"
        case .permission: "|"
        case .question: "?"
        case .stopped: "/"
        case .notAccepted: "!"
        case .blocked: "#"
        case .open: " "
        case .done: "x"
        }
    }

    /// The sign as a row shows it: in brackets, as wide as «[x]».
    public static func inRow(_ sign: StateSign) -> String {
        "[" + text(sign) + "]"
    }

    public static func tone(_ sign: StateSign) -> SignTone {
        switch sign {
        case .working: .muted
        case .asleep, .open: .quiet
        case .done: .positive
        default: .caution
        }
    }

    /// The word of the state, for the tip of the sign.
    public static func word(_ sign: StateSign) -> String {
        switch sign {
        case .working: Strings.terminalWorking
        case .asleep: Strings.terminalAsleep
        case .yourTurn: Strings.signYourTurn
        case .permission: Strings.signPermission
        case .question: Strings.signQuestion
        case .stopped: Strings.terminalStopped
        case .notAccepted: Strings.signNotAccepted
        case .blocked: Strings.signBlocked
        case .open: Strings.signOpen
        case .done: Strings.signDone
        }
    }

    /// The island and the tabs of the environments count only the signs where the person is
    /// needed: `~ | ? /`.
    public static func needsYou(_ sign: StateSign) -> Bool {
        [.yourTurn, .permission, .question, .stopped].contains(sign)
    }

    /// The sign of a session row. A row the person has seen has none, as before. A waiting row is
    /// a permission: the hook does not tell a question apart yet.
    public static func of(_ state: RowState) -> StateSign? {
        switch state {
        case .working: .working
        case .waiting: .permission
        case .done: .yourTurn
        case .read: nil
        case .asleep: .asleep
        case .stopped: .stopped
        }
    }

    /// The sign of a card or a checklist item: done, blocked or open.
    public static func of(done: Bool, blocked: Bool = false) -> StateSign {
        done ? .done : blocked ? .blocked : .open
    }
}
