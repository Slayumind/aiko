import Foundation

/// The two Offices after a deck moved, and the new numbers of its cards and releases.
public struct DeckMoveResult: Sendable, Equatable {
    public let from: OfficeBook
    public let to: OfficeBook
    public let cards: [Int: Int]
    public let releases: [Int: Int]
    public let refusal: OfficeRefusal?

    public var done: Bool { refusal == nil }
}

/// A deck moves to the Office of another environment whole: its code, its cards with comments,
/// repeats and checklists, its releases with criteria and waves, and its archived cards. A number
/// is unique only inside one Office, so the cards and releases take the first free numbers there;
/// the code stays. Blockers between the cards of the deck keep their link; a link to a card that
/// stays behind is dropped on both sides. The links of sessions to the deck stay behind: a session
/// lives in its own environment. Only the owner moves a deck. Rows: spec/cases/deck-move. The twin
/// of OfficeDeckMove.cs.
public enum OfficeDeckMove {
    public static func move(_ from: OfficeBook, _ to: OfficeBook, _ code: String, _ actor: OfficeActor) -> DeckMoveResult {
        func refused(_ refusal: OfficeRefusal) -> DeckMoveResult {
            DeckMoveResult(from: from, to: to, cards: [:], releases: [:], refusal: refusal)
        }

        if actor == .agent {
            return refused(.ownerOnly)
        }

        guard let deck = from.office.findDeck(code) else {
            return refused(.notFound)
        }

        if to.office.findDeck(deck.code) != nil {
            return refused(.codeTaken)
        }

        func ours(_ owner: String?) -> Bool { owner?.sameIgnoringCase(deck.code) ?? false }

        let releases = from.office.releases.filter { ours($0.deck) }.stableSorted { $0.number < $1.number }
        let releaseNumbers = numbered(releases.map(\.number), from: to.office.firstFreeRelease)

        let cards = from.office.cards.filter { ours($0.deck) }
        // A card half way into the archive may be in both files: the Office copy is the one that moves.
        let archived = from.archive.cards.filter { card in ours(card.deck) && !cards.contains { $0.number == card.number } }
        let cardNumbers = numbered((cards + archived).map(\.number).sorted(), from: to.office.firstFreeCard)

        func renumbered(_ card: OfficeCard) -> OfficeCard {
            let release = card.release.flatMap { releaseNumbers[$0] }
            return card.with {
                $0.number = cardNumbers[card.number]!
                $0.release = release
                $0.wave = release == nil ? nil : card.wave
                $0.criterion = release == nil ? nil : card.criterion
                $0.blocks = card.blocks.compactMap { cardNumbers[$0] }
            }
        }

        // A card that stays lets go of what moved away: the cards it blocked and a release of the deck.
        func left(_ card: OfficeCard) -> OfficeCard {
            card.with {
                $0.blocks = card.blocks.filter { cardNumbers[$0] == nil }
                if let release = card.release, releaseNumbers[release] != nil {
                    $0.release = nil
                    $0.wave = nil
                    $0.criterion = nil
                }
            }
        }

        let fromOffice = from.office.with {
            $0.decks = from.office.decks.filter { !ours($0.code) }
            $0.cards = from.office.cards.filter { !ours($0.deck) }.map(left)
            $0.releases = from.office.releases.filter { !ours($0.deck) }
            $0.sessions = from.office.sessions.filter { !ours($0.deck) }
        }
        let toOffice = to.office.with {
            $0.decks = to.office.decks + [deck]
            $0.cards = to.office.cards + cards.map(renumbered)
            $0.releases = to.office.releases + releases.map { release in release.with { $0.number = releaseNumbers[release.number]! } }
            $0.nextCard = to.office.firstFreeCard + cardNumbers.count
            $0.nextRelease = to.office.firstFreeRelease + releaseNumbers.count
        }

        return DeckMoveResult(
            from: OfficeBook(fromOffice, from.archive.with { $0.cards = from.archive.cards.filter { !ours($0.deck) }.map(left) }),
            to: OfficeBook(toOffice, to.archive.with { $0.cards = to.archive.cards + archived.map(renumbered) }),
            cards: cardNumbers,
            releases: releaseNumbers,
            refusal: nil)
    }

    /// Old numbers to new ones, in their order, from the first free number on.
    private static func numbered(_ numbers: [Int], from first: Int) -> [Int: Int] {
        Dictionary(uniqueKeysWithValues: numbers.enumerated().map { ($0.element, first + $0.offset) })
    }
}
