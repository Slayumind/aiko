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

    /// The one limit an environment shows: of its agents in use the one closer to its end (D-675), nil when
    /// nobody works there. Equal ones name the first, the agent of the environment. An agent with no data
    /// leaves the place to the other, which keeps its sign. Rows: spec/cases/agent-limits, "nearest".
    public static func nearest(_ agents: [AgentLimit], _ now: Date) -> LimitBadge? {
        guard let nearest = nearestAgent(agents, now), var badge = forSnapshot(nearest.snapshot, now) else { return nil }
        badge.agent = agents.count > 1 ? nearest.agent : ""
        return badge
    }

    /// The agent the tooltip names: the one of the limit the environment shows, and with nobody at work the
    /// one with the most room, so the line always has a number. Nil when no agent has one. Rows:
    /// spec/cases/agent-limits, "told".
    public static func told(_ agents: [AgentLimit], _ now: Date) -> AgentLimit? {
        if let nearest = nearestAgent(agents, now) { return nearest }
        var freest: (agent: AgentLimit, percent: Int)?
        for one in agents {
            guard let percent = forSnapshot(one.snapshot, now)?.percent, percent < (freest?.percent ?? .max) else { continue }
            freest = (one, percent)
        }
        return freest?.agent
    }

    private static func nearestAgent(_ agents: [AgentLimit], _ now: Date) -> AgentLimit? {
        var nearest: (agent: AgentLimit, percent: Int)?
        for one in agents where one.inUse {
            guard let percent = forSnapshot(one.snapshot, now)?.percent, percent > (nearest?.percent ?? -1) else { continue }
            nearest = (one, percent)
        }
        return nearest?.agent
    }

    /// The limit the window of the terminal speaks for: the one of the agent of the open talk, nil when
    /// that agent has no numbers or is not in use. With no talk open (agent nil), the one of Claude, as
    /// before there was another agent. Rows: spec/cases/agent-limits, "open".
    public static func open(_ agents: [AgentLimit], _ agent: String?, _ now: Date) -> LimitBadge? {
        let id = agent ?? AgentCatalog.claudeId
        return agents.first { $0.agent == id }.flatMap { $0.inUse ? forSnapshot($0.snapshot, now) : nil }
    }

    /// How full the freest agent of an environment is; nil when no agent has numbers. Rows:
    /// spec/cases/agent-limits, "room".
    public static func room(_ agents: [AgentLimit], _ now: Date) -> Int? {
        agents.compactMap { forSnapshot($0.snapshot, now)?.percent }.min()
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

    /// Whether the person works with this agent now (works). Only the limits of agents in use tire Aiko and
    /// stand on the button of the environment (D-675).
    public var inUse: Bool

    public init(_ agent: String, _ snapshot: LimitSnapshot, inUse: Bool = true) {
        self.agent = agent
        self.snapshot = snapshot
        self.inUse = inUse
    }

    /// An agent is in use while a session of it runs in the window of Aiko. Claude Code also works outside
    /// it, in an editor or a terminal: outside says whether such a session is open, nil when no hook can
    /// tell, and then it counts. Rows: spec/cases/agent-limits, "use".
    public static func works(_ agent: String, runsHere: Bool, outside: Bool?) -> Bool {
        runsHere || (agent == AgentCatalog.claudeId && (outside ?? true))
    }
}
