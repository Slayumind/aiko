import Foundation

/// The one percentage in the title bar of the terminal: the limit that is closer to its end (D-296).
public struct LimitBadge: Sendable, Equatable {
    public let kind: LimitKind
    public let percent: Int
    public let tone: LimitTone

    /// When the named window turns over; nil when it is not known.
    public var resetsAt: Date?

    /// The agent whose limit it is, for its sign; empty where the environment has one agent.
    public var agent = ""

    public init(kind: LimitKind, percent: Int, tone: LimitTone, resetsAt: Date? = nil) {
        self.kind = kind
        self.percent = percent
        self.tone = tone
        self.resetsAt = resetsAt
    }

    /// The one limit an environment shows: of its agents the one closer to its end. Equal ones name the
    /// first, the agent of the environment. An agent with no data leaves the place to the other, which
    /// keeps its sign. Rows: spec/cases/agent-limits, "nearest".
    public static func nearest(_ agents: [AgentLimit], _ now: Date) -> LimitBadge? {
        var nearest: LimitBadge?
        for one in agents {
            guard var badge = forSnapshot(one.snapshot, now), badge.percent > (nearest?.percent ?? -1) else { continue }
            badge.agent = agents.count > 1 ? one.agent : ""
            nearest = badge
        }
        return nearest
    }

    private static let kinds: [LimitKind] = [.fiveHour, .sevenDay]

    /// Nil when nothing is known. When both windows are equally full, the five hour one is named:
    /// it is the one that turns over first.
    public static func forSnapshot(_ snapshot: LimitSnapshot, _ now: Date) -> LimitBadge? {
        var fullest: LimitStatus?
        for kind in kinds {
            if let status = snapshot.statusAt(now, kind), status.percent > (fullest?.percent ?? -1) {
                fullest = status
            }
        }

        guard let chosen = fullest else { return nil }
        return LimitBadge(
            kind: chosen.kind,
            percent: chosen.percent,
            tone: CardState.toneFor(chosen.percent, snapshot.freshnessAt(now)),
            resetsAt: chosen.isReset ? nil : snapshot.windowResetsAt(chosen.kind))
    }
}

/// What is known of the limits of one agent of an environment (AIKO-716).
public struct AgentLimit: Sendable, Equatable {
    public let agent: String
    public let snapshot: LimitSnapshot

    public init(_ agent: String, _ snapshot: LimitSnapshot) {
        self.agent = agent
        self.snapshot = snapshot
    }
}
