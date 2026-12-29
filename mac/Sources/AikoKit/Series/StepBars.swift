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
    public let level: Int
    /// The place of its one item in the list of items; nil for a free place.
    public let item: Int?

    public var free: Bool { group == nil }
}

/// Progress in steps of brightness (D-551): a division is never filled in part, it is brighter the
/// nearer it is done. Rows: spec/cases/series, "steps" and "bars". The twin of StepBars.cs.
public enum StepBars {
    /// The steps: 0, 25, 50, 75 and 100 %.
    public static let levels = 5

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

    /// The divisions of a column: one per item in the order given, then one per free place. A
    /// division is always one item: in a full column the divisions grow thin, they never merge
    /// (Keyline, release Cyberlution; it replaces the merge of D-551).
    public static func layout(_ items: [BarItem], free: Int = 0) -> [BarBlock] {
        items.enumerated().map { BarBlock(group: $0.element.group, level: level($0.element.progress), item: $0.offset) }
            + Array(repeating: BarBlock(group: nil, level: 0, item: nil), count: max(0, free))
    }
}
