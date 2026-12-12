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

/// A card of the deck screen (D-554): its sign (# blocked, [x] done, [ ] open), its checklist and
/// group, the release of the group it stands in, nil for the cards without a release. The twin of
/// DeckCard in OfficeBoard.cs.
public struct DeckCard: Sendable, Equatable {
    public let card: OfficeCard
    public let sign: StateSign
    public let ticked: Int
    public let total: Int
    public let group: Int?

    /// «2/5» of the checklist on the right; a done card and a card without a checklist show none.
    public var meta: String? { sign == .done || total == 0 ? nil : "\(ticked)/\(total)" }
}

/// The cards of one release or goal in one column, or of none; meta is «13/28» of its criteria.
public struct DeckGroup: Sendable, Equatable {
    public let release: OfficeRelease?
    public let cards: [DeckCard]

    public var meta: String? {
        guard let release else {
            return nil
        }

        return "\(release.criteria.filter(\.done).count)/\(release.criteria.count)"
    }
}

/// A shipped release folded into one line at the end of Done, with the count of its done cards.
public struct DeckShipped: Sendable, Equatable {
    public let release: OfficeRelease
    public let cards: Int
}

/// One status column of a deck: its groups, and in Done the shipped releases folded.
public struct DeckColumn: Sendable, Equatable {
    public let status: CardStatus
    public let groups: [DeckGroup]
    public let shipped: [DeckShipped]

    public var cards: [DeckCard] { groups.flatMap(\.cards) }

    /// The cards the column shows: the folded ones of shipped releases are not counted.
    public var count: Int { groups.map(\.cards.count).reduce(0, +) }

    /// The card after this one in its group, nil for the last or for a card of another column: a
    /// card let go there stays where it was.
    public func nextInGroup(_ card: DeckCard) -> Int? {
        let cards = self.cards
        guard let at = cards.firstIndex(where: { $0.card.number == card.card.number }) else {
            return nil
        }

        return cards[(at + 1)...].first { $0.group == card.group }?.card.number
    }
}

/// The deck screen (D-554): three status columns, the cards of the deck by status, the releases or
/// goals not shipped in roadmap order and the shipped ones from the newest. The twin of DeckBoard in
/// OfficeBoard.cs.
public struct DeckBoard: Sendable, Equatable {
    public let deck: OfficeDeck
    public let columns: [DeckColumn]
    public let backlog: Int
    public let todo: Int
    public let done: Int
    public let releases: [OfficeRelease]
    public let shipped: [OfficeRelease]

    public var area: Bool { deck.kind == .area }

    public var total: Int { backlog + todo + done }

    public func find(_ card: Int) -> DeckCard? {
        columns.flatMap(\.cards).first { $0.card.number == card }
    }
}

/// The deck screen (D-477): three columns of statuses, and inside each column the cards grouped by
/// releases and goals in the order of the roadmap, then the cards without a release, then the
/// shipped releases from the newest. A group with no cards in the column is not shown.
public enum OfficeBoard {
    public static let statuses: [CardStatus] = [.backlog, .todo, .done]

    /// The deck screen of D-554: the groups of groups(…) in each column, but in Done the cards of a
    /// shipped release fold into one line per release. Nil when the deck is not in this Office.
    /// Cases: spec/cases/office-decks.
    public static func board(_ office: OfficeData, _ deck: String, _ today: DateOnly) -> DeckBoard? {
        guard let found = office.findDeck(deck) else {
            return nil
        }

        let shipped = office.releases
            .filter { $0.shipped && $0.deck == found.code }
            .stableSorted { ($0.shippedAt!, $0.number) > ($1.shippedAt!, $1.number) }
        let columns = statuses.map { column(office, found.code, $0, shipped, today) }
        func count(_ status: CardStatus) -> Int { OfficeCards.column(office, found.code, status).count }
        return DeckBoard(
            deck: found,
            columns: columns,
            backlog: count(.backlog),
            todo: count(.todo),
            done: count(.done),
            releases: OfficeReleases.roadmap(office, found.code, today),
            shipped: shipped)
    }

    /// The card a dragged one lands above: the first card of its own group at or after the card it
    /// was let go before. Nil is the end of its group (drop finds it).
    public static func before(_ column: DeckColumn, _ moved: DeckCard, _ letGoBefore: Int?) -> Int? {
        let cards = column.cards
        guard let letGoBefore, let from = cards.firstIndex(where: { $0.card.number == letGoBefore }) else {
            return nil
        }

        return cards[from...].first { $0.group == moved.group && $0.card.number != moved.card.number }?.card.number
    }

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

    private static func column(
        _ office: OfficeData, _ deck: String, _ status: CardStatus, _ shipped: [OfficeRelease], _ today: DateOnly
    ) -> DeckColumn {
        let fold = status == .done
        let groups = self.groups(office, deck, status, today)
            .filter { !fold || $0.release?.shipped != true }
            .map { group in DeckGroup(release: group.release, cards: group.cards.map { card(office, $0, group.release?.number) }) }
        let folded = fold
            ? shipped.map { release in
                DeckShipped(
                    release: release,
                    cards: office.cards.filter { $0.deck == deck && $0.status == .done && groupOf(office, $0) == release.number }.count)
            }
            : []
        return DeckColumn(status: status, groups: groups, shipped: folded)
    }

    private static func card(_ office: OfficeData, _ card: OfficeCard, _ group: Int?) -> DeckCard {
        let checklist = Checklist.items(card.description)
        return DeckCard(
            card: card,
            sign: StateSigns.ofWork(done: card.status == .done, blocked: isBlocked(office, card.number)),
            ticked: checklist.filter(\.done).count,
            total: checklist.count,
            group: group)
    }
}
