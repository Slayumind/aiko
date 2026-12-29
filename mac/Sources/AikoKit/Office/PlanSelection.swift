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

    /// Whether the name of a deck over its rows in a column stays bright: while any of them does.
    public static func lit(_ pick: PlanPick?, _ group: PlanGroup, _ scale: PlanScale) -> Bool {
        pick == nil || group.rows.contains { lit(pick, $0, scale) }
    }

    /// Whether a division of a bar stays bright: a free place of the norm always, every division
    /// while a card or a release is picked (the bars say where it can go by Shift+arrows), and
    /// otherwise a division when any row it stands for is lit.
    public static func lit(_ pick: PlanPick?, _ column: PlanColumn, _ block: BarBlock, _ scale: PlanScale) -> Bool {
        if block.free || pick?.kind == .card || pick?.kind == .release {
            return true
        }

        let rows = column.rows
        guard let at = block.item else { return false }
        return lit(pick, rows[at], scale)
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

    /// The selected card or release: what stands in the panel and what Cmd+Enter goes into.
    public static func work(_ pick: PlanPick?) -> PlanKey? {
        guard let pick, pick.kind == .card || pick.kind == .release else {
            return nil
        }

        return pick.item
    }

    /// The deck Enter opens: a selected deck, nothing else (a card or a release is in the panel
    /// already, D-579). The keys line offers Enter only when it opens something.
    public static func opens(_ pick: PlanPick?) -> String? {
        guard let pick, pick.kind == .deck, let deck = pick.deck, !deck.isEmpty else {
            return nil
        }

        return deck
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

    /// The pairs of the keys line of the Plan: Tab scale, Cmd+Shift+K search, Enter only when it
    /// opens a deck, Esc with any selection: the line says only what can be done now (D-572). The
    /// month scale adds R new release, as a deck does (D-567), or new goal when it goes to an area.
    /// A selected card or release puts Cmd+Enter to session first; session is nil for any other
    /// selection.
    public static func keys(_ scale: PlanScale, _ pick: PlanPick?, goal: Bool = false, session: Bool? = nil) -> [KeyPair] {
        KeyPairs.sessionFirst(session)
            + [KeyPair(InputMap.key(.switchView), Strings.planKeyScale)]
            + (opens(pick) != nil ? [KeyPair(InputMap.key(.open), Strings.planKeyOpen)] : [])
            + (scale == .month ? [KeyPair(InputMap.key(.newRelease), goal ? Strings.keysNewGoal : Strings.keysNewRelease)] : [])
            + (pick != nil ? [KeyPair(InputMap.key(.back), Strings.planKeyClear)] : [])
            + [KeyPairs.search]
    }
}
