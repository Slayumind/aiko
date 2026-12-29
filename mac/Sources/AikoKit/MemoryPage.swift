import Foundation

/// One fact as the settings window shows it. `tooLong` marks a fact that the model does not get:
/// it can only come from a file edited by hand, and the window asks the person to shorten it.
public struct MemoryPageFact: Sendable, Equatable {
    public let fact: MemoryFact

    /// In UTF-16 units, as MemoryRules counts it.
    public let length: Int

    public init(fact: MemoryFact, length: Int) {
        self.fact = fact
        self.length = length
    }

    public var tooLong: Bool { !MemoryRules.fits(length) }

    /// The quiet words under a fact (D-634), only what stands out: a pinned one, a conclusion of Aiko,
    /// and the useful days a recent fact has. Empty for the rest.
    public var marks: String {
        [
            fact.pinned ? Strings.memoryPinned : nil,
            fact.inferred ? Strings.memoryInferred : nil,
            fact.usefulDays.isEmpty
                ? nil : Strings.format(Strings.memoryUseful, fact.usefulDays.count, MemoryRules.usefulDaysToKeep),
        ].compactMap { $0 }.joined(separator: " · ")
    }
}

/// One category with its count against its quota.
public struct MemoryPageSection: Sendable, Equatable {
    public let category: MemoryCategory
    public let quota: Int
    public let facts: [MemoryPageFact]

    public init(category: MemoryCategory, quota: Int, facts: [MemoryPageFact]) {
        self.category = category
        self.quota = quota
        self.facts = facts
    }

    public var count: Int { facts.count }

    /// No place for a fact added by hand. A file edited by hand may hold more than the quota.
    public var full: Bool { count >= quota }
}

/// One of the two memories: what Aiko remembers for long, or the recent facts.
public struct MemoryShelf: Sendable, Equatable {
    public let longTerm: Bool
    public let sections: [MemoryPageSection]

    public init(longTerm: Bool, sections: [MemoryPageSection]) {
        self.longTerm = longTerm
        self.sections = sections
    }

    public var count: Int { sections.reduce(0) { $0 + $1.count } }

    public var capacity: Int { sections.reduce(0) { $0 + $1.quota } }

    public var title: String {
        Strings.format(longTerm ? Strings.sectionMemoryLong : Strings.sectionMemoryRecent, count, capacity)
    }

    /// How facts come here and when the model sees them.
    public var note: String { longTerm ? Strings.memoryLongNote : Strings.memoryRecentNote }
}

/// What the memory block of the settings window shows: every number and mark on it, the long-term
/// shelf first (D-634). The window only draws this, so the decisions can be tested without a window.
public struct MemoryPage: Sendable, Equatable {
    public let longTerm: MemoryShelf
    public let recent: MemoryShelf
    public let setAside: Int

    public init(longTerm: MemoryShelf, recent: MemoryShelf, setAside: Int) {
        self.longTerm = longTerm
        self.recent = recent
        self.setAside = setAside
    }

    public var shelves: [MemoryShelf] { [longTerm, recent] }

    public var count: Int { longTerm.count + recent.count }

    /// Facts the model does not get because they are over the limit.
    public var tooLong: Int {
        shelves.flatMap(\.sections).reduce(0) { $0 + $1.facts.filter(\.tooLong).count }
    }

    /// Nothing to show and nothing to erase.
    public var empty: Bool { count == 0 && setAside == 0 }

    public static func from(_ memory: MemoryFile) -> MemoryPage {
        func shelf(_ longTerm: Bool) -> MemoryShelf {
            MemoryShelf(longTerm: longTerm, sections: MemoryRules.categories.map { category in
                MemoryPageSection(
                    category: category,
                    quota: MemoryRules.quota(category, longTerm: longTerm),
                    facts: memory.inCategory(category, longTerm: longTerm).map {
                        MemoryPageFact(fact: $0, length: MemoryRules.lengthOf($0))
                    })
            })
        }

        return MemoryPage(longTerm: shelf(true), recent: shelf(false), setAside: memory.setAside.count)
    }

    /// The count under an edit field, for text that is not saved yet. Keys count too: they are a
    /// part of the same limit, and the person cannot see them shrink the room.
    public static func lengthOf(_ text: String?, _ meaning: String?, _ editing: MemoryFact? = nil) -> Int {
        MemoryRules.lengthOf(MemoryText.oneLine(text), MemoryText.oneLine(meaning), editing?.keys ?? [])
    }
}
