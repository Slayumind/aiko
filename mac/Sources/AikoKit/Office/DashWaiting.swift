import Foundation

/// A session of the terminal as the window knows it now: what it does, its last hook event and
/// since when, in Unix milliseconds. event is nil when no hook spoke yet. The twin of LiveSession
/// in DashWaiting.cs.
public struct LiveSession: Sendable, Equatable {
    public let id: String
    public let name: String
    public let activity: TerminalActivity
    public let event: TerminalEventKind?
    public let detail: String
    public let since: Int64

    public init(id: String, name: String, activity: TerminalActivity, event: TerminalEventKind?, detail: String, since: Int64) {
        self.id = id
        self.name = name
        self.activity = activity
        self.event = event
        self.detail = detail
        self.since = since
    }
}

/// A line of «Ждут тебя»: the sign, what waits, and quiet «4 м · разрешение · session».
public struct WaitingRow: Sendable, Equatable {
    public let session: String
    public let sign: StateSign
    public let what: String
    public let meta: String
}

/// The limit of an environment in the summary: «42% · сброс через 2 ч 23 м» in the tone of its
/// tab. text is empty when nothing is known: no value is an empty place.
public struct DashLimit: Sendable, Equatable {
    public let environment: String
    public let text: String
    public let tone: LimitTone
}

/// What the dashboard says about the sessions and the limits (D-549, D-550): the sessions that wait
/// for the owner, only the signs where the owner is needed (`~ || ? x`), the newest first; and the
/// limit closer to its end, as the tab of the environment shows it. Cases:
/// spec/cases/office-dashboard. The twin of DashWaiting.cs.
public enum DashWaiting {
    /// The sign of a live session, or nil when it does not need the owner.
    public static func signOf(_ activity: TerminalActivity, _ lastEvent: TerminalEventKind?) -> StateSign? {
        switch activity {
        case .waiting: return lastEvent == .asksQuestion ? .question : .permission
        case .done: return .yourTurn
        case .exited: return .stopped
        default: return nil
        }
    }

    public static func rows(_ sessions: [LiveSession], _ now: Int64) -> [WaitingRow] {
        sessions
            .compactMap { session in signOf(session.activity, session.event).map { (session, $0) } }
            .stableSorted { $0.0.since > $1.0.since }
            .map { row($0.0, $0.1, now) }
    }

    /// How long a thing waits: «<1 м», «4 м», «1 ч», «2 д».
    public static func age(_ milliseconds: Int64) -> String {
        let minutes = max(0, milliseconds) / 60_000
        switch minutes {
        case ..<1: return Strings.spanUnderMinute
        case ..<60: return Strings.format(Strings.spanMinutes, minutes)
        case ..<(24 * 60): return Strings.format(Strings.dashAgeHours, minutes / 60)
        default: return Strings.format(Strings.dashAgeDays, minutes / (24 * 60))
        }
    }

    /// The limit of an environment from its snapshot: the window closer to its end and the time to
    /// its reset, in the tone of the tab.
    public static func limit(_ environment: String, _ snapshot: LimitSnapshot?, _ now: Date) -> DashLimit {
        guard let snapshot,
              let badge = LimitBadge.forSnapshot(snapshot, now),
              let status = snapshot.statusAt(now, badge.kind) else {
            return DashLimit(environment: environment, text: "", tone: .unknown)
        }

        let text = Strings.format(Strings.cardPercent, badge.percent) + " · " + CardText.resets(status.countdown)
        return DashLimit(environment: environment, text: text, tone: badge.tone)
    }

    private static func row(_ session: LiveSession, _ sign: StateSign, _ now: Int64) -> WaitingRow {
        let what = session.detail.isEmpty ? session.name : session.detail
        var meta = [age(now - session.since), word(sign)]
        if what != session.name {
            meta.append(session.name)
        }

        return WaitingRow(session: session.id, sign: sign, what: what, meta: meta.joined(separator: " · "))
    }

    /// The short word of the state in the quiet line: «разрешение», «вопрос».
    private static func word(_ sign: StateSign) -> String {
        switch sign {
        case .permission: return Strings.dashWaitPermission
        case .question: return Strings.dashWaitQuestion
        case .yourTurn: return Strings.dashWaitYourTurn
        default: return Strings.terminalStopped
        }
    }
}
