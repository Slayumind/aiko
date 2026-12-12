import Foundation

/// ↑ and ↓ on the Plan, a deck and the dashboard (D-585): they select the neighbour row, in the
/// order a person reads the board — a column from the top down, then the next column. With nothing
/// of the kind selected ↓ takes the first row and ↑ the last; at the ends of the board the selection
/// stays. Cases: spec/cases/board-step. The twin of BoardStep.cs.
public enum BoardStep {
    /// The row next to the current one in the order, step -1 or +1. Nil only for an empty order.
    public static func neighbor<T: Equatable>(_ order: [T], _ current: T?, _ step: Int) -> T? {
        guard let first = order.first, let last = order.last else {
            return nil
        }

        if step == 0 {
            return current
        }

        guard let current, let at = order.firstIndex(of: current) else {
            return step > 0 ? first : last
        }

        return order[min(max(at + step, 0), order.count - 1)]
    }

    /// The Plan: the rows of the columns it shows. A card in the day scale, a release in the month
    /// scale. A column or a deck selected counts as no row.
    public static func plan(_ board: PlanBoard, _ pick: PlanPick?, _ step: Int, shown: (PlanColumn) -> Bool) -> PlanPick? {
        let rows = board.columns.filter(shown).flatMap(\.rows)
        let current = PlanSelection.work(pick).flatMap { key in rows.first { $0.key == key } }
        return neighbor(rows, current, step).map { PlanSelection.ofRow($0, board.scale) } ?? pick
    }

    /// A deck: its cards. A selected release leads into its first card, ↓ or ↑ alike.
    public static func deck(_ board: DeckBoard, _ pick: DeckPick?, _ step: Int) -> DeckPick? {
        let cards = board.columns.flatMap(\.cards)
        if let pick, pick.kind == .release, let first = cards.first(where: { $0.group == pick.number }) {
            return .ofCard(first.card.number)
        }

        let current = pick?.kind == .card ? cards.first { $0.card.number == pick?.number } : nil
        return neighbor(cards, current, step).map { .ofCard($0.card.number) } ?? pick
    }

    /// A deck by months (D-595): its releases, a column from the top down, then the next column.
    public static func months(_ columns: [DeckMonthColumn], _ pick: DeckPick?, _ step: Int) -> DeckPick? {
        let rows = columns.flatMap(\.rows)
        let current = pick?.kind == .release ? rows.first { $0.release.number == pick?.number } : nil
        return neighbor(rows, current, step).map { .ofRelease($0.release.number) } ?? pick
    }

    /// The dashboard: its cards and releases, day by day.
    public static func dash(_ board: DashBoard, _ pick: DashPick?, _ step: Int) -> DashPick? {
        let items = board.items
        let current = pick?.kind == .item ? items.first { $0.key == pick?.item } : nil
        return neighbor(items, current, step).map { .ofItem($0.key) } ?? pick
    }
}
