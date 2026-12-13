import Foundation

/// The two windows of the dashboard (D-550, D-615): cards closed by day over a week from Monday to
/// Sunday, releases shipped by month over 90 days.
public enum DashScale: String, Sendable, CaseIterable {
    case week = "Week"
    case quarter = "Quarter"
}

/// The Office of one environment as the dashboard sees it: done cards live in the Office and in
/// its archive.
public struct DashOffice: Sendable, Equatable {
    public let environment: String
    public let office: OfficeData
    public let archive: OfficeArchive

    public init(_ environment: String, _ office: OfficeData, _ archive: OfficeArchive) {
        self.environment = environment
        self.office = office
        self.archive = archive
    }
}

/// One thing done: a card closed on a day, or a release shipped in a month. deck is the deck code,
/// empty for a card without a deck («Другое»). release is the release of a card, nil for a
/// release. changed is what a card changed for the person, as the one who closed it said
/// (AIKO-626); nil for a release and for a card done without one. The twin of DashItem in
/// OfficeDashboard.cs.
public struct DashItem: Sendable, Equatable {
    public let key: PlanKey
    public let deck: String
    public let column: Int
    public let title: String
    public let at: OfficeMoment
    public let release: PlanKey?
    public let changed: String?

    public init(
        _ key: PlanKey, _ deck: String, _ column: Int, _ title: String, _ at: OfficeMoment, _ release: PlanKey?, changed: String? = nil
    ) {
        self.changed = changed
        self.key = key
        self.deck = deck
        self.column = column
        self.title = title
        self.at = at
        self.release = release
    }
}

/// The items of one deck in one column.
public struct DashGroup: Sendable, Equatable {
    public let deck: String
    public let items: [DashItem]

    public init(_ deck: String, _ items: [DashItem]) {
        self.deck = deck
        self.items = items
    }
}

/// One column: a day, or the first day of a month. now is today or this month, ahead a day
/// that has not come yet. The groups stand in the deck order of the window, the biggest
/// first; the bar holds a division per item, one per deck past 24 (D-551). The items of a bar
/// block are places in items.
public struct DashColumn: Sendable, Equatable {
    public let index: Int
    public let day: DateOnly
    public let now: Bool
    public let ahead: Bool
    public let groups: [DashGroup]
    public let bar: [BarBlock]

    public init(index: Int, day: DateOnly, now: Bool, ahead: Bool, groups: [DashGroup], bar: [BarBlock]) {
        self.index = index
        self.day = day
        self.now = now
        self.ahead = ahead
        self.groups = groups
        self.bar = bar
    }

    public var items: [DashItem] { groups.flatMap(\.items) }

    public var count: Int { groups.map(\.items.count).reduce(0, +) }
}

/// One line of the table of decks: what a deck did in the window.
public struct DashDeckLine: Sendable, Equatable {
    public let deck: String
    public let done: Int
}

/// The dashboard in one window: its columns, the deck order of the whole window, and how many weeks
/// or months it stands back from today. The twin of DashBoard in OfficeDashboard.cs.
public struct DashBoard: Sendable, Equatable {
    public let scale: DashScale
    public let back: Int
    public let columns: [DashColumn]
    public let decks: [String]

    public var items: [DashItem] { columns.flatMap(\.items) }

    public var count: Int { columns.map(\.count).reduce(0, +) }

    public var first: DateOnly { columns[0].day }

    public var last: DateOnly { columns[columns.count - 1].day }

    /// → moves the window back towards this week or month, and never past it.
    public var canGoForward: Bool { back > 0 }

    public func find(_ key: PlanKey) -> DashItem? {
        items.first { $0.key == key }
    }

    /// The table of decks in the deck order of the window, «Другое» last and always there.
    public var deckLines: [DashDeckLine] {
        let all = items
        return (decks.filter { !$0.isEmpty } + [""]).map { deck in
            DashDeckLine(deck: deck, done: all.filter { $0.deck == deck }.count)
        }
    }
}

/// The dashboard of the Office (D-550): what was done, laid by time in flat bars of deck colours.
/// The week is the one of the calendar, the same as «На неделе» of the Plan; back steps the window a
/// week or a month into the past. Items
/// are grouped by deck in one order for the whole window, the biggest first and «Другое» last; a
/// day is counted on the clock of now. Cases: spec/cases/office-dashboard. The twin of
/// OfficeDashboard.cs.
public enum OfficeDashboard {
    public static let days = 7

    public static let months = 3

