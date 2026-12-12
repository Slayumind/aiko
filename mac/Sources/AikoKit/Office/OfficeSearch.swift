import Foundation

/// The groups of the search of the title bar, in the order the screen shows them: the archive
/// last (D-555).
public enum SearchGroup: String, Sendable, CaseIterable {
    case conversations = "Conversations"
    case releases = "Releases"
    case cards = "Cards"
    case archive = "Archive"
}

/// A conversation the session search found (SessionSearch), with the sign of its session: nil for
/// a session the person has read.
public struct SearchConversation: Sendable, Equatable {
    public let hit: SearchHit
    public let sign: StateSign?

    public init(_ hit: SearchHit, _ sign: StateSign?) {
        self.hit = hit
        self.sign = sign
    }
}

/// The Office and the archive of one environment, as the search reads them, with the signs of the
/// open sessions (OfficeSessions.signOf), none without a window.
public struct SearchOffice: Sendable {
    public let environment: String
    public let office: OfficeData
    public let archive: OfficeArchive
    public let sessions: SessionSigns

    public init(_ environment: String, _ office: OfficeData, _ archive: OfficeArchive, sessions: SessionSigns = [:]) {
        self.sessions = sessions
        self.environment = environment
        self.office = office
        self.archive = archive
    }
}

/// What a found thing is: its group, its environment and its id, the number of a card or a release
/// or the id of a conversation.
public struct SearchKey: Sendable, Hashable {
    public let group: SearchGroup
    public let environment: String
    public let id: String

    public init(_ group: SearchGroup, _ environment: String, _ id: String) {
        self.group = group
        self.environment = environment
        self.id = id
    }

    /// The number of a card or a release.
    public var number: Int { Int(id) ?? 0 }
}

/// One row of the search. title is cut at the matches, so they can be drawn brighter. sign is the
/// state left of the title; a release has count there instead, its criteria as «0/6». deck is the
/// code of the deck, folder the folder of a conversation, horizon where a card stands in the row, month the
/// month of a release. when is the date at the right. The twin of SearchItem in OfficeSearch.cs.
public struct SearchItem: Sendable, Equatable {
    public let key: SearchKey
    public let title: [TextPart]
    public let sign: StateSign?
    public let count: String?
    public let deck: String?
    public let folder: String?
    public let horizon: Horizon?
    public let month: DateOnly?
    public let when: OfficeMoment?

    public var group: SearchGroup { key.group }
}

/// The found things of one group, all of them.
public struct SearchFoundGroup: Sendable, Equatable {
    public let group: SearchGroup
    public let items: [SearchItem]

    public var total: Int { items.count }

    /// The rows the screen shows: among all groups at most SearchFinding.groupLimit, every row when
    /// the filter keeps this group alone.
    public func rows(alone: Bool) -> [SearchItem] {
        alone ? items : Array(items.prefix(SearchFinding.groupLimit))
    }
}

/// What the search found, in its groups. A group with nothing found is not there. An empty query
/// lists the recent conversations and the archive.
public struct SearchFound: Sendable, Equatable {
    public let query: String
    public let groups: [SearchFoundGroup]

    public var count: Int { groups.reduce(0) { $0 + $1.total } }

    public var empty: Bool { query.isEmpty }

    /// How many the group has, 0 when it found nothing.
    public func countOf(_ group: SearchGroup) -> Int {
        groups.first { $0.group == group }?.total ?? 0
    }
}

/// The search of the title bar (D-555, D-556): the names and first messages of conversations of
/// both environments, as the palette found them; the names and goals of releases; the titles and
/// checklists of cards and the name of their deck; and the archive by title, checklist, the name of
/// the release and of the deck. In each group the things whose title matches come first, then the
/// latest. Without a query: the conversations the session search gives for none (open, recently
/// closed and recently started outside Aiko) and the whole archive. Cases:
/// spec/cases/office-search. The twin of SearchFinding in OfficeSearch.cs.
public enum SearchFinding {
    /// How many rows a group shows among all groups: a short query can match a thousand cards.
    public static let groupLimit = 100

    public static func find(_ query: String, _ offices: [SearchOffice], _ conversations: [SearchConversation]) -> SearchFound {
        let wanted = TextMatch.oneLine(query)
        if wanted.isEmpty {
            return SearchFound(query: "", groups: groups([
                (.conversations, conversations.map(conversation)),
                (.archive, archive(offices, nil)),
            ]))
        }

        return SearchFound(query: wanted, groups: groups([
            (.conversations, conversations.map(conversation)),
            (.releases, releases(offices, wanted)),
            (.cards, cards(offices, wanted)),
            (.archive, archive(offices, wanted)),
        ]))
    }

    private static func groups(_ groups: [(SearchGroup, [SearchItem])]) -> [SearchFoundGroup] {
        groups.filter { !$0.1.isEmpty }.map { SearchFoundGroup(group: $0.0, items: $0.1) }
    }

