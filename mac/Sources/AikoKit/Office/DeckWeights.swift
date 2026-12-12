import Foundation

/// The lens of the Office the column of decks is a legend for (D-595).
public enum OfficeLens: Sendable {
    case plan
    case dashboard
    case spend
    case deck
}

/// The weight of each deck on the right of the column of decks (D-595): on the Plan the cards (or
/// releases) the Plan shows, on the dashboard the things done in its window, in Spend the share.
/// A deck without weight shows «·». A deck screen shows no weights. Rows: spec/cases/office-decks,
/// "weights". The twin of DeckWeights.cs.
public enum DeckWeights {
    /// The mark of a deck that weighs nothing.
    public static let empty = "·"

    public static func ofPlan(_ board: PlanBoard) -> [DeckId: String] {
        counted(board.rows.map { DeckId($0.key.environment, $0.deck) })
    }

    public static func ofDashboard(_ board: DashBoard) -> [DeckId: String] {
        counted(board.items.map { DeckId($0.key.environment, $0.deck) })
    }

    /// Shares of the spend: «50%», «<1%» for a share under one percent but not zero.
    public static func ofSpend(_ spend: [DeckId: Double]) -> [DeckId: String] {
        let all = spend.values.reduce(0, +)
        if all <= 0 {
            return [:]
        }

        return spend.filter { $0.value > 0 }.mapValues { value in
            let share = value * 100 / all
            return share >= 1 ? "\(Int(share.rounded(.toNearestOrAwayFromZero)))%" : "<1%"
        }
    }

    /// The weight of one deck, «·» when it has none.
    public static func of(_ weights: [DeckId: String], _ deck: DeckId) -> String {
        weights[deck] ?? empty
    }

    private static func counted(_ decks: [DeckId]) -> [DeckId: String] {
        Dictionary(grouping: decks.filter { !$0.code.isEmpty }) { $0 }.mapValues { "\($0.count)" }
    }
}