    public static func board(_ offices: [DashOffice], _ scale: DashScale, _ back: Int, _ now: OfficeMoment) -> DashBoard {
        let back = max(0, back)
        let today = dayOf(now, now)
        let columnDays = (0..<(scale == .week ? days : months)).map { columnDay(scale, back, $0, today) }
        let items = offices.flatMap { scale == .week ? cardItems($0, columnDays, now) : releaseItems($0, columnDays, now) }
        let decks = deckOrder(items)
        let columns = columnDays.enumerated().map { index, day in
            column(items, decks, index, day, today, scale)
        }
        return DashBoard(scale: scale, back: back, columns: columns, decks: decks)
    }

    /// The window after a step: ← adds one, → takes one away, never past today.
    public static func roll(_ back: Int, _ step: Int) -> Int {
        max(0, back + step)
    }

    /// The words over a division of a column: the card or release it stands for and its deck, or the
    /// deck with its count when one division stands for many.
    public static func tip(_ titles: [String], _ deck: String) -> String {
        titles.count == 1 ? titles[0] + "\n" + deck : deck + " · \(titles.count)"
    }

    /// The day of a moment on the clock of now.
    public static func dayOf(_ at: OfficeMoment, _ now: OfficeMoment) -> DateOnly {
        OfficeMoment(ticks: at.ticks, offsetMinutes: now.offsetMinutes).day
    }

    /// Whether anything was ever done: an Office with nothing done says what comes here (D-602), and a
    /// week that only began does not.
    public static func started(_ offices: [DashOffice]) -> Bool {
        offices.contains { !doneCards($0).isEmpty }
    }

    /// The cards of a release in the Office and the archive, in the order of their numbers.
    public static func cardsOf(_ office: DashOffice, _ release: Int) -> [OfficeCard] {
        (office.office.cards + office.archive.cards).filter { $0.release == release }.sorted { $0.number < $1.number }
    }

    /// One deck order for the window: the deck with the most items first, a tie in the order the
    /// decks first come, the cards without a deck last.
    private static func deckOrder(_ items: [DashItem]) -> [String] {
        var order: [String] = []
        var counts: [String: Int] = [:]
        for item in items {
            if counts[item.deck] == nil { order.append(item.deck) }
            counts[item.deck, default: 0] += 1
        }

        return order.stableSorted { left, right in
            (left.isEmpty ? 1 : 0, -(counts[left] ?? 0)) < (right.isEmpty ? 1 : 0, -(counts[right] ?? 0))
        }
    }

    private static func columnDay(_ scale: DashScale, _ back: Int, _ index: Int, _ today: DateOnly) -> DateOnly {
        if scale == .week {
            return OfficeDay.weekStart(today).addingDays(index - back * days)
        }

        let months = today.year * 12 + (today.month - 1) + index - back - (Self.months - 1)
        return DateOnly(months / 12, months % 12 + 1, 1)
    }

    private static func column(_ items: [DashItem], _ decks: [String], _ index: Int, _ day: DateOnly, _ today: DateOnly, _ scale: DashScale) -> DashColumn {
        let groups = decks
            .map { deck in DashGroup(deck, items.filter { $0.column == index && $0.deck == deck }.stableSorted { $0.at < $1.at }) }
            .filter { !$0.items.isEmpty }
        let bar = StepBars.layout(groups.flatMap(\.items).map { BarItem($0.deck, 1) })
        let week = scale == .week
        return DashColumn(
            index: index,
            day: day,
            now: week ? day == today : sameMonth(day, today),
            ahead: week && day > today,
            groups: groups,
            bar: bar)
    }

    private static func doneCards(_ office: DashOffice) -> [OfficeCard] {
        (office.office.cards + office.archive.cards).filter { $0.doneAt != nil }
    }

    private static func cardItems(_ office: DashOffice, _ days: [DateOnly], _ now: OfficeMoment) -> [DashItem] {
        doneCards(office).compactMap { card in
            guard let column = days.firstIndex(of: dayOf(card.doneAt!, now)) else { return nil }
            let release = card.release.flatMap { office.office.findRelease($0) != nil ? PlanKey(office.environment, $0) : nil }
            return DashItem(PlanKey(office.environment, card.number), card.deck ?? "", column, card.title, card.doneAt!, release, changed: card.changed)
        }
    }

    private static func releaseItems(_ office: DashOffice, _ months: [DateOnly], _ now: OfficeMoment) -> [DashItem] {
        office.office.releases.compactMap { release in
            guard let shipped = release.shippedAt,
                  let column = months.firstIndex(where: { sameMonth($0, dayOf(shipped, now)) }) else { return nil }
            return DashItem(PlanKey(office.environment, release.number), release.deck, column, release.name, shipped, nil)
        }
    }

    private static func sameMonth(_ one: DateOnly, _ other: DateOnly) -> Bool {
        one.year == other.year && one.month == other.month
    }
}
