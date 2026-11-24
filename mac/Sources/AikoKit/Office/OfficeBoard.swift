import Foundation

/// One group of a column of the deck screen: the cards of one release or goal, or of none.
public struct BoardGroup: Sendable, Equatable {
    public let release: OfficeRelease?
    public let cards: [OfficeCard]

    public init(_ release: OfficeRelease?, _ cards: [OfficeCard]) {
        self.release = release
        self.cards = cards
    }
}

/// The deck screen (D-477): three columns of statuses, and inside each column the cards grouped by
/// releases and goals in the order of the roadmap, then the cards without a release, then the
/// shipped releases from the newest. A group with no cards in the column is not shown.
public enum OfficeBoard {
    public static func groups(_ office: OfficeData, _ deck: String, _ status: CardStatus, _ today: DateOnly) -> [BoardGroup] {
        let code = office.findDeck(deck)?.code ?? deck
        let column = OfficeCards.column(office, code, status)
        let shipped = office.releases
            .filter { $0.shipped && $0.deck == code }
            .stableSorted { ($0.shippedAt!, $0.number) > ($1.shippedAt!, $1.number) }

        var groups: [BoardGroup] = []
        for release in OfficeReleases.roadmap(office, code, today) {
            add(&groups, release, column.filter { groupOf(office, $0) == release.number })
        }

        // A card whose release is gone or belongs to another deck stands with the cards without one.
        add(&groups, nil, column.filter { groupOf(office, $0) == nil })
        for release in shipped {
            add(&groups, release, column.filter { groupOf(office, $0) == release.number })
        }

        return groups
    }

    /// A card let go in a column of the deck screen. It stays in its group (its release), so it
    /// lands above the card before of its group, or at the end of its group when before is nil,
    /// which is not always the end of the column. Done keeps the checklist rule of place (D-480).
    /// Only the window drags, so the owner acts.
    public static func drop(
        _ office: OfficeData, _ number: Int, _ status: CardStatus, _ before: Int?, _ now: OfficeMoment
    ) -> OfficeResult {
        guard let card = office.findCard(number) else {
            return .refused(office, .notFound)
        }

        if before != nil {
            return OfficeCards.place(office, number, status, now, before: before, actor: .owner)
        }

        let key = groupOf(office, card)
        let column = OfficeCards.column(office, card.deck, status).filter { $0.number != number }
        if let last = column.lastIndex(where: { groupOf(office, $0) == key }), last + 1 < column.count {
            return OfficeCards.place(office, number, status, now, before: column[last + 1].number, actor: .owner)
        }

        if status != card.status {
            return OfficeCards.place(office, number, status, now, actor: .owner)
        }

        // The end of its own column: place keeps the place of a card that stays in its column.
        return OfficeCards.replace(office, card.with { $0.position = OfficeCards.endOf(office, card.deck, status) })
    }

    /// The group a card stands in: its release when the release is of its deck, else none.
    public static func groupOf(_ office: OfficeData, _ card: OfficeCard) -> Int? {
        guard let number = card.release, let release = office.findRelease(number), release.deck == card.deck else {
            return nil
        }

        return number
    }

    /// The card waits for a blocker that is not done.
    public static func isBlocked(_ office: OfficeData, _ number: Int) -> Bool {
        !OfficeCards.blockersOf(office, number).isEmpty
    }

    private static func add(_ groups: inout [BoardGroup], _ release: OfficeRelease?, _ cards: [OfficeCard]) {
        if !cards.isEmpty {
            groups.append(BoardGroup(release, cards))
        }
    }
}
