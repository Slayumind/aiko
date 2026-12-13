import Foundation

/// The limit of an environment in the summary: «42% · сброс через 2 ч 23 м» in the tone of its
/// tab. text is empty when nothing is known: no value is an empty place.
public struct DashLimit: Sendable, Equatable {
    public let environment: String
    public let text: String
    public let tone: LimitTone
}

/// How long a thing waits, in the words of the guard band, and the limit of an environment closer
/// to its end, as the chip of the environment shows it. Cases: spec/cases/office-dashboard (ages).
/// The twin of DashWaiting.cs.
public enum DashWaiting {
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
}
