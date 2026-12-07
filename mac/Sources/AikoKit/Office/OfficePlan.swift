import Foundation

/// The two scales of the Plan (D-549): cards by days of this week, releases and goals by months.
public enum PlanScale: String, Sendable, CaseIterable {
    case day = "Day"
    case month = "Month"
}

/// The Office of one environment as the Plan sees it, under the name of the environment.
public struct PlanOffice: Sendable, Equatable {
    public let environment: String
    public let office: OfficeData

    public init(_ environment: String, _ office: OfficeData) {
        self.environment = environment
        self.office = office
    }
}

/// A card or a release of one environment: each environment counts its own numbers.
public struct PlanKey: Sendable, Equatable, Hashable {
    public let environment: String
    public let number: Int

    public init(_ environment: String, _ number: Int) {
        self.environment = environment
        self.number = number
    }
}

/// One row of the Plan: a card in the day scale, a release or a goal in the month scale. Deck is
/// the deck code, empty for a card without a deck («Другое»). Ticked and total count the checklist
/// of a card or the criteria of a release. Release is the release of a card, or the release itself.
/// The twin of PlanRow in OfficePlan.cs.
public struct PlanRow: Sendable, Equatable {
    public let key: PlanKey
    public let deck: String
    public let column: Int
    public let order: Int
    public let title: String
    public let sign: StateSign?
    public let ticked: Int
    public let total: Int
    public let goal: Bool
    public let release: PlanKey?

    /// A card the owner marked «обязательно» for today that is not done yet (D-484).
    public var must = false

    public var done: Bool { sign == .done }
}

/// The rows of one deck in one column.
public struct PlanGroup: Sendable, Equatable {
    public let deck: String
    public let rows: [PlanRow]
}

/// One column: its groups in the deck order of the scale, how many rows it holds and how many are
/// done, the norm of the day when it has one, and its flat bar. The items of a bar block are places
/// in rows.
public struct PlanColumn: Sendable, Equatable {
    public let index: Int
    public let groups: [PlanGroup]
    public let norm: Int?
    public let bar: [BarBlock]

    public var rows: [PlanRow] { groups.flatMap(\.rows) }

    public var count: Int { groups.map(\.rows.count).reduce(0, +) }

    public var done: Int { rows.filter(\.done).count }

    /// More taken than the norm: the count is said in the colour of waiting, never refused (D-491).
    public var over: Bool { norm.map { count > $0 } ?? false }
}

/// What one environment took for today against its own norm.
public struct PlanLoad: Sendable, Equatable {
    public let environment: String
    public let taken: Int
    public let norm: Int

    public var over: Bool { taken > norm }
}

/// One line of the table of decks in the panel: the rows of a deck in the first column and in all.
public struct PlanDeckLine: Sendable, Equatable {
    public let deck: String
    public let first: Int
    public let all: Int
}

/// The Plan in one scale: three columns, the deck order of the whole scale, the norm of the day of
/// all environments and what each of them took for today. The twin of PlanBoard in OfficePlan.cs.
public struct PlanBoard: Sendable, Equatable {
    public let scale: PlanScale
    public let columns: [PlanColumn]
    public let decks: [String]
    public let norm: Int
    public let loads: [PlanLoad]

    public var rows: [PlanRow] { columns.flatMap(\.rows) }

    public func find(_ key: PlanKey) -> PlanRow? {
        rows.first { $0.key == key }
    }

    /// Today's cards against the norm of all environments: taken, done and free.
    public var taken: Int { columns[0].count }

    public var done: Int { columns[0].done }

    public var free: Int { max(0, norm - taken) }

    public var over: Bool { taken > norm }

    /// The table of decks, in the deck order of the scale, «Другое» last.
    public var deckLines: [PlanDeckLine] {
        let first = columns[0].rows
        let all = rows
        return decks.map { deck in
            PlanDeckLine(deck: deck, first: first.filter { $0.deck == deck }.count, all: all.filter { $0.deck == deck }.count)
        }
    }

    /// The month in progress: its releases, its goals and their criteria.
    public var releases: Int { columns[0].rows.filter { !$0.goal }.count }

    public var goals: Int { columns[0].rows.filter(\.goal).count }

    public var ticked: Int { columns[0].rows.map(\.ticked).reduce(0, +) }

    public var criteria: Int { columns[0].rows.map(\.total).reduce(0, +) }
}

/// The Plan (D-549): in the day scale the cards of all environments for today, tomorrow and later
/// this week; in the month scale the releases and goals for this month, the next one and later. A
/// release not shipped in its month stands in this month without a mark (D-551). Rows are grouped
/// by deck, in one order for the whole scale: the biggest deck first, «Другое» last. Over today and
/// tomorrow stands the norm of the day of all environments (D-491). Cases: spec/cases/office-plan.
/// The twin of OfficePlan.cs.
public enum OfficePlan {
    public static let days: [FocusList] = [.today, .tomorrow, .week]

    public static let months: [RoadmapColumn] = [.thisMonth, .nextMonth, .later]

