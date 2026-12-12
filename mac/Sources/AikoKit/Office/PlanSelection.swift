import Foundation

/// What can be selected on the Plan.
public enum PlanPickKind: String, Sendable {
    /// A column, by its head.
    case column = "Column"

    /// A deck, by the head of its group in any column or its line in the panel: it is selected in
    /// every column.
    case deck = "Deck"

    /// A card, in the day scale.
    case card = "Card"

    /// A release or a goal, in the month scale; in the day scale its cards stay lit.
    case release = "Release"
}

/// One selection of the Plan. column is set for a column, deck for a deck, item for a card or a
/// release. The twin of PlanPick in PlanSelection.cs.
public struct PlanPick: Sendable, Equatable {
    public let kind: PlanPickKind
    public let column: Int
    public let deck: String?
    public let item: PlanKey?

    public init(_ kind: PlanPickKind, column: Int = -1, deck: String? = nil, item: PlanKey? = nil) {
        self.kind = kind
        self.column = column
        self.deck = deck
        self.item = item
    }

    public static func ofColumn(_ column: Int) -> PlanPick { PlanPick(.column, column: column) }

    public static func ofDeck(_ deck: String) -> PlanPick { PlanPick(.deck, deck: deck) }

    public static func ofCard(_ card: PlanKey) -> PlanPick { PlanPick(.card, item: card) }

    public static func ofRelease(_ release: PlanKey) -> PlanPick { PlanPick(.release, item: release) }
}

/// The selection of the Plan (DESIGN, «Поведение»): a click selects, a click on the same thing, on
/// empty space or Esc clears it. The selected stays bright and the rest fades to BarTrack. The
/// selected release stays selected when the scale changes, and a selected card selects its release
/// in the month scale (D-549). Cases: spec/cases/office-plan. The twin of PlanSelection.cs.
public enum PlanSelection {
    /// A click on a thing: it is selected, or cleared when it was selected already.
    public static func toggle(_ current: PlanPick?, _ picked: PlanPick) -> PlanPick? {
        current == picked ? nil : picked
    }

    /// What a click on a row selects: a card in the day scale, a release in the month scale.
    public static func ofRow(_ row: PlanRow, _ scale: PlanScale) -> PlanPick {
        scale == .day ? .ofCard(row.key) : .ofRelease(row.key)
    }

    /// Whether a row stays bright: always without a selection.
    public static func lit(_ pick: PlanPick?, _ row: PlanRow, _ scale: PlanScale) -> Bool {
        guard let pick else {
            return true
        }

        switch pick.kind {
        case .column: return row.column == pick.column
        case .deck: return row.deck == pick.deck
        case .card: return scale == .day && row.key == pick.item
        case .release: return scale == .month ? row.key == pick.item : row.release == pick.item
        }
    }

    /// Whether a division of a bar stays bright: a free place of the norm always, a division when
    /// any row it stands for is lit.
    public static func lit(_ pick: PlanPick?, _ column: PlanColumn, _ block: BarBlock, _ scale: PlanScale) -> Bool {
        let rows = column.rows
        return block.free || block.items.contains { lit(pick, rows[$0], scale) }
    }

    /// The selection after the scale changed, from the board of the old scale: a card becomes its
    /// release, or nothing when it has none; a column is cleared; a deck and a release stay.
    public static func rescale(_ pick: PlanPick?, _ from: PlanBoard) -> PlanPick? {
        guard let pick else {
            return nil
        }

        switch pick.kind {
        case .card: return pick.item.flatMap { from.find($0)?.release }.map(PlanPick.ofRelease)
        case .column: return nil
        case .deck, .release: return pick
        }
    }

    /// What Enter opens: the selected card or release, nothing else.
    public static func openable(_ pick: PlanPick?) -> PlanKey? {
        guard let pick, pick.kind == .card || pick.kind == .release else {
            return nil
        }

        return pick.item
    }

    /// The deck a new release from the month scale goes to: the selected deck, or the deck of the
    /// selected release. Nil without one, and for the cards without a deck.
    public static func deckOf(_ pick: PlanPick?, _ month: PlanBoard) -> String? {
        guard let pick else {
            return nil
        }

        let deck: String?
        switch pick.kind {
        case .deck: deck = pick.deck
        case .release: deck = pick.item.flatMap { month.find($0)?.deck }
        case .card, .column: deck = nil
        }

        return deck?.isEmpty == false ? deck : nil
    }

    /// The pairs of the keys line of the Plan: Tab scale, Enter open, Esc clear the selection, /
    /// search. The month scale adds N new release, or new goal when it goes to an area.
    public static func keys(_ scale: PlanScale, selected: Bool, goal: Bool = false) -> [KeyPair] {
        [KeyPair(InputMap.key(.switchView), Strings.planKeyScale)]
            + (selected ? [KeyPair(InputMap.key(.open), Strings.planKeyOpen)] : [])
            + (scale == .month ? [KeyPair(InputMap.key(.newRelease), goal ? Strings.keysNewGoal : Strings.keysNewRelease)] : [])
            + (selected ? [KeyPair(InputMap.key(.back), Strings.planKeyClear)] : [])
            + [KeyPairs.search]
    }
}