    /// The conversations keep the order of the session search: open sessions, closed ones, then the
    /// ones started outside Aiko.
    private static func conversation(_ found: SearchConversation) -> SearchItem {
        let hit = found.hit
        return SearchItem(
            key: SearchKey(.conversations, hit.environment, hit.id),
            title: hit.name,
            sign: found.sign,
            count: nil,
            deck: nil,
            folder: hit.folder,
            horizon: nil,
            month: nil,
            when: OfficeMoment(ticks: hit.lastUsed * OfficeMoment.ticksPerSecond, offsetMinutes: 0))
    }

    private static func releases(_ offices: [SearchOffice], _ wanted: String) -> [SearchItem] {
        ordered(offices.flatMap { source in
            source.office.releases.compactMap { release -> (SearchItem, Bool)? in
                let title = TextMatch.parts(release.name, wanted)
                guard title != nil || has(release.goal, wanted) else { return nil }
                return (releaseItem(source.environment, release, title), title != nil)
            }
        })
    }

    private static func releaseItem(_ environment: String, _ release: OfficeRelease, _ title: [TextPart]?) -> SearchItem {
        let ticked = release.criteria.filter(\.done).count
        return SearchItem(
            key: SearchKey(.releases, environment, String(release.number)),
            title: title ?? plain(release.name),
            sign: nil,
            count: "\(ticked)/\(release.criteria.count)",
            deck: release.deck,
            folder: nil,
            horizon: nil,
            month: monthOf(release.month),
            when: release.shippedAt)
    }

    private static func cards(_ offices: [SearchOffice], _ wanted: String) -> [SearchItem] {
        ordered(offices.flatMap { source in
            source.office.cards.compactMap { card -> (SearchItem, Bool)? in
                let title = TextMatch.parts(card.title, wanted)
                guard title != nil || inChecklist(card, wanted) || inDeck(source.office, card, wanted) else { return nil }
                return (cardItem(.cards, source, card, title), title != nil)
            }
        })
    }

    /// The archive, newest first. Without a query all of it, as the archive screen listed it.
    private static func archive(_ offices: [SearchOffice], _ wanted: String?) -> [SearchItem] {
        ordered(offices.flatMap { source in
            source.archive.cards.compactMap { card -> (SearchItem, Bool)? in
                guard let wanted else {
                    return (cardItem(.archive, source, card, nil), true)
                }

                let title = TextMatch.parts(card.title, wanted)
                guard title != nil || inChecklist(card, wanted) || inRelease(source.office, card, wanted)
                    || inDeck(source.office, card, wanted)
                else { return nil }
                return (cardItem(.archive, source, card, title), title != nil)
            }
        })
    }

    private static func cardItem(_ group: SearchGroup, _ source: SearchOffice, _ card: OfficeCard, _ title: [TextPart]?) -> SearchItem {
        let blocked = group == .cards && !OfficeCards.blockersOf(source.office, card.number).isEmpty
        let when = group == .archive ? card.archivedAt : card.doneAt ?? card.created
        return SearchItem(
            key: SearchKey(group, source.environment, String(card.number)),
            title: title ?? plain(card.title),
            sign: StateSigns.ofWork(
                done: card.done, blocked: blocked,
                session: group == .cards ? OfficeSessions.signOf(source.office, .card, card.number, source.sessions) : nil),
            count: nil,
            deck: card.deck,
            folder: nil,
            horizon: card.when,
            month: nil,
            when: when)
    }

    private static func inChecklist(_ card: OfficeCard, _ wanted: String) -> Bool {
        Checklist.items(card.description).contains { has($0.text, wanted) }
    }

    private static func inRelease(_ office: OfficeData, _ card: OfficeCard, _ wanted: String) -> Bool {
        guard let number = card.release, let release = office.findRelease(number) else { return false }
        return has(release.name, wanted)
    }

    private static func inDeck(_ office: OfficeData, _ card: OfficeCard, _ wanted: String) -> Bool {
        guard let code = card.deck, let deck = office.findDeck(code) else { return false }
        return has(deck.name, wanted)
    }

    /// Whether the text on one line holds the query.
    private static func has(_ text: String, _ wanted: String) -> Bool {
        TextMatch.indexOf(Array(TextMatch.oneLine(text).utf16), Array(wanted.utf16), from: 0) >= 0
    }

    /// The things whose title matches first, then the latest; of two alike, the one seen first.
    private static func ordered(_ found: [(SearchItem, Bool)]) -> [SearchItem] {
        found.stableSorted { left, right in
            if left.1 != right.1 { return left.1 }
            return (left.0.when ?? .minimum) > (right.0.when ?? .minimum)
        }.map(\.0)
    }

    private static func plain(_ text: String) -> [TextPart] { [TextPart(text, false)] }

    /// "2026-12" as the first day of its month; nil for "later".
    private static func monthOf(_ month: String?) -> DateOnly? {
        guard let parts = month?.split(separator: "-"), parts.count == 2,
              let year = Int(parts[0]), let number = Int(parts[1]), (1...12).contains(number)
        else { return nil }
        return DateOnly(year, number, 1)
    }
}

extension OfficeMoment {
    /// The earliest moment, for a thing without a date: it goes last among the latest first.
    static let minimum = OfficeMoment(ticks: Int64.min / 2, offsetMinutes: 0)
}
