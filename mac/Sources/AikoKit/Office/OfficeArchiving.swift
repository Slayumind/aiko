import Foundation

/// The archived cards of one month. Month is its first day; a card without a date of archiving
/// falls into DateOnly.minValue.
public struct ArchiveMonth: Sendable, Equatable {
    public let month: DateOnly
    public let cards: [OfficeCard]

    public init(_ month: DateOnly, _ cards: [OfficeCard]) {
        self.month = month
        self.cards = cards
    }
}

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
            archived.append(card.with {
                $0.archivedAt = now
                $0.focus = nil
            })
            office = OfficeCards.without(office, number)
        }

        return OfficeBookResult(OfficeBook(office, book.archive.with { $0.cards += archived }))
    }

    /// Brings a card back to the column of its deck it stood in before the archive (D-555). A done
    /// card with open checklist items is not done, so it comes back to To do (D-480). A deck or a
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
        let status: CardStatus = card.status == .done && Checklist.open(card.description) > 0 ? .todo : card.status
        let back = card.with {
            $0.archivedAt = nil
            $0.deck = deck
            $0.release = release
            $0.status = status
            $0.doneAt = status == .done ? card.doneAt ?? card.archivedAt : nil
            $0.position = OfficeCards.endOf(office, deck, status)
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

    /// The archive as the window lists it: newest first, found by the title of the card or of its
    /// release as the person types (D-485). A deck code keeps only the cards of that deck.
    public static func search(
        _ archive: OfficeArchive, _ query: String?, _ releaseName: (Int) -> String?, deck: String? = nil
    ) -> [OfficeCard] {
        let text = query?.trimmedText ?? ""
        return archive.cards
            .filter { card in deck == nil || (card.deck.map { $0.sameIgnoringCase(deck!) } ?? false) }
            .filter { card in
                text.isEmpty
                    || contains(card.title, text)
                    || (card.release.flatMap(releaseName).map { contains($0, text) } ?? false)
            }
            .stableSorted { left, right in
                // Newest first; a card without a date of archiving comes last, as null does on Windows.
                if left.archivedAt != right.archivedAt {
                    return (left.archivedAt?.ticks ?? Int64.min) > (right.archivedAt?.ticks ?? Int64.min)
                }
                return left.number > right.number
            }
    }

    /// The listed cards cut into months, in the order they come (D-485). The month is the one of
    /// the clock the card was archived by: a card archived late on the 31st stays in its month.
    public static func months(_ cards: [OfficeCard]) -> [ArchiveMonth] {
        guard !cards.isEmpty else {
            return []
        }

        var months: [ArchiveMonth] = []
        var start = 0
        for index in 1...cards.count {
            if index == cards.count || monthOf(cards[index]) != monthOf(cards[start]) {
                months.append(ArchiveMonth(monthOf(cards[start]), Array(cards[start..<index])))
                start = index
            }
        }

        return months
    }

    private static func monthOf(_ card: OfficeCard) -> DateOnly {
        guard let at = card.archivedAt else {
            return .minValue
        }

        return DateOnly(at.day.year, at.day.month, 1)
    }

    /// StringComparison.CurrentCultureIgnoreCase.
    private static func contains(_ text: String, _ part: String) -> Bool {
        text.range(of: part, options: [.caseInsensitive], locale: .current) != nil
    }
}
