import Foundation

/// One row of a column of the deck screen: the "+" row of the backlog, the name of a release, a
/// goal or of no release with the number of its cards in the column, or a card. The twin of
/// BoardRow in BoardList.cs, without the drawing.
public struct BoardRow: Sendable, Equatable, Identifiable {
    public enum Kind: Sendable, Equatable {
        case add
        case group
        case card
    }

    public let kind: Kind

    /// The release or goal of the group the row stands in; nil for the cards without one.
    public let group: Int?

    /// The release of a group row, nil for the group of cards without one.
    public let release: OfficeRelease?

    public let card: OfficeCard?

    /// The number of cards of a group row in this column.
    public let count: Int

    /// Stable over a reload, so a list keeps its scroll and its rows.
    public var id: String {
        switch kind {
        case .add: return "add"
        case .group: return "group:\(group.map(String.init) ?? "none")"
        case .card: return "card:\(card?.number ?? 0)"
        }
    }

    public static let add = BoardRow(kind: .add, group: nil, release: nil, card: nil, count: 0)

    public static func group(_ group: BoardGroup) -> BoardRow {
        BoardRow(kind: .group, group: group.release?.number, release: group.release, card: nil, count: group.cards.count)
    }

    public static func card(_ card: OfficeCard, in group: Int?) -> BoardRow {
        BoardRow(kind: .card, group: group, release: nil, card: card, count: 0)
    }
}

extension OfficeBoard {
    /// The rows of one column: the "+" row first in the backlog of a deck that is there, then each
    /// group of OfficeBoard.groups with its cards under it.
    public static func rows(_ office: OfficeData, _ deck: String, _ status: CardStatus, _ today: DateOnly) -> [BoardRow] {
        guard office.findDeck(deck) != nil else {
            return []
        }

        var rows = status == .backlog ? [BoardRow.add] : []
        for group in groups(office, deck, status, today) {
            rows.append(.group(group))
            rows += group.cards.map { .card($0, in: group.release?.number) }
        }

        return rows
    }
}

/// Where a row of a column stands while nothing moves: its top in the space of the columns and its
/// height. A list builds only the rows on screen (D-487), so only those have a span.
public struct BoardSpan: Sendable, Equatable {
    public let top: Double
    public let height: Double

    public init(top: Double, height: Double) {
        self.top = top
        self.height = height
    }
}

/// One column of the deck screen as a drag sees it: its rows, the spans of the rows on screen by
/// their place in the column, and the top and bottom of its list.
public struct BoardColumn: Sendable, Equatable {
    public let status: CardStatus
    public let rows: [BoardRow]
    public let spans: [Int: BoardSpan]
    public let listTop: Double
    public let listBottom: Double

    public init(status: CardStatus, rows: [BoardRow], spans: [Int: BoardSpan], listTop: Double, listBottom: Double) {
        self.status = status
        self.rows = rows
        self.spans = spans
        self.listTop = listTop
        self.listBottom = listBottom
    }
}

/// Where a dragged card would land: the column, the card of its group it would stand before (nil
/// for the end of its group), and the place in the column where the gap opens (nil when its group
/// is not in that column).
public struct BoardAim: Sendable, Equatable {
    public let to: CardStatus
    public let before: Int?
    public let gap: Int?

    public init(to: CardStatus, before: Int?, gap: Int?) {
        self.to = to
        self.before = before
        self.gap = gap
    }
}

/// The arithmetic of dragging a card on the deck screen (D-468), the part of OfficeDeckView.Drag.cs
/// that decides. The card stays in its group, its release: the group it belongs to is the one it
/// lands in. The rows of its column close up behind it; where it would land, the rows slide apart.
///
/// A row is known by its place in its column, not by an object: the rows are values, so the row
/// pressed and the row in the list cannot be two different things (the Windows smoke test of
/// 2026-11-24 found such a pair).
public struct BoardDrag: Sendable, Equatable {
    /// The column and the place in it of the dragged card.
    public let from: CardStatus
    public let index: Int
    public let card: Int
    public let group: Int?

    /// The height of the dragged row, the room the gap takes.
    public let height: Double

    public init(from: CardStatus, index: Int, card: Int, group: Int?, height: Double) {
        self.from = from
        self.index = index
        self.card = card
        self.group = group
        self.height = height
    }

