import Foundation

/// The Office of one environment as the day plan sees it. Here is the environment of the session.
public struct DayPlanOffice: Sendable, Equatable {
    public let environment: String
    public let office: OfficeData
    public let here: Bool

    public init(_ environment: String, _ office: OfficeData, here: Bool) {
        self.environment = environment
        self.office = office
        self.here = here
    }
}

/// Why a card is offered for today, from the strongest reason to the weakest.
public enum DayPlanReason: Sendable, CaseIterable, Comparable {
    /// It is in "later this week": the order there is the priority (D-492).
    case laterThisWeek

    /// Its release is promised for this month (D-474).
    case releaseThisMonth

    /// It is in To do.
    case toDo
}

public struct DayPlanPick: Sendable, Equatable {
    public let environment: String
    public let here: Bool
    public let card: OfficeCard
    public let reason: DayPlanReason

    public init(_ environment: String, _ here: Bool, _ card: OfficeCard, _ reason: DayPlanReason) {
        self.environment = environment
        self.here = here
        self.card = card
        self.reason = reason
    }
}

/// Norm is the sum of the daily norms of all environments, taken the cards already in Today in
/// all of them (D-491).
public struct DayPlan: Sendable, Equatable {
    public let norm: Int
    public let taken: Int
    public let picks: [DayPlanPick]

    public init(_ norm: Int, _ taken: Int, _ picks: [DayPlanPick]) {
        self.norm = norm
        self.taken = taken
        self.picks = picks
    }

    public var free: Int { max(0, norm - taken) }
}

/// "Plan the day" (D-469): a proposal of cards for Today that fits the norm of the person, read
/// from the Offices of both environments. It plans only Today: a promise for a weekday does not
/// exist (D-492). Nothing changes until the owner agrees and the agent takes the cards.
public enum OfficeDayPlan {
    public static func propose(_ offices: [DayPlanOffice], _ today: DateOnly) -> DayPlan {
        let norm = offices.map(\.office.dailyNorm).reduce(0, +)
        let taken = offices.map { OfficeDay.today($0.office).taken }.reduce(0, +)
        let free = max(0, norm - taken)

        let picks = offices
            .flatMap { source in candidates(source, today).enumerated().map { (pick: $0.element, index: $0.offset) } }
            .stableSorted { left, right in
                (left.pick.reason, left.pick.here ? 0 : 1, left.index) < (right.pick.reason, right.pick.here ? 0 : 1, right.index)
            }
            .prefix(free)
            .map(\.pick)
        return DayPlan(norm, taken, Array(picks))
    }

    /// The cards of one Office that could go into Today, each once, in the order of their reason.
    private static func candidates(_ source: DayPlanOffice, _ today: DateOnly) -> [DayPlanPick] {
        let office = source.office
        let free = office.cards.filter { card in
            card.status != .done
                && card.focus?.list != .today && card.focus?.list != .tomorrow
                && OfficeCards.blockersOf(office, card.number).isEmpty
        }

        let week = free
            .filter { $0.focus?.list == .week }
            .stableSorted { ($0.focus!.order, $0.number) < ($1.focus!.order, $1.number) }

        var releases: [Int: Int] = [:]
        for (index, release) in OfficeReleases.column(office, .thisMonth, today).enumerated() {
            releases[release.number] = index
        }

        func promisedRank(_ card: OfficeCard) -> Int? {
            card.release.flatMap { releases[$0] }
        }

        let promised = free
            .filter { $0.focus == nil && $0.status == .todo && promisedRank($0) != nil }
            .stableSorted { (promisedRank($0) ?? Int.max, $0.position, $0.number) < (promisedRank($1) ?? Int.max, $1.position, $1.number) }

        let todo = free
            .filter { $0.focus == nil && $0.status == .todo && promisedRank($0) == nil }
            .stableSorted { ($0.deck ?? "", $0.position, $0.number) < ($1.deck ?? "", $1.position, $1.number) }

        return week.map { DayPlanPick(source.environment, source.here, $0, .laterThisWeek) }
            + promised.map { DayPlanPick(source.environment, source.here, $0, .releaseThisMonth) }
            + todo.map { DayPlanPick(source.environment, source.here, $0, .toDo) }
    }
}
