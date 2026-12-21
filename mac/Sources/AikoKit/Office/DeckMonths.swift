import Foundation

/// The two scales of a deck (D-595): cards by the five horizons, or releases by the row of a release.
public enum DeckScale: Sendable {
    case day
    case month
}

/// The four columns of a deck by months: the row of a release (D-575).
public enum DeckMonth: String, Sendable, CaseIterable {
    case thisMonth = "ThisMonth"
    case nextMonth = "NextMonth"
    case later = "Later"
    case shipped = "Shipped"
}

/// One release in a deck by months: its criteria and cards, and the bar of its criteria in the
/// colour of the deck. A shipped release has no bar, only the day it shipped.
public struct DeckMonthRow: Sendable, Equatable {
    public let release: OfficeRelease
    public let ticked: Int
    public let criteria: Int
    public let cardsDone: Int
    public let cards: Int

    public var shipped: Bool { release.shipped }

    public var shippedOn: DateOnly? { release.shippedAt?.day }

    /// One division per criterion, lit when ticked; none for a shipped release or one with no
    /// criteria: an empty period has no bar (D-595).
    public var bar: [BarBlock] {
        shipped || criteria == 0 ? [] : StepBars.layout(release.criteria.map { BarItem(release.deck, $0.done ? 1 : 0) })
    }
}

/// One column of the deck by months.
public struct DeckMonthColumn: Sendable, Equatable {
    public let when: DeckMonth
    public let rows: [DeckMonthRow]

    /// The bar over the column (AIKO-762): one division per release, as bright as the share of its
    /// ticked criteria, as a month of the Plan.
    public var bar: [BarBlock] {
        StepBars.layout(rows.map { BarItem($0.release.deck, $0.criteria == 0 ? 0 : Double($0.ticked) / Double($0.criteria)) })
    }

    /// The release after this one, nil for the last or for a release of another column: a release
    /// let go before it stays where it was.
    public func next(_ release: Int) -> Int? {
        rows.drop { $0.release.number != release }.dropFirst().first?.release.number
    }
}

/// A deck by months (D-595): the releases of the deck in this month, the next one, later, and the
/// shipped ones from the newest. Rows: spec/cases/office-decks, "months". The twin of DeckMonths.cs.
public enum DeckMonths {
    public static func board(_ office: OfficeData, _ deck: String, _ today: DateOnly) -> [DeckMonthColumn] {
        DeckMonth.allCases.map { when in
            DeckMonthColumn(when: when, rows: releases(office, deck, when, today).map { row(office, $0) })
        }
    }

    /// The row of a release from its numbers in the Office.
    public static func row(_ office: OfficeData, _ release: OfficeRelease) -> DeckMonthRow {
        let (done, all) = OfficeReleases.progress(office, release.number)
        return DeckMonthRow(
            release: release, ticked: release.criteria.filter(\.done).count, criteria: release.criteria.count, cardsDone: done, cards: all)
    }

    /// The column a release stands in on the deck by months.
    public static func columnOf(_ release: OfficeRelease, _ today: DateOnly) -> DeckMonth {
        if release.shipped { return .shipped }
        switch OfficeReleases.columnOf(release, today) {
        case .thisMonth: return .thisMonth
        case .nextMonth: return .nextMonth
        case .later: return .later
        }
    }

    private static func releases(_ office: OfficeData, _ deck: String, _ when: DeckMonth, _ today: DateOnly) -> [OfficeRelease] {
        switch when {
        case .thisMonth: return OfficeReleases.column(office, .thisMonth, today, deck: deck)
        case .nextMonth: return OfficeReleases.column(office, .nextMonth, today, deck: deck)
        case .later: return OfficeReleases.column(office, .later, today, deck: deck)
        case .shipped:
            return office.releases.filter { $0.deck == deck && $0.shipped }.stableSorted { $0.shippedAt! > $1.shippedAt! }
        }
    }
}