    /// The drag of the card at this place of a column, or nil when no card stands there.
    public static func of(_ column: BoardColumn, index: Int) -> BoardDrag? {
        guard column.rows.indices.contains(index), let card = column.rows[index].card,
              let span = column.spans[index] else {
            return nil
        }

        return BoardDrag(from: column.status, index: index, card: card.number, group: column.rows[index].group, height: span.height)
    }

    /// Where the card would land with the middle of its copy at this height over this column. As
    /// on Windows, the place is past every card of its group whose middle is above, counted where
    /// the cards stand with the dragged one out of its column and no gap open. So the gap under the
    /// pointer does not move the place.
    public func aim(_ column: BoardColumn, middle: Double) -> BoardAim {
        let group = column.rows.compactMap { row -> Int? in
            row.kind == .card && row.group == self.group && row.card?.number != card ? row.card?.number : nil
        }

        var passed = -1
        var first = -1
        for (at, span) in column.spans {
            guard let number = column.rows[at].card?.number, column.rows[at].kind == .card,
                  let place = group.firstIndex(of: number) else { continue }
            first = first < 0 ? place : min(first, place)
            if middle > span.top + closed(column.status, at) + span.height / 2 {
                passed = max(passed, place)
            }
        }

        // No card of the group on screen above the middle: the place is before the first one on
        // screen, which is the first of the group when the list is not scrolled past it.
        let place = passed >= 0 ? passed + 1 : max(first, 0)
        let before = place < group.count ? group[place] : nil
        return BoardAim(to: column.status, before: before, gap: gap(in: column.rows, before: before))
    }

    /// How far the row at this place of a column moves: up by the height of the dragged card when
    /// it stood under it, down again when it stands at or under the gap. Nothing moves while the
    /// pointer is over no column. The dragged card itself does not move: the copy stands for it.
    public func shift(_ status: CardStatus, _ at: Int, aim: BoardAim?) -> Double {
        guard let aim, !(status == from && at == index) else {
            return 0
        }

        let opened = status == aim.to && aim.gap.map { at >= $0 } == true ? height : 0
        return closed(status, at) + opened
    }

    /// The top of the gap in the column it opens in, from a row next to it that is on screen and
    /// where that row goes; nil when neither is on screen or the gap is out of the list.
    public func gapTop(_ column: BoardColumn, aim: BoardAim) -> Double? {
        guard let gap = aim.gap, aim.to == column.status else {
            return nil
        }

        var top: Double?
        for (at, span) in column.spans where !(column.status == from && at == index) {
            let moved = span.top + shift(column.status, at, aim: aim)
            if at == gap {
                top = moved - height
                break
            }

            if at == gap - 1 {
                top = moved + span.height
            }
        }

        guard let found = top, found >= column.listTop, found + height <= column.listBottom else {
            return nil
        }

        return found
    }

    /// Whether letting go here changes anything: another column, or another card after it in its
    /// group.
    public func changes(_ aim: BoardAim, _ column: BoardColumn) -> Bool {
        aim.to != from || aim.before != nextInGroup(column)
    }

    /// How far a row stands up because the dragged card left its column.
    private func closed(_ status: CardStatus, _ at: Int) -> Double {
        status == from && at > index ? -height : 0
    }

    /// The place in a column the dragged card takes: the place of the card it stands before, or the
    /// one after the last card of its group, or under the name of its group.
    private func gap(in rows: [BoardRow], before: Int?) -> Int? {
        if let before {
            return rows.firstIndex { $0.card?.number == before }
        }

        if let last = rows.lastIndex(where: { $0.kind == .card && $0.group == group && $0.card?.number != card }) {
            return last + 1
        }

        return rows.firstIndex { $0.kind == .group && $0.group == group }.map { $0 + 1 }
    }

    /// The card that follows the dragged one in its group of its own column, or nil for the last.
    private func nextInGroup(_ column: BoardColumn) -> Int? {
        let cards = column.rows.filter { $0.kind == .card && $0.group == group }.compactMap { $0.card?.number }
        guard let at = cards.firstIndex(of: card), at + 1 < cards.count else {
            return nil
        }

        return cards[at + 1]
    }
}
