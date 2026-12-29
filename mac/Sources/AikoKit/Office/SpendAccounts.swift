import Foundation

/// One window of an account in the panel of Spend: «5ч  31%  2ч 10м».
public struct AccountWindow: Sendable, Equatable {
    public let name: String
    public let percent: String
    public let step: LimitStep
    public let resets: String
}

/// The limits of one agent of an environment in the panel of Spend (AIKO-716): both windows, and under
/// them quiet words when the numbers are old or not there. The twin of SpendAccounts.cs.
public struct AccountView: Sendable, Equatable {
    public let agent: String
    public let windows: [AccountWindow]
    public let note: String

    /// A file Aiko cannot read says «нет данных», never a zero. Numbers older than 15 minutes say when
    /// they came and take no colour. Rows: spec/cases/agent-limits, "accounts".
    public static func of(_ limit: AgentLimit, _ now: Date, _ timeZone: TimeZone = .current) -> AccountView {
        let snapshot = limit.snapshot
        guard snapshot.hasData else {
            return AccountView(agent: limit.agent, windows: [], note: Strings.spendNoLimits)
        }

        let old = snapshot.freshnessAt(now) == .stale
        let windows = [LimitKind.fiveHour, .sevenDay].compactMap { kind in
            snapshot.statusAt(now, kind).map { status in
                AccountWindow(
                    name: CardText.shortWindowName(kind),
                    percent: CardText.percent(status.percent),
                    step: old ? .plain : BranchChips.tone(status.percent),
                    resets: status.isReset ? Strings.spendLimitReset : CardText.countdown(status.countdown))
            }
        }
        return AccountView(
            agent: limit.agent, windows: windows,
            note: old ? Strings.format(Strings.trayLastSeen, CardText.clock(snapshot.receivedAt, timeZone)) : "")
    }
}
