import Foundation

/// The two branches of the window (D-595): conversations with agents, and the Office.
public enum WindowBranch: Sendable {
    case agents
    case office
}

/// The sign and number on a chip of the column: the most important state in its colour and how
/// many agents wait for the person, `/ 6` or `? 1`; `* 2` when they only work.
public struct ChipMark: Sendable, Equatable {
    public let sign: StateSign
    public let count: Int

    public init(_ sign: StateSign, _ count: Int) {
        self.sign = sign
        self.count = count
    }
}

/// What a chip of the left column shows (D-595): the face of the Agents chip, the sign and number
/// on the chip of another branch or environment, the full row in its tip and the limit.
/// Rows: spec/cases/branch-chips. The twin of BranchChips.cs.
public enum BranchChips {
    /// The icon of the Agents chip without a persona.
    public static let noFaceIcon = "square-terminal"

    /// The icon of the Office chip.
    public static let officeIcon = "cards-blank"

    /// The percent comes on the chip of an environment from here: half the limit is spent (D-597).
    public static let percentFrom = 50

    /// From here a limit takes a colour: yellow (D-613).
    public static let nearFrom = 75

    /// The face of the Agents chip, from all agents of both environments in the order of D-584:
    /// stopped, asks, free, then the limit, then working. rooms holds the room of each environment
    /// (LimitBadge.room), and the freest decides (TrayMood.room): the limit comes before the work only when
    /// no environment has an agent with room left. With nobody to speak of the face is the one at rest,
    /// as on the menu bar icon (TrayMood.rest); fullest is the limit of each environment closest to its end,
    /// of the agents in use (LimitBadge.nearest). While nobody works with any agent, no limit makes her tired
    /// (D-675).
    /// Nil without a persona in any environment (D-199): the chip shows square-terminal instead.
    public static func face(_ agents: SessionCounts, rooms: [Int?], fullest: [Int?], persona: Bool) -> AikoFace? {
        if !persona {
            return nil
        }

        let limit = TrayMood.room(rooms) ?? 0
        let anyInUse = fullest.contains { $0 != nil }
        var faces: [AikoFace] = []
        if agents.stopped > 0 { faces.append(.error) }
        if agents.waiting > 0 { faces.append(.waiting) }
        if agents.done > 0 { faces.append(.done) }
        if limit >= TrayMood.asleepAt { faces.append(.asleep) } else if anyInUse, limit >= TrayMood.tiredAt { faces.append(.tired) }
        if agents.working > 0 { faces.append(.working) }
        return faces.max { TrayMood.importance($0) < TrayMood.importance($1) } ?? TrayMood.rest(fullest, rooms, persona: persona)
    }

    /// The mark of the Agents chip, always (D-597), and of the chip of an environment not chosen
    /// (D-600): one sign and one number, the rule of the tray (D-584), the colour of the most
    /// important state and the number of all who wait. Agents that only work show `*` and their
    /// number; nobody shows nothing.
    public static func mark(_ agents: SessionCounts) -> ChipMark? {
        let badge = agents.badge
        switch badge.kind {
        case .stopped: return ChipMark(.stopped, badge.count)
        case .waiting: return ChipMark(.asksYou, badge.count)
        case .done: return ChipMark(.yourTurn, badge.count)
        case .none: return agents.working > 0 ? ChipMark(.working, agents.working) : nil
        }
    }

    /// The full row for the tip: «остановилась 1 · спрашивают 2 · свободны 3 · работает 1», the
    /// most important first, zeros left out. Empty when nobody is there.
    public static func row(_ agents: SessionCounts) -> String {
        agents.marks.filter { $0.count > 0 }.map(word).joined(separator: " · ")
    }

    /// The limit on the chip of an environment: from 50 % (D-597), «82%»; nil below.
    public static func percent(_ percent: Int?) -> String? {
        guard let percent, percent >= percentFrom else { return nil }
        return "\(percent)%"
    }

    /// The step of a limit (D-608, D-613), as Claude Code colours it: yellow from 75 %, orange from
    /// 90 %, where the face gets tired, red at 100 %, where it falls asleep. The percent on the chip,
    /// the names of the folders and the frame of the terminal take the same step.
    public static func tone(_ percent: Int?) -> LimitStep {
        guard let percent else { return .plain }
        if percent >= TrayMood.asleepAt { return .reached }
        if percent >= TrayMood.tiredAt { return .close }
        return percent >= nearFrom ? .near : .plain
    }

    /// What fits on a chip of this width: the mark stays longer than the percent (D-595).
    public static func fit(
        _ room: Double, name: Double, mark: Double, percent: Double, agent: Double = 0
    ) -> (mark: Bool, percent: Bool, agent: Bool) {
        let both = name + mark + percent
        return both <= room
            ? (mark > 0, percent > 0, agent > 0 && both + agent <= room) : (mark > 0 && name + mark <= room, false, false)
    }

    /// The widths of the chips of a pair as shares of the room: equal while each content fits in an
    /// equal share; otherwise each takes room by what it holds, so the sign of «Агенты» stays next to
    /// a short «Офис» (D-597). When the pair holds more than its room, the chosen chip keeps all it
    /// needs and the others share the rest, so the percent of the chosen environment stays in sight
    /// (D-608). chosen: the index of the chosen chip, or -1.
    public static func shares(_ room: Double, _ needs: [Double], chosen: Int = -1) -> [Double] {
        let equal = needs.isEmpty ? 0 : room / Double(needs.count)
        if needs.allSatisfy({ $0 <= equal }) {
            return needs.map { _ in 1 }
        }

        let all = needs.reduce(0, +)
        guard all > room, needs.indices.contains(chosen), needs[chosen] < room else {
            return needs.map { $0 / all }
        }

        let left = room - needs[chosen]
        let others = all - needs[chosen]
        return needs.enumerated().map { at, need in at == chosen ? need / room : left * (need / others) / room }
    }

    /// The words after Aiko in the title bar: the branch, and the environment when the column is
    /// folded and the agents branch shows one.
    public static func `where`(_ branch: WindowBranch, folded: Bool, _ environment: String) -> String {
        if branch == .office { return Strings.office }
        return folded && !environment.isEmpty ? Strings.branchAgents + " · " + environment : Strings.branchAgents
    }

    private static func word(_ mark: SessionMark) -> String {
        let one = mark.count == 1
        let format = switch mark.sign {
        case .stopped: one ? Strings.chipStoppedOne : Strings.chipStoppedMany
        case .asksYou: one ? Strings.chipAsksOne : Strings.chipAsksMany
        case .yourTurn: one ? Strings.chipFreeOne : Strings.chipFreeMany
        default: one ? Strings.chipWorkingOne : Strings.chipWorkingMany
        }
        return Strings.format(format, mark.count)
    }
}
