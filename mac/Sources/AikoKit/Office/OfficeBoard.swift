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

/// One column of a deck, one horizon of the row: its groups, and in Done the shipped releases folded.
public struct DeckColumn: Sendable, Equatable {
    public let when: Horizon
    public let groups: [DeckGroup]
    public let shipped: [DeckShipped]

    public var cards: [DeckCard] { groups.flatMap(\.cards) }

    /// The bar over the column (AIKO-762): one division per card shown, lit when done; the cards of
    /// one release stand together, a little apart from the next release.
    public var bar: [BarBlock] {
        StepBars.layout(groups.flatMap { group in group.cards.map { BarItem(group.release.map { String($0.number) } ?? "", $0.card.done ? 1 : 0) } })
    }

    /// The cards the column shows: the folded ones of shipped releases are not counted.
    public var count: Int { groups.map(\.cards.count).reduce(0, +) }

    /// The cards of the column with the folded ones of shipped releases: the number of its head, the
    /// same as the register of decks counts.
    public var total: Int { count + shipped.map(\.cards).reduce(0, +) }

    /// The cards of the column that are done: in Today, the ones done today.
    public var done: Int { cards.filter(\.card.done).count }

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

/// The deck screen (D-588): five columns of the row, the releases or goals not shipped in roadmap
/// order and the shipped ones from the newest. The twin of DeckBoard in OfficeBoard.cs.
public struct DeckBoard: Sendable, Equatable {
    public let deck: OfficeDeck
    public let columns: [DeckColumn]
    public let total: Int
    public let releases: [OfficeRelease]
    public let shipped: [OfficeRelease]

    public var area: Bool { deck.kind == .area }

    public func find(_ card: Int) -> DeckCard? {
        columns.flatMap(\.cards).first { $0.card.number == card }
    }
}

/// The deck screen (D-588): a column for each horizon of the row, and inside each column the cards
/// grouped by releases and goals in the order of the roadmap, then the cards without a release,
/// then the shipped releases from the newest (D-477, D-554). A group with no cards in the column is
/// not shown.
public enum OfficeBoard {
    public static let row = Horizon.allCases

    /// The deck screen: the groups of groups(…) in each column, but in Done the cards of a shipped
    /// release fold into one line per release. Today holds the cards done today with their tick;
    /// Done the others, the newest first. Nil when the deck is not in this Office.
    /// Cases: spec/cases/office-decks.
    public static func board(_ office: OfficeData, _ deck: String, _ today: DateOnly, _ sessions: SessionSigns = [:]) -> DeckBoard? {
        guard let found = office.findDeck(deck) else {
            return nil
        }

        let shipped = office.releases
            .filter { $0.shipped && $0.deck == found.code }
            .stableSorted { ($0.shippedAt!, $0.number) > ($1.shippedAt!, $1.number) }
        let columns = row.map { column(office, found.code, $0, shipped, today, sessions) }
        return DeckBoard(
            deck: found,
            columns: columns,
            total: office.cards.filter { $0.deck == found.code }.count,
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

    /// The cards of one deck in one column of the row, in their order. Done shows the newest first,
    /// without the cards done today: they stand in Today.
    public static func cards(_ office: OfficeData, _ deck: String?, _ when: Horizon) -> [OfficeCard] {
        guard when == .done else {
            return OfficeDay.list(office, when).filter { $0.deck == deck }
        }

        return office.cards
            .filter { $0.deck == deck && $0.done && !OfficeDay.doneOn($0, office.day) }
            .stableSorted { ($0.doneAt ?? .minimum, $0.number) > ($1.doneAt ?? .minimum, $1.number) }
    }

    public static func groups(_ office: OfficeData, _ deck: String, _ when: Horizon, _ today: DateOnly) -> [BoardGroup] {
        let code = office.findDeck(deck)?.code ?? deck
        let column = cards(office, code, when)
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
    /// which is not always the end of the column. Done keeps the checklist rule of move (D-480).
    public static func drop(
        _ office: OfficeData, _ number: Int, _ when: Horizon, _ before: Int?, _ now: OfficeMoment
    ) -> OfficeResult {
        guard let card = office.findCard(number) else {
            return .refused(office, .notFound)
        }

        if before != nil || when == .done {
            return OfficeCards.move(office, number, when, now, before: before)
        }

        let key = groupOf(office, card)
        let column = cards(office, card.deck, when).filter { $0.number != number && !$0.done }
        if let last = column.lastIndex(where: { groupOf(office, $0) == key }), last + 1 < column.count {
            return OfficeCards.move(office, number, when, now, before: column[last + 1].number)
        }

        if when != card.when {
            return OfficeCards.move(office, number, when, now)
        }

        // The end of its own column: move keeps the place of a card that stays in its horizon.
        return OfficeCards.replace(office, card.with { $0.order = OfficeDay.end(office, when) })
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
        _ office: OfficeData, _ deck: String, _ when: Horizon, _ shipped: [OfficeRelease], _ today: DateOnly, _ sessions: SessionSigns
    ) -> DeckColumn {
        let fold = when == .done
        let groups = self.groups(office, deck, when, today)
            .filter { !fold || $0.release?.shipped != true }
            .map { group in
                DeckGroup(release: group.release, cards: group.cards.map { card(office, $0, group.release?.number, sessions) })
            }
        let folded = fold
            ? shipped.map { release in
                DeckShipped(
                    release: release,
                    cards: office.cards.filter { $0.deck == deck && $0.done && groupOf(office, $0) == release.number }.count)
            }
            : []
        return DeckColumn(when: when, groups: groups, shipped: folded)
    }

    private static func card(_ office: OfficeData, _ card: OfficeCard, _ group: Int?, _ sessions: SessionSigns) -> DeckCard {
        let checklist = Checklist.items(card.description)
        let session = OfficeSessions.signOf(office, .card, card.number, sessions)
        return DeckCard(
            card: card,
            sign: StateSigns.ofWork(done: card.done, blocked: isBlocked(office, card.number), session: session),
            ticked: checklist.filter(\.done).count,
            total: checklist.count,
            group: group)
    }
}
