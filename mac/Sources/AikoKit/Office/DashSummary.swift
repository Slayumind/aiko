import Foundation

/// What one part of the summary line says: the cards of the Plan not done yet, the cards taken for
/// today against the norm, the fullest limit of an environment, the agents that wait for an answer.
public enum DashPartKind: String, Sendable {
    case planned = "Planned"
    case today = "Today"
    case limit = "Limit"
    case waiting = "Waiting"
}

/// One part: quiet words and a value. environment and percent are set for a limit, over for a day
/// past its norm. The twin of DashPart in DashSummary.cs.
public struct DashPart: Sendable, Equatable {
    public let kind: DashPartKind
    public let words: String
    public let value: String
    public let environment: String?
    public let percent: Int?
    public let over: Bool

    public init(_ kind: DashPartKind, _ words: String, _ value: String, environment: String? = nil, percent: Int? = nil, over: Bool = false) {
        self.kind = kind
        self.words = words
        self.value = value
        self.environment = environment
        self.percent = percent
        self.over = over
    }
}

/// The line over the picture of this week (D-615): «в плане 41 · сегодня взято 14, свободно 6 ·
/// Personal 31% · ждёт ответа ? 1». A part with nothing to say is not there. Cases:
/// spec/cases/office-dashboard (summaries). The twin of DashSummary.cs.
public enum DashSummary {
    public static func parts(_ plan: PlanBoard, _ limits: [(environment: String, percent: Int?)], _ sessions: SessionCounts) -> [DashPart] {
        let today = plan.columns[0]
        var parts = [
            DashPart(.planned, Strings.dashPlanned, "\(plan.rows.filter { !$0.done }.count)"),
            DashPart(.today, Strings.dashToday, todayWords(today.count, plan.norm), over: today.over),
        ]
        for limit in limits {
            if let percent = limit.percent {
                parts.append(DashPart(.limit, limit.environment, "\(percent)%", environment: limit.environment, percent: percent))
            }
        }

        if sessions.waiting > 0 {
            parts.append(DashPart(.waiting, Strings.dashAsks, "\(sessions.waiting)"))
        }

        return parts
    }

    /// The line stands over the week that goes now. Over a past one it would speak of other days
    /// than the picture does.
    public static func shown(_ board: DashBoard) -> Bool {
        board.scale == .week && board.back == 0
    }

    /// «взято 14, свободно 6»; a full day names the norm instead: «взято 25, норма 20».
    private static func todayWords(_ taken: Int, _ norm: Int) -> String {
        taken < norm
            ? Strings.format(Strings.dashTakenFree, taken, norm - taken)
            : Strings.format(Strings.dashTakenNorm, taken, norm)
    }
}