    public static func board(_ offices: [PlanOffice], _ scale: PlanScale, _ today: DateOnly) -> PlanBoard {
        let rows = scale == .day ? offices.flatMap(cardRows) : offices.flatMap { releaseRows($0, today) }
        let decks = deckOrder(rows)
        let norm = offices.map(\.office.dailyNorm).reduce(0, +)
        let columns = days.indices.map { index in
            column(rows, decks, scale, index, norm: scale == .day && days[index] != .week ? norm : nil)
        }
        let loads = offices.map { PlanLoad(environment: $0.environment, taken: OfficeDay.today($0.office).taken, norm: $0.office.dailyNorm) }
        return PlanBoard(scale: scale, columns: columns, decks: decks, norm: norm, loads: loads)
    }

    /// On Sunday the week is over: «later this week» stands only while it still holds a card. It is
    /// the last column, so the numbers of the others stay as they are (D-567).
    public static func hides(_ scale: PlanScale, _ column: PlanColumn, _ today: DateOnly) -> Bool {
        scale == .day && days[column.index] == .week && today.isoWeekday == 7 && column.count == 0
    }

    /// A row dragged into a column: a card goes to that day of focus, a release to that month,
    /// above the row before or at the end. The owner moves them.
    public static func move(
        _ office: OfficeData, _ scale: PlanScale, _ number: Int, _ column: Int, _ today: DateOnly, before: Int? = nil
    ) -> OfficeResult {
        scale == .day
            ? OfficeDay.setFocus(office, number, days[column], before: before, actor: .owner)
            : OfficeReleases.plan(office, number, months[column], today, .owner, before: before)
    }

    /// The row a dragged one lands above, in the numbers of its own environment: the first row of
    /// the same environment at or after the row it was let go before. Nil is the end.
    public static func before(_ column: PlanColumn, _ moved: PlanKey, _ letGoBefore: PlanKey?) -> Int? {
        guard let letGoBefore else {
            return nil
        }

        let rows = column.rows
        guard let from = rows.firstIndex(where: { $0.key == letGoBefore }) else {
            return nil
        }

        return rows[from...].first { $0.key.environment == moved.environment && $0.key != moved }?.key.number
    }

    /// One deck order for the scale: the deck with the most rows first, a tie in the order the decks
    /// first come, the cards without a deck last.
    public static func deckOrder(_ rows: [PlanRow]) -> [String] {
        var order: [String] = []
        var counts: [String: Int] = [:]
        for row in rows {
            if counts[row.deck] == nil { order.append(row.deck) }
            counts[row.deck, default: 0] += 1
        }

        return order.stableSorted { left, right in
            (left.isEmpty ? 1 : 0, -(counts[left] ?? 0)) < (right.isEmpty ? 1 : 0, -(counts[right] ?? 0))
        }
    }

    /// The progress of a row for its division: a card is lit only when done (D-550), a release by
    /// the share of its criteria (D-551).
    public static func progress(_ row: PlanRow, _ scale: PlanScale) -> Double {
        if scale == .day {
            return row.done ? 1 : 0
        }

        return row.total == 0 ? 0 : Double(row.ticked) / Double(row.total)
    }

    /// The rows of one column grouped by deck; in a group, in their order in focus or on the
    /// roadmap, the first environment first when two orders meet.
    private static func column(_ rows: [PlanRow], _ decks: [String], _ scale: PlanScale, _ index: Int, norm: Int?) -> PlanColumn {
        let groups = decks
            .map { deck in
                PlanGroup(deck: deck, rows: rows.filter { $0.column == index && $0.deck == deck }.stableSorted { $0.order < $1.order })
            }
            .filter { !$0.rows.isEmpty }
        let items = groups.flatMap(\.rows).map { BarItem($0.deck, progress($0, scale)) }
        let free = norm.map { max(0, $0 - items.count) } ?? 0
        return PlanColumn(index: index, groups: groups, norm: norm, bar: StepBars.layout(items, free: free))
    }

    private static func cardRows(_ source: PlanOffice) -> [PlanRow] {
        let office = source.office
        return days.enumerated().flatMap { column, list in
            OfficeDay.list(office, list).map { card in
                let checklist = Checklist.items(card.description)
                let blocked = !OfficeCards.blockersOf(office, card.number).isEmpty
                let release = card.release.flatMap { office.findRelease($0) == nil ? nil : PlanKey(source.environment, $0) }
                return PlanRow(
                    key: PlanKey(source.environment, card.number),
                    deck: card.deck ?? "",
                    column: column,
                    order: card.focus?.order ?? 0,
                    title: card.title,
                    sign: StateSigns.of(done: card.status == .done, blocked: blocked),
                    ticked: checklist.filter(\.done).count,
                    total: checklist.count,
                    goal: false,
                    release: release,
                    must: card.focus?.must == true && card.status != .done)
            }
        }
    }

    private static func releaseRows(_ source: PlanOffice, _ today: DateOnly) -> [PlanRow] {
        let office = source.office
        return months.enumerated().flatMap { column, month in
            OfficeReleases.column(office, month, today).enumerated().map { order, release in
                PlanRow(
                    key: PlanKey(source.environment, release.number),
                    deck: release.deck,
                    column: column,
                    order: order,
                    title: release.name,
                    sign: nil,
                    ticked: release.criteria.filter(\.done).count,
                    total: release.criteria.count,
                    goal: office.findDeck(release.deck)?.kind == .area,
                    release: PlanKey(source.environment, release.number))
            }
        }
    }
}
