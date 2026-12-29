import Foundation

/// What the mark of a session in the list says (D-293, D-299).
public enum RowState: Sendable, Equatable {
    case working

    /// A request waits for the person.
    case waiting

    /// The turn ended and the person has not looked yet.
    case done

    /// The turn ended and the person has seen it. The row has no mark.
    case read

    /// No process runs for the session. The second line says when it was used last.
    case asleep

    /// The program ended by itself (D-351): Enter brings Claude Code back.
    case stopped
}

/// How long ago a session was used, as the second line of a sleeping row says it.
public enum UsedDay: Sendable, Equatable {
    /// Only the time is shown.
    case today
    case yesterday

    /// The date is shown.
    case earlier
}

/// What a running terminal is doing, as far as Aiko knows it.
public enum TerminalActivity: String, Sendable, Equatable {
    /// It runs and waits for nothing in particular.
    case idle
    case working

    /// Claude Code asks the person something.
    case waiting

    /// A turn ended and the person has not looked yet.
    case done

    /// The program ended by itself.
    case exited
}

/// A terminal that runs for a session, or ran and ended. Line is the last thing it did, in the
/// words of the second line of the row; empty when nothing is known.
public struct LiveTerminal: Sendable, Equatable {
    public let activity: TerminalActivity
    public let line: String

    /// When the terminal came to its activity, in seconds since 1970; zero when nothing is known.
    public var since: Int64 = 0

    public init(activity: TerminalActivity, line: String) {
        self.activity = activity
        self.line = line
    }

    /// The program of the session could not start (StartProblem): a problem of the row, not a sleep.
    public static var notStarted: LiveTerminal { LiveTerminal(activity: .exited, line: Strings.terminalRowNotStarted) }
}

public struct SessionRow: Sendable, Equatable {
    public let id: String
    public let name: String
    public let state: RowState
    public let line: String
    public let lastUsed: Int64
    public var kind: SessionKind = .agent

    /// The id of the agent, whose sign stands under the sign of the state (D-661). Empty for a
    /// command line.
    public var agent = ""

    /// Since when the row is in its state, in seconds since 1970: for a sleeping session when it
    /// was used last. Zero when nothing is known.
    public var since: Int64 = 0

    public init(id: String, name: String, state: RowState, line: String, lastUsed: Int64) {
        self.id = id
        self.name = name
        self.state = state
        self.line = line
        self.lastUsed = lastUsed
    }
}

/// How long a row is in its state, in the one unit the right of the row shows (D-557).
public enum WaitUnit: String, Sendable, Equatable {
    case underMinute
    case minutes
    case hours
    case days
}

/// The time at the right of a row: "4 h", "12 m".
public struct WaitTime: Sendable, Equatable {
    public let unit: WaitUnit
    public let count: Int

    public init(_ unit: WaitUnit, _ count: Int) {
        self.unit = unit
        self.count = count
    }
}

public struct RowGroup: Sendable, Equatable {
    public let folder: String
    public let name: String
    public let rows: [SessionRow]

    public init(folder: String, name: String, rows: [SessionRow]) {
        self.folder = folder
        self.name = name
        self.rows = rows
    }
}

/// The list of sessions of one environment as rows, and the count for the tab of the environment.
///
/// The twin of SessionRows.cs.
public enum SessionRows {
    /// Whether the program of a session with this state still runs: closing the session then
    /// stops it, and the tick that closes it says so (D-531).
    public static func runs(_ state: RowState) -> Bool {
        state != .asleep && state != .stopped
    }

    /// Whether the name and the second line of a row are quiet: a sleeping session steps back, as
    /// the names of the folders do (D-538).
    public static func quiet(_ state: RowState) -> Bool {
        state == .asleep
    }

    /// The sign left of the name (D-552), from the one table of StateSigns.
    public static func sign(_ row: SessionRow) -> StateSign? {
        StateSigns.of(row.state)
    }

    /// The time at the right of a row (D-557): how long it waits for the person, for the signs
    /// `~ ? /`, or how long it sleeps, for `-`. A working row and a row with no sign show
    /// nothing. Nil when there is nothing to show. Rows: spec/cases/terminal-window, "times".
    public static func time(_ row: SessionRow, now nowSeconds: Int64) -> WaitTime? {
        guard let sign = sign(row), StateSigns.needsYou(sign) || sign == .asleep, row.since > 0 else {
            return nil
        }

        let seconds = max(0, nowSeconds - row.since)
        switch seconds {
        case ..<60: return WaitTime(.underMinute, 0)
        case ..<3600: return WaitTime(.minutes, Int(seconds / 60))
        case ..<86400: return WaitTime(.hours, Int(seconds / 3600))
        default: return WaitTime(.days, Int(seconds / 86400))
        }
    }

