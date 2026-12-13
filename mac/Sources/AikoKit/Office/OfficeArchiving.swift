import Foundation

/// Moves between the Office and its archive. One archive for all decks of an environment (D-470);
/// archiving and deleting are the owner's word (D-469).
public enum OfficeArchiving {
    public static func archive(_ book: OfficeBook, _ numbers: [Int], _ now: OfficeMoment, _ actor: OfficeActor) -> OfficeBookResult {
        if actor == .agent {
            return OfficeBookResult(book, refusal: .ownerOnly)
        }

        if numbers.isEmpty || numbers.contains(where: { book.office.findCard($0) == nil }) {
            return OfficeBookResult(book, refusal: .notFound)
        }

        var office = book.office
        var archived: [OfficeCard] = []
        var seen: Set<Int> = []
        for number in numbers where seen.insert(number).inserted {
            guard let card = office.findCard(number) else { continue }
            archived.append(card.with { $0.archivedAt = now })
            office = OfficeCards.without(office, number)
        }

        return OfficeBookResult(OfficeBook(office, book.archive.with { $0.cards += archived }))
    }

    /// Brings a card back to the horizon it stood in before the archive (D-555), at its end. A done
    /// card with open checklist items is not done, so it comes back to Later (D-480). A deck or a
    /// release that is gone leaves the card in the inbox or without a release. A move that stopped
    /// halfway can leave the card in both files (archiveFirst): then the card of the Office stays as
    /// it is and the archive only lets its copy go, so the Office never holds one number twice.
    public static func restore(_ book: OfficeBook, _ number: Int) -> OfficeBookResult {
        guard let card = book.archive.cards.first(where: { $0.number == number }) else {
            return OfficeBookResult(book, refusal: .notFound)
        }

        let left = book.archive.with { $0.cards.removeAll { $0.number == number } }
        let office = book.office
        if office.findCard(number) != nil {
            return OfficeBookResult(OfficeBook(office, left))
        }

        let deck = office.findDeck(card.deck)?.code
        let release = card.release.flatMap { number in office.findRelease(number).flatMap { $0.deck == deck ? number : nil } }
        let when: Horizon = card.done && Checklist.open(card.description) > 0 ? .later : card.when
        let back = card.with {
            $0.archivedAt = nil
            $0.deck = deck
            $0.release = release
            $0.when = when
            $0.doneAt = when == .done ? card.doneAt ?? card.archivedAt : nil
            $0.order = OfficeDay.end(office, when)
        }

        return OfficeBookResult(OfficeBook(office.with { $0.cards.append(back) }, left))
    }

    /// Which file a change writes first when it moves cards between the two: the one that receives
    /// them. A write that stops halfway then leaves a card in both files, never in none. True when
    /// the archive gains a card, so archive.json goes first.
    public static func archiveFirst(_ before: OfficeArchive, _ after: OfficeArchive) -> Bool {
        after.cards.contains { card in !before.cards.contains { $0.number == card.number } }
    }

    /// Deletes a card from the archive for good, after the dialog in the window (D-485).
    public static func delete(_ book: OfficeBook, _ number: Int, _ actor: OfficeActor) -> OfficeBookResult {
        if actor == .agent {
            return OfficeBookResult(book, refusal: .ownerOnly)
        }

        if !book.archive.cards.contains(where: { $0.number == number }) {
            return OfficeBookResult(book, refusal: .notFound)
        }

        return OfficeBookResult(book.with { $0.archive.cards.removeAll { $0.number == number } })
    }
}
