import Foundation

/// The state of a row: one sign left of its name, in every list, on the island and on the tabs
/// (D-552). Every sign is one character, and no two signs share it (D-571). A sign says what the
/// person reads in it, not what happens inside the agent (D-580): a question, a plan to approve and
/// a permission for a command are one sign, the agent asks you. In a row it stands in brackets,
/// «[~]», a column three characters wide; in a count on the island and the tabs it stands alone.
/// The word of the state is only in the tip of the sign. The twin of StateSign in StateSigns.cs.
public enum StateSign: String, Sendable, CaseIterable {
    /// `*` a session works.
    case working = "Working"
    /// `-` a session sleeps: no program runs.
    case asleep = "Asleep"
    /// `~` the agent made its move and waits for the person.
    case yourTurn = "YourTurn"
    /// `?` the agent asks the person something and cannot go on without the answer: a question, a
    /// plan to approve, a permission for a command.
    case asksYou = "AsksYou"
    /// `/` a session stopped by itself.
    case stopped = "Stopped"
    /// `#` a card is blocked.
    case blocked = "Blocked"
    /// ` ` an item or a card is open: «[ ]» in a row.
    case open = "Open"
    /// `x` an item or a card is done: «[x]» in a row.
    case done = "Done"
}

/// The colour of a sign answers one question, is the person needed here (D-584): quiet nothing
/// happens, positive it goes on or ended without the person, caution it waits for the person,
/// critical a problem that will not go on by itself. Red is danger and problems: a state as well
/// as a delete. The tones are in the order of their importance.
public enum SignTone: String, Sendable, CaseIterable, Comparable {
    case quiet = "Quiet"
    case positive = "Positive"
    case caution = "Caution"
    case critical = "Critical"

    public static func < (left: SignTone, right: SignTone) -> Bool {
        allCases.firstIndex(of: left)! < allCases.firstIndex(of: right)!
    }
}

/// The one table of the state signs: the character, the colour and the word of the tip.
/// Rows: spec/cases/series, "signs". The twin of StateSigns.cs.
public enum StateSigns {
    public static func text(_ sign: StateSign) -> String {
        switch sign {
        case .working: "*"
        case .asleep: "-"
        case .yourTurn: "~"
        case .asksYou: "?"
        case .stopped: "/"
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
        case .working, .yourTurn, .done: .positive
        case .asksYou: .caution
        case .stopped, .blocked: .critical
        case .asleep, .open: .quiet
        }
    }

    /// The order of the signs where the person is counted (D-584): red first, then yellow, then
    /// green. Tabs, the island, «Ждут тебя», the tray and the sound all take it from here.
    public static func byImportance(_ signs: [StateSign]) -> [StateSign] {
        signs.stableSorted { tone($0) > tone($1) }
    }

    /// The most important of the signs, or nil for none.
    public static func mostImportant(_ signs: [StateSign]) -> StateSign? {
        byImportance(signs).first
    }

    /// The word of the state, for the tip of the sign.
    public static func word(_ sign: StateSign) -> String {
        switch sign {
        case .working: Strings.terminalWorking
        case .asleep: Strings.terminalAsleep
        case .yourTurn: Strings.signYourTurn
        case .asksYou: Strings.signAsksYou
        case .stopped: Strings.terminalStopped
        case .blocked: Strings.signBlocked
        case .open: Strings.signOpen
        case .done: Strings.signDone
        }
    }

    /// The island and the tabs of the environments count only the signs where the person is
    /// needed: `~ ? /`.
    public static func needsYou(_ sign: StateSign) -> Bool {
        [.yourTurn, .asksYou, .stopped].contains(sign)
    }

    /// The sign of a session row. A row the person has seen has none, as before.
    public static func of(_ state: RowState) -> StateSign? {
        switch state {
        case .working: .working
        case .waiting: .asksYou
        case .done: .yourTurn
        case .read: nil
        case .asleep: .asleep
        case .stopped: .stopped
        }
    }

    /// The sign of a checklist item: done or open.
    public static func of(done: Bool) -> StateSign {
        done ? .done : .open
    }

    /// What an open session is doing, for the row of the card or release it works on. Unlike the
    /// list of sessions it does not care whether the person has seen it: a card says that its
    /// session waits for the person as long as it does. No terminal is a session asleep.
    public static func ofSession(_ activity: TerminalActivity?) -> StateSign {
        switch activity {
        case nil: .asleep
        case .working: .working
        case .waiting: .asksYou
        case .exited: .stopped
        default: .yourTurn
        }
    }

    /// The sign of a card or a release, the one place every screen takes it from: done stays
    /// done; an open session puts its sign where [ ] or # stood; then blocked; then open.
    /// Rows: spec/cases/series, "work".
    public static func ofWork(done: Bool, blocked: Bool, session: StateSign? = nil) -> StateSign {
        done ? .done : session ?? (blocked ? .blocked : .open)
    }
}
