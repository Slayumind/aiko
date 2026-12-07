import Foundation

/// What can be selected on the deck screen: a card, or a release or a goal by the head of its group
/// or its line in the panel.
public enum DeckPickKind: String, Sendable {
    case card = "Card"
    case release = "Release"
}

/// One selection of the deck screen, by the number of the card or the release in its environment.
/// The twin of DeckPick in DeckSelection.cs.
public struct DeckPick: Sendable, Equatable {
    public let kind: DeckPickKind
    public let number: Int

    public init(_ kind: DeckPickKind, _ number: Int) {
        self.kind = kind
        self.number = number
    }

    public static func ofCard(_ card: Int) -> DeckPick { DeckPick(.card, card) }

    public static func ofRelease(_ release: Int) -> DeckPick { DeckPick(.release, release) }
}

/// What Esc does on the decks screens.
public enum DeckEscape: String, Sendable {
    /// Clears the selection.
    case clear = "Clear"

    /// Goes from a deck back to the register.
    case toRegister = "ToRegister"

    /// Nothing to do here: the window takes the key.
    case passOn = "PassOn"
}

/// The selection of the register and of a deck (D-554, DESIGN «Поведение»): a click selects, a
/// click on the same thing or on empty space clears it; the selected stays bright and the rest fades
/// to BarTrack. Enter opens the selected. Esc clears the selection first, then goes from a deck to
/// the register. Cases: spec/cases/office-decks. The twin of DeckSelection.cs.
public enum DeckSelection {
    /// A click on a thing: it is selected, or cleared when it was selected already.
    public static func toggle<T: Equatable>(_ current: T?, _ picked: T) -> T? {
        current == picked ? nil : picked
    }

    /// Whether the selected card or release is on the deck: a card that moved to another deck or a
    /// release deleted is no longer selected.
    public static func on(_ pick: DeckPick?, _ board: DeckBoard) -> Bool {
        guard let pick else {
            return true
        }

        switch pick.kind {
        case .card: return board.find(pick.number) != nil
        case .release: return (board.releases + board.shipped).contains { $0.number == pick.number }
        }
    }

    /// Whether a deck of the register stays bright: always without a selection.
    public static func lit(_ deck: DeckId?, _ line: DeckLine) -> Bool {
        deck == nil || line.id == deck
    }

    /// Whether a card of a deck stays bright: the selected card, or every card of the selected
    /// release.
    public static func lit(_ pick: DeckPick?, _ card: DeckCard) -> Bool {
        guard let pick else {
            return true
        }

        switch pick.kind {
        case .card: return card.card.number == pick.number
        case .release: return card.group == pick.number
        }
    }

    /// Whether the head of a group is the selected release.
    public static func selected(_ pick: DeckPick?, _ group: DeckGroup) -> Bool {
        pick?.kind == .release && group.release?.number == pick?.number
    }

    public static func escape(selected: Bool, onDeck: Bool) -> DeckEscape {
        selected ? .clear : onDeck ? .toRegister : .passOn
    }

    /// The keys line of the register: Enter open (the deck, when one is selected), N new deck, Esc
    /// clear only with a selection, / search.
    public static func registerKeys(selected: Bool) -> [KeyPair] {
        [KeyPair(InputMap.key(.open), selected ? Strings.decksKeyOpenDeck : Strings.planKeyOpen), KeyPair(InputMap.key(.new), Strings.decksKeyNewDeck)]
            + (selected ? [KeyPair(InputMap.key(.back), Strings.planKeyClear)] : [])
            + [KeyPairs.search]
    }

    /// The keys line of a deck: Enter open, N new card, R new release (new goal in an area), E edit
    /// the deck, Esc clear or back to the decks, / search.
    public static func deckKeys(selected: Bool, area: Bool = false) -> [KeyPair] {
        [
            KeyPair(InputMap.key(.open), Strings.planKeyOpen),
            KeyPair(InputMap.key(.new), Strings.deckKeyNewCard),
            KeyPair(InputMap.key(.newRelease), area ? Strings.keysNewGoal : Strings.keysNewRelease),
            KeyPair(InputMap.key(.edit), Strings.deckKeyEdit),
            KeyPair(InputMap.key(.back), selected ? Strings.planKeyClear : Strings.deckKeyBack),
            KeyPair(InputMap.key(.newSession), Strings.deckKeySession),
            KeyPairs.search,
        ]
    }
}