    /// The time in the words of the strings: "4 h", "<1 m".
    public static func timeText(_ time: WaitTime) -> String {
        switch time.unit {
        case .underMinute: Strings.spanUnderMinute
        case .minutes: Strings.format(Strings.spanMinutes, time.count)
        case .hours: Strings.format(Strings.spanHours, time.count)
        case .days: Strings.format(Strings.spanDays, time.count)
        }
    }

    /// The second line of a row (D-661): what the session did last, or its state in a word. A
    /// command line says what it is: its sign and its name say the rest.
    /// Rows: spec/cases/terminal-window, "says".
    public static func says(_ row: SessionRow) -> String {
        if !row.line.isEmpty { return row.line }
        if row.kind == .shell { return Strings.terminalRowShell }
        return switch row.state {
        case .working: Strings.terminalEventThinking
        case .waiting: Strings.terminalEventAsksQuestion
        case .done: Strings.terminalRowAnswered
        case .asleep: Strings.terminalRowAsleep
        case .stopped: Strings.terminalStopped
        case .read: Strings.terminalRowReady
        }
    }

    /// The question in a row that is asked to close (D-557): a working session is stopped by the
    /// close, and the question says so. A session that waits or sleeps loses nothing.
    public static func closeQuestion(_ state: RowState) -> String {
        state == .working ? Strings.terminalStopAndCloseAsk : Strings.terminalCloseAsk
    }

    /// live gives the terminal of a session, or nil when none was started. pinned is the Office
    /// folder of the environment: its group comes first, also with no rows (D-496). bound are the
    /// project folders of the environment: they stay in the list with no rows too (D-557).
    public static func of(
        _ sessions: TerminalSessions, _ environment: String, live: (String) -> LiveTerminal?, pinned: String? = nil,
        bound: [String] = []
    ) -> [RowGroup] {
        sessions.groups(environment, pinned: pinned, bound: bound).map { group in
            RowGroup(folder: group.folder, name: group.name, rows: group.sessions.map { row($0, live($0.id)) })
        }
    }

    /// How many sessions of the environment wait for the person: the number on its tab.
    public static func waiting(_ sessions: TerminalSessions, _ environment: String, live: (String) -> LiveTerminal?) -> Int {
        sessions.open(environment).filter { live($0.id)?.activity == .waiting }.count
    }

    /// How many sessions of the environment finished a turn the person has not seen.
    public static func done(_ sessions: TerminalSessions, _ environment: String, live: (String) -> LiveTerminal?) -> Int {
        sessions.open(environment).filter { live($0.id)?.activity == .done }.count
    }

    /// How many sessions of the environment ended by themselves.
    public static func stopped(_ sessions: TerminalSessions, _ environment: String, live: (String) -> LiveTerminal?) -> Int {
        sessions.open(environment).filter { live($0.id)?.activity == .exited }.count
    }

    /// The day a session was used on, counted by the clock of the person: offsetMinutes is how far
    /// that clock is from UTC. A time that is still to come reads as today.
    public static func dayOf(_ usedSeconds: Int64, _ nowSeconds: Int64, offsetMinutes: Int) -> UsedDay {
        let day: Int64 = 86400
        let shift = Int64(offsetMinutes) * 60
        let days = max(0, floorDay(nowSeconds + shift, day) - floorDay(usedSeconds + shift, day))
        switch days {
        case 0: return .today
        case 1: return .yesterday
        default: return .earlier
        }
    }

    private static func floorDay(_ seconds: Int64, _ day: Int64) -> Int64 {
        (seconds - (((seconds % day) + day) % day)) / day
    }

    private static func row(_ session: TerminalSession, _ terminal: LiveTerminal?) -> SessionRow {
        let state: RowState
        switch terminal?.activity {
        case nil: state = .asleep
        case .working: state = .working
        case .waiting: state = .waiting
        case .done: state = .done
        case .exited: state = .stopped
        case .idle: state = .read
        }

        // A sleeping session says when it was used, not what it did last.
        var row = SessionRow(
            id: session.id, name: session.name, state: state,
            line: state == .asleep ? "" : terminal?.line ?? "", lastUsed: session.lastUsed)
        row.kind = session.kind
        row.agent = session.kind == .shell ? "" : session.agent
        row.since = state == .asleep ? session.lastUsed : terminal?.since ?? 0
        return row
    }
}
