import Foundation

/// One thing of a flat bar: the group it belongs to (a deck code, empty for «Другое») and how far
/// it is done, from 0 to 1. The twin of BarItem in StepBars.cs.
public struct BarItem: Sendable, Equatable {
    public let group: String
    public let progress: Double

    public init(_ group: String, _ progress: Double) {
        self.group = group
        self.progress = progress
    }
}

/// One division of a flat bar as drawn. Items are the places in the list of items it stands for:
/// one, or every item of its group when the column has too many. Free is a place of the norm
/// nobody took; it has no group and no items. Width counts in divisions.
public struct BarBlock: Sendable, Equatable {
    public let group: String?
    public let width: Int
    public let level: Int
    public let items: [Int]

    public var free: Bool { group == nil }
}

/// Progress in steps of brightness (D-551): a division is never filled in part, it is brighter the
/// nearer it is done. Rows: spec/cases/series, "steps" and "bars". The twin of StepBars.cs.
public enum StepBars {
    /// The steps: 0, 25, 50, 75 and 100 %.
    public static let levels = 5

    /// More divisions than this in a column, and it shows one division per group (D-551).
    public static let mostDivisions = 24

    /// The step of a progress from 0 to 1: the last quarter it has reached, so only a whole thing
    /// is at 100 %.
    public static func level(_ progress: Double) -> Int {
        if progress.isNaN { return 0 }
        return Int(((min(max(progress, 0), 1) * Double(levels - 1)) + 1e-9).rounded(.down))
    }

    public static func level(done: Int, total: Int) -> Int {
        total <= 0 ? 0 : level(Double(done) / Double(total))
    }

    /// The step in percent, 0 to 100.
    public static func percent(_ level: Int) -> Int {
        min(max(level, 0), levels - 1) * 100 / (levels - 1)
    }

    /// The divisions of a column: one per item in the order given, then one per free place. When
    /// they are more than mostDivisions, one division per group in the order the groups first come,
    /// as wide as its count and as bright as its mean progress, and one wide free division.
    public static func layout(_ items: [BarItem], free: Int = 0) -> [BarBlock] {
        let free = max(0, free)
        if items.count + free <= mostDivisions {
            return items.enumerated().map { BarBlock(group: $0.element.group, width: 1, level: level($0.element.progress), items: [$0.offset]) }
                + Array(repeating: BarBlock(group: nil, width: 1, level: 0, items: []), count: free)
        }

        var order: [String] = []
        var places: [String: [Int]] = [:]
        for (at, item) in items.enumerated() {
            if places[item.group] == nil { order.append(item.group) }
            places[item.group, default: []].append(at)
        }

        var blocks = order.map { group -> BarBlock in
            let members = places[group] ?? []
            let mean = members.map { items[$0].progress }.reduce(0, +) / Double(members.count)
            return BarBlock(group: group, width: members.count, level: level(mean), items: members)
        }
        if free > 0 {
            blocks.append(BarBlock(group: nil, width: free, level: 0, items: []))
        }

        return blocks
    }
}
