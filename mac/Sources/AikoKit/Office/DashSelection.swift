import Foundation

/// What can be selected on the dashboard.
public enum DashPickKind: String, Sendable {
    /// A day or a month, by its label.
    case column = "Column"

    /// A card or a release, by its division or its line in the panel.
    case item = "Item"

    /// A deck, by its line in the table or the head of its group in a list.
    case deck = "Deck"
}

/// One selection of the dashboard. column is set for a column, item for a card or a release, deck
/// for a deck. The twin of DashPick in DashSelection.cs.
public struct DashPick: Sendable, Equatable {
    public let kind: DashPickKind
    public let column: Int
    public let item: PlanKey?
    public let deck: String?

    public init(_ kind: DashPickKind, column: Int = -1, item: PlanKey? = nil, deck: String? = nil) {
        self.kind = kind
        self.column = column
        self.item = item
        self.deck = deck
    }

    public static func ofColumn(_ column: Int) -> DashPick { DashPick(.column, column: column) }

    public static func ofItem(_ item: PlanKey) -> DashPick { DashPick(.item, item: item) }

    public static func ofDeck(_ deck: String) -> DashPick { DashPick(.deck, deck: deck) }
}

/// The selection of the dashboard (D-550, DESIGN «Поведение»): a click selects, a click on the same
/// thing, on empty space or Esc clears it. The selected keeps its colour and the rest fades to
/// BarTrack. A roll of the window or a change of scale clears it. Cases:
/// spec/cases/office-dashboard. The twin of DashSelection.cs.
public enum DashSelection {
    /// A click on a thing: it is selected, or cleared when it was selected already.
    public static func toggle(_ current: DashPick?, _ picked: DashPick) -> DashPick? {
        current == picked ? nil : picked
    }

    /// Whether an item stays in its colour: always without a selection.
    public static func lit(_ pick: DashPick?, _ item: DashItem) -> Bool {
        guard let pick else {
            return true
        }

        switch pick.kind {
        case .column: return item.column == pick.column
        case .item: return item.key == pick.item
        case .deck: return item.deck == pick.deck
        }
    }

    /// Whether a division stays in its colour: when any item it stands for is lit.
    public static func lit(_ pick: DashPick?, _ column: DashColumn, _ block: BarBlock) -> Bool {
        let items = column.items
        guard let at = block.item else { return false }
        return lit(pick, items[at])
    }

    /// How many items of a column stay lit.
    public static func litCount(_ pick: DashPick?, _ column: DashColumn) -> Int {
        column.items.filter { lit(pick, $0) }.count
    }

    /// The number over a column: all of it, or «lit / all» while a selection dims some of it. A
    /// day that has not come has none.
    public static func countText(_ pick: DashPick?, _ column: DashColumn) -> String {
        if column.ahead {
            return ""
        }

        let lit = litCount(pick, column)
        return pick == nil || column.count == 0 || lit == column.count ? "\(column.count)" : "\(lit) / \(column.count)"
    }

    /// What a click on a division selects: its item, or its deck when the division stands for many
    /// items of one deck (D-551).
    public static func ofBlock(_ column: DashColumn, _ block: BarBlock) -> DashPick {
        block.item.map { .ofItem(column.items[$0].key) } ?? .ofDeck(block.group ?? "")
    }

    /// What Enter opens: the selected card or release, nothing else.
    public static func openable(_ pick: DashPick?) -> PlanKey? {
        pick?.kind == .item ? pick?.item : nil
    }

    /// The pairs of the keys line: V spend (D-595), Tab scale, ← back, → forward (closed on the
    /// week or month that goes now), Enter open while a card or release is selected, Esc clear while
    /// anything is, Cmd+Shift+K search. A selected card or release puts Cmd+Enter to session first.
    /// The line says only what can be done now, as on the Plan and a deck (D-572, D-609).
    public static func keys(_ board: DashBoard, _ pick: DashPick? = nil, session: Bool? = nil) -> [KeyPair] {
        KeyPairs.sessionFirst(session)
            + [
                KeyPair(InputMap.key(.spendView), Strings.keysSpend),
                KeyPair(InputMap.key(.switchView), Strings.planKeyScale),
                KeyPair(InputMap.key(.earlier), Strings.dashKeyBack),
                KeyPair(InputMap.key(.later), Strings.dashKeyForward, tone: board.canGoForward ? .normal : .closed),
            ]
            + (openable(pick) != nil ? [KeyPair(InputMap.key(.open), Strings.planKeyOpen)] : [])
            + (pick != nil ? [KeyPair(InputMap.key(.back), Strings.planKeyClear)] : [])
            + [KeyPairs.search]
    }

    /// The keys line of Spend (D-595): V back to the done work, Tab the window, Esc to the done
    /// work, Cmd+Shift+K search.
    public static func spendKeys() -> [KeyPair] {
        [
            KeyPair(InputMap.key(.spendView), Strings.keysDoneView),
            KeyPair(InputMap.key(.switchView), Strings.keysWindow),
            KeyPair(InputMap.key(.back), Strings.keysBackToDone),
            KeyPairs.search,
        ]
    }

    /// The least room the columns keep beside the panel: in a narrower window a selection gives the
    /// panel the whole stage, and Esc brings the columns back (release Cyberlution).
    public static let leastStage: Double = 228

    /// Whether the panel takes the whole stage: something is selected and the room left of the
    /// panel is under leastStage. The room is the stage less the width the panel asks for, its saved
    /// width or the default, before it is kept to a share of the stage (PaneWidths), as in the mockup.
    public static func panelOnly(_ selected: Bool, stage: Double, saved: Double?) -> Bool {
        selected && stage - (saved ?? PaneWidths.defaultWidth(.dashboard)) < leastStage
    }
}
