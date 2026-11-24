import Foundation

/// One element of a column of Focus or the Roadmap as a drag sees it: a row with the number of its
/// card or release, or a line between rows, such as the name of a group, with id nil. The top and
/// the height are in the space of the list of the column, so a list that scrolls keeps them right.
public struct ColumnItem: Sendable, Equatable {
    public let id: Int?
    public let top: Double
    public let height: Double

    public init(id: Int?, top: Double, height: Double) {
        self.id = id
        self.top = top
        self.height = height
    }
}

/// Where a dragged row would land: the column, the row it would stand before (nil for the end of
/// the column) and the top of the gap in the list of that column.
public struct ColumnAim: Sendable, Equatable {
    public let column: Int
    public let before: Int?
    public let gap: Double

    public init(column: Int, before: Int?, gap: Double) {
        self.column = column
        self.before = before
        self.gap = gap
    }
}

/// The arithmetic of dragging a row between the columns of Focus and the Roadmap and within one,
/// the part of ColumnDrag.cs that decides. The places of all elements are taken when the drag
/// starts. The rows of the column it left close up behind it; in the column under the pointer the
/// elements slide apart where it would land.
public struct ColumnDrag: Sendable, Equatable {
    /// The columns as they stood when the row lifted off.
    public let columns: [[ColumnItem]]

    /// The column and the place in it of the dragged row, and its number.
    public let from: Int
    public let index: Int
    public let id: Int

    /// The height of the dragged row, the room the gap takes.
    public var height: Double { columns[from][index].height }

    /// The drag of the row with this number, or nil when it is not in any column.
    public static func of(_ columns: [[ColumnItem]], id: Int) -> ColumnDrag? {
        for (column, items) in columns.enumerated() {
            if let index = items.firstIndex(where: { $0.id == id }) {
                return ColumnDrag(columns: columns, from: column, index: index, id: id)
            }
        }
        return nil
    }

    /// Where the row would land with the middle of its copy at this height over a column: past
    /// every row whose middle is above it, counted with the dragged row out of its column. A line
    /// between rows is never a place of its own.
    public func aim(_ column: Int, middle: Double) -> ColumnAim? {
        guard columns.indices.contains(column) else {
            return nil
        }

        var end: Double?
        for (at, item) in columns[column].enumerated() where !(column == from && at == index) {
            let top = closed(column, at)
            guard let id = item.id else { continue }
            if middle < top + item.height / 2 {
                return ColumnAim(column: column, before: id, gap: top)
            }
            end = top + item.height
        }

        return ColumnAim(column: column, before: nil, gap: end ?? 0)
    }

    /// How far an element moves from where it stood: up by the height of the dragged row when it
    /// stood under it in its column, down again when it stands at or under the gap. The dragged
    /// row itself does not move: the copy stands for it.
    public func shift(_ column: Int, _ at: Int, aim: ColumnAim?) -> Double {
        guard columns.indices.contains(column), columns[column].indices.contains(at),
              !(column == from && at == index) else {
            return 0
        }

        let top = closed(column, at)
        let opened = aim.map { $0.column == column && top >= $0.gap } == true ? height : 0
        return top - columns[column][at].top + opened
    }

    /// The top of an element with the dragged row taken out of its column.
    private func closed(_ column: Int, _ at: Int) -> Double {
        columns[column][at].top - (column == from && at > index ? height : 0)
    }
}
