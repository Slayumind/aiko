import Foundation

/// Aiko's faces, the same seven in every style (D-199, D-215).
public enum AikoFace: Sendable, Equatable, CaseIterable {
    case fresh
    case tired
    case asleep
    case working
    case waiting
    case done
    case error
}

/// A face on the icon and when it came.
public struct FaceMoment: Sendable, Equatable {
    public let face: AikoFace
    public let since: Date

    public init(face: AikoFace, since: Date) {
        self.face = face
        self.since = since
    }
}

/// Which face Aiko has at rest (D-673), and which one an event brings and for how long (D-199, D-211).
/// An event is a moment, not a state: its face stays for two seconds, then she rests again. No timer
/// runs while nothing happens.
public enum TrayMood {
    public static let showFor: TimeInterval = 2

    public static let tiredAt = 90
    public static let asleepAt = 100

    private static let lookAgainWithin: TimeInterval = 600

    /// A file seen for the first time with an older event in it is history, for example a session
    /// file read when Aiko starts. History brings no face.
    public static let newEventWithin: TimeInterval = 30

    /// The face for a change in one session's file. Null when the activity did not change: a new
    /// tool call in a working session is not a new moment.
    public static func forActivity(
        _ before: ActivityRecord?, _ after: ActivityRecord, _ now: Date
    ) -> AikoFace? {
        if before?.activity == after.activity || now.timeIntervalSince(after.at) > newEventWithin {
            return nil
        }

        switch after.activity {
        case .working: return .working
        case .waiting: return .waiting
        case .done: return .done
        case .error: return .error
        case .outOfLimit: return .asleep
        case .ended: return nil
        }
    }

    /// How full the freest environment is, by the room of each (LimitBadge.room): Aiko is tired only
    /// when no environment has room left (D-623). An environment without numbers counts as one with
    /// room; nil when nothing is known anywhere. Rows: spec/cases/agent-limits, "room".
    public static func room(_ rooms: [Int?]) -> Int? {
        rooms.contains { $0 != nil } ? rooms.map { $0 ?? 0 }.min() : nil
    }

    /// The face while nothing happens (D-673). fullest: the limit of each environment closest to its end, of
    /// the agents in use (LimitBadge.nearest, D-675); she is tired as soon as one of them takes a colour,
    /// yellow at 75 %. rooms: as in room, of every agent; with no agent left to work she sleeps. Without a
    /// persona anywhere she is calm. Rows: spec/cases/tray-mood, "rest".
    public static func rest(_ fullest: [Int?], _ rooms: [Int?], persona: Bool) -> AikoFace {
        guard persona else { return .fresh }
        if (room(rooms) ?? 0) >= asleepAt { return .asleep }
        return BranchChips.tone(fullest.compactMap { $0 }.max()) == .plain ? .fresh : .tired
    }

    /// How long Aiko waits before she looks at the limits again by herself: a limit turns over with nobody
    /// at work, and no new number comes to say it. The face and the percent on the button both follow, so it
    /// does not ask for a persona. nextReset: LimitSnapshot.nextReset; nil is never. A second after it, and
    /// never longer than ten minutes: a computer that slept did not count the time. Rows:
    /// spec/cases/tray-mood, "lookAgain".
    public static func lookAgainIn(_ nextReset: Date?, _ now: Date) -> TimeInterval? {
        guard let nextReset else { return nil }
        return min(nextReset.timeIntervalSince(now) + 1, lookAgainWithin)
    }

    /// The face for a limit crossing a line. Null for the first number Aiko sees: that is where the
    /// limit already was, not a change.
    public static func forLimit(_ before: Int?, _ after: Int?) -> AikoFace? {
        guard let was = before, let now = after else {
            return nil
        }

        if was < asleepAt && now >= asleepAt {
            return .asleep
        }

        if was < tiredAt && now >= tiredAt {
            return .tired
        }

        // The window turned over: rested again.
        return was >= tiredAt && now < tiredAt ? .fresh : nil
    }

    /// What is on the icon after an event. A face that asks for the person, or says something went
    /// wrong, is not pushed away by a calmer one that comes a moment later.
    public static func next(_ showing: FaceMoment?, _ incoming: AikoFace, _ now: Date) -> FaceMoment {
        guard let showing, !isOver(showing, now), importance(incoming) < importance(showing.face) else {
            return FaceMoment(face: incoming, since: now)
        }
        return showing
    }

    public static func isOver(_ moment: FaceMoment, _ now: Date) -> Bool {
        now.timeIntervalSince(moment.since) >= showFor
    }

    /// Faces come only from environments where the persona is on (D-199).
    public static func hasFace(_ environments: EnvironmentSettings) -> Bool {
        environments.environments.contains(where: \.persona)
    }

    /// The one order of the faces for the menu bar and the Agents chip (D-584, D-595): stopped, asks,
    /// free, then the limit, asleep before tired, then working, then fresh.
    public static func importance(_ face: AikoFace) -> Int {
        switch face {
        case .error: return 6
        case .waiting: return 5
        case .done: return 4
        case .asleep: return 3
        case .tired: return 2
        case .working: return 1
        case .fresh: return 0
        }
    }
}
