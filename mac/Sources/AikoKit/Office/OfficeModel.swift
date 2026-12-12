import Foundation

/// When a card is done (D-575, D-588): one row from a promise to an intent, and done at its end.
/// Today is a promise (work goes), tomorrow a forecast, week an intent for the end of the week,
/// later the queue of the deck, where the order is the priority.
public enum Horizon: String, Sendable, CaseIterable, Comparable {
    case today = "Today"
    case tomorrow = "Tomorrow"
    case week = "Week"
    case later = "Later"
    case done = "Done"

    public static func < (left: Horizon, right: Horizon) -> Bool {
        left.rank < right.rank
    }

    /// The place in the row, as the numbers of the enum on Windows.
    public var rank: Int {
        switch self {
        case .today: 0
        case .tomorrow: 1
        case .week: 2
        case .later: 3
        case .done: 4
        }
    }
}

/// What kind of work a card is. A type is not a horizon: a blocker still stands in some column.
public enum CardType: String, Sendable, CaseIterable {
    case task = "Task"
    case debt = "Debt"
    case idea = "Idea"

    /// Something work waits for: a decision or a set of questions. It blocks other cards.
    case blocker = "Blocker"
}

/// A product has releases with versions; an area has goals and no versions (D-471).
public enum DeckKind: String, Sendable, CaseIterable {
    case product = "Product"
    case area = "Area"
}

/// How a duty comes back. There is no day of the week and no month on purpose (D-507).
public enum CardRepeat: String, Sendable, CaseIterable {
    case none = "None"
    case daily = "Daily"
    case weekly = "Weekly"
}

/// Who asks for a change. The agent may not change a release or delete anything without the
/// owner's word (D-469).
public enum OfficeActor: Sendable {
    case owner
    case agent

    /// The agent, and the owner asked for this change in so many words.
    case agentOnRequest
}

/// One project. The code is the short name in card references: AIKO-571.
public struct OfficeDeck: Sendable, Equatable, OfficeRecord {
    public var code: String
    public var name: String

    /// A key of the icon set (assets/icons/DECK-KEYS.txt).
    public var icon = "modules"

    /// One of the deck colours (D-476).
    public var color = "muted"

    public var kind = DeckKind.product
    public var description = ""

    /// Project folders where sessions of this deck run. The Office writes nothing into them (D-495).
    public var folders: [String] = []

    public init(code: String, name: String) {
        self.code = code
        self.name = name
    }
}

public struct OfficeComment: Sendable, Equatable, OfficeRecord {
    public var at: OfficeMoment

    /// "owner", "agent", or a name kept from the site.
    public var author = "owner"

    public var body: String

    public init(at: OfficeMoment, author: String = "owner", body: String) {
        self.at = at
        self.author = author
        self.body = body
    }
}

public struct OfficeCard: Sendable, Equatable, OfficeRecord {
    public var number: Int

    /// The deck code. Nil is the inbox: cards without a deck.
    public var deck: String?

    public var title: String

    /// Markdown. Lines "- [ ]" and "- [x]" are the checklist.
    public var description = ""

    public var when = Horizon.later
    public var type = CardType.task

    /// The number of a release or a goal, of this deck or of another one (D-564).
    public var release: Int?

    /// The id of the wave of its release this card goes to production with, or nil for a card of the
    /// release without a wave (D-592).
    public var wave: Int?

    /// The id of the criterion of its release this card serves. A blocker holds that criterion: it
    /// takes no tick while the blocker is open; the other criteria do (D-564).
    public var criterion: Int?

    public var repeats = CardRepeat.none

    /// When a repeating card comes back. Set when it is done or skipped.
    public var repeatsOn: DateOnly?

    /// The place in its horizon, in the whole environment: smaller is higher. A deck shows its own
    /// cards in this order.
    public var order: Double = 0

    /// The cards this blocker blocks.
    public var blocks: [Int] = []

    public var comments: [OfficeComment] = []
    public var created: OfficeMoment
    public var doneAt: OfficeMoment?

    /// What changed for the person when the card was done, in one line, written by whoever closed
    /// it (AIKO-626). Nil while the card is open, and for a card done without one.
    public var changed: String?

    /// Set only in the archive file.
    public var archivedAt: OfficeMoment?

    public init(number: Int, deck: String? = nil, title: String, created: OfficeMoment) {
        self.number = number
        self.deck = deck
        self.title = title
        self.created = created
    }

    public var done: Bool { when == .done }
}

public struct ReleaseCriterion: Sendable, Equatable, OfficeRecord {
    public var id: Int
    public var text: String
    public var done = false

    /// What a person can do now that the criterion is ticked, in one line, written by whoever
    /// ticked it (D-553). Nil while it is open, and for a tick without one.
    public var now: String?

    public init(id: Int, text: String, done: Bool = false) {
        self.id = id
        self.text = text
        self.done = done
    }
}

/// A part of a release that goes to production on its own (D-592): «Волна 3 из 6 на проде». It has
/// no criteria; the criteria stay with the release, and the checks of a rollout live in a card of
/// the wave.
public struct ReleaseWave: Sendable, Equatable, OfficeRecord {
    /// Its id in the release, kept when waves are renamed or others go.
    public var id: Int
    public var name: String

    /// When it went live; nil while it is in progress.
    public var liveAt: OfficeMoment?

    public init(id: Int, name: String, liveAt: OfficeMoment? = nil) {
        self.id = id
        self.name = name
        self.liveAt = liveAt
    }

    public var live: Bool { liveAt != nil }
}

/// A release moved out of the month it was promised for (D-474).
public struct ReleaseMove: Sendable, Equatable {
    /// "2026-10": the month it was promised for.
    public var from: String

    /// The month it went to, or nil for "later".
    public var to: String?

    public var on: DateOnly

    public init(from: String, to: String?, on: DateOnly) {
        self.from = from
        self.to = to
        self.on = on
    }
}

/// A release of a product or a goal of an area: the deck's kind tells which.
public struct OfficeRelease: Sendable, Equatable, OfficeRecord {
    public var number: Int
    public var deck: String
    public var name: String
    public var goal = ""
    public var criteria: [ReleaseCriterion] = []

    /// The waves of the release in their order (D-592); a goal of an area has none.
    public var waves: [ReleaseWave] = []

    /// "2026-11" for this or next month, nil for "later".
    public var month: String?

    /// The place in its roadmap column: in "later" this is the priority.
    public var order = 0

    public var moves: [ReleaseMove] = []

    /// Shipped for a product, reached for an area.
    public var shippedAt: OfficeMoment?

    /// The versions and the review of a release come from the import of the site's Office: no
    /// screen sets them yet, and they are kept so an imported release loses nothing.
    public var fromVersion: String?
    public var toVersion: String?
    public var reviewedAt: OfficeMoment?

    public init(number: Int, deck: String, name: String) {
        self.number = number
        self.deck = deck
        self.name = name
    }

    public var shipped: Bool { shippedAt != nil }
}

/// A session of the terminal that works on a release, a goal or one card without a release (D-497).
public struct SessionLink: Sendable, Equatable, OfficeRecord {
    public var session: String
    public var deck: String
    public var release: Int?

    /// The card without a release, or the card the session works on now ("now in session …").
    public var card: Int?

    public var since: OfficeMoment

    public init(session: String, deck: String, release: Int? = nil, card: Int? = nil, since: OfficeMoment) {
        self.session = session
        self.deck = deck
        self.release = release
        self.card = card
        self.since = since
    }
}

/// A time a session was linked to a release or a card (D-611). To is nil while the link lasts.
public struct SessionSpan: Sendable, Equatable, OfficeRecord {
    public var session: String
    public var deck: String
    public var release: Int?
    public var card: Int?
    public var from: OfficeMoment
    public var to: OfficeMoment?

    public init(session: String, deck: String, release: Int? = nil, card: Int? = nil, from: OfficeMoment, to: OfficeMoment? = nil) {
        self.session = session
        self.deck = deck
        self.release = release
        self.card = card
        self.from = from
        self.to = to
    }
}

/// The Office of one environment, as it lies in office.json.
public struct OfficeData: Sendable, Equatable, OfficeRecord {
    /// 2: one horizon instead of a status and a focus (D-588). A file of schema 1 is turned into
    /// it on read (OfficeMigration).
    public static let currentSchema = 2
    public static let defaultDailyNorm = 5
    public static let empty = OfficeData()

    public var schema = OfficeData.currentSchema

    /// The number the next card gets. Numbers are never used twice.
    public var nextCard = 1

    public var nextRelease = 1
    public var decks: [OfficeDeck] = []
    public var cards: [OfficeCard] = []
    public var releases: [OfficeRelease] = []

    /// The day focus is about. When the calendar moves past it, the day rolls over (OfficeDay).
    public var day: DateOnly?

    /// How many cards a day holds in this environment (D-491).
    public var dailyNorm = OfficeData.defaultDailyNorm

    /// How many open cards of the week the last new week sent first into Later (D-588): the empty
    /// week of the Plan says so until the next new week. Not written while it is 0.
    public var carried = 0

    public var sessions: [SessionLink] = []

    /// When each session worked on which release or card (D-611): the spend of an answer goes to
    /// the release of its time, also after the link is gone. Nil in a file written before it.
    public var sessionHistory: [SessionSpan]?

    public init() {}

    public func findDeck(_ code: String?) -> OfficeDeck? {
        guard let code else { return nil }
        let wanted = code.trimmedText
        return decks.first { $0.code.sameIgnoringCase(wanted) }
    }

    public func findCard(_ number: Int) -> OfficeCard? {
        cards.first { $0.number == number }
    }

    public func findRelease(_ number: Int) -> OfficeRelease? {
        releases.first { $0.number == number }
    }

    public var firstFreeCard: Int {
        max(nextCard, (cards.map(\.number).max() ?? 0) + 1)
    }

    public var firstFreeRelease: Int {
        max(nextRelease, (releases.map(\.number).max() ?? 0) + 1)
    }
}

/// The archive of one environment, a file of its own beside the Office (D-487).
public struct OfficeArchive: Sendable, Equatable, OfficeRecord {
    public static let currentSchema = OfficeData.currentSchema
    public static let empty = OfficeArchive()

    public var schema = OfficeArchive.currentSchema
    public var cards: [OfficeCard] = []

    public init(cards: [OfficeCard] = []) {
        self.cards = cards
    }
}

/// A moment and the offset of the clock it was written by, like DateTimeOffset on Windows. It is
/// kept in ticks of 100 ns, as DateTimeOffset is, so a time read from a file written on Windows is
/// written back with the same digits. Two moments are equal when they are the same instant, in
/// any offset, as on Windows.
public struct OfficeMoment: Sendable, Hashable, Comparable {
    public static let ticksPerSecond: Int64 = 10_000_000
    static let ticksPerDay = ticksPerSecond * 86_400

    /// Ticks since 1970-01-01 00:00 UTC.
    public let ticks: Int64

    /// How far the clock of the writer was from UTC.
    public let offsetMinutes: Int

    public init(ticks: Int64, offsetMinutes: Int) {
        self.ticks = ticks
        self.offsetMinutes = offsetMinutes
    }

    /// A time on the clock of this offset, as the Windows tests write
    /// `new DateTimeOffset(2026, 11, 23, 10, 0, 0, TimeSpan.FromHours(1))`.
    public init(_ year: Int, _ month: Int, _ day: Int, _ hour: Int, _ minute: Int, _ second: Int = 0, offsetMinutes: Int = 0) {
        let local = Int64(DateOnly(year, month, day).daysSinceEpoch) * OfficeMoment.ticksPerDay
            + Int64(hour * 3600 + minute * 60 + second) * OfficeMoment.ticksPerSecond
        self.init(ticks: local - Int64(offsetMinutes) * 60 * OfficeMoment.ticksPerSecond, offsetMinutes: offsetMinutes)
    }

    public init(date: Date, offsetSeconds: Int) {
        self.init(
            ticks: Int64((date.timeIntervalSince1970 * Double(OfficeMoment.ticksPerSecond)).rounded()),
            offsetMinutes: offsetSeconds / 60)
    }

    /// The clock of this Mac now.
    public static func now() -> OfficeMoment {
        let date = Date()
        return OfficeMoment(date: date, offsetSeconds: TimeZone.current.secondsFromGMT(for: date))
    }

    public var date: Date {
        Date(timeIntervalSince1970: Double(ticks) / Double(OfficeMoment.ticksPerSecond))
    }

    public static func == (left: OfficeMoment, right: OfficeMoment) -> Bool {
        left.ticks == right.ticks
    }

    public func hash(into hasher: inout Hasher) {
        hasher.combine(ticks)
    }

    public static func < (left: OfficeMoment, right: OfficeMoment) -> Bool {
        left.ticks < right.ticks
    }

    /// The day on its own clock, as DateOnly.FromDateTime(moment.DateTime) reads it.
    public var day: DateOnly {
        DateOnly.fromDaysSinceEpoch(Int(localDays))
    }

    public var hour: Int { Int(tickOfDay / (3600 * OfficeMoment.ticksPerSecond)) }

    public var minute: Int { Int(tickOfDay / (60 * OfficeMoment.ticksPerSecond) % 60) }

    public func adding(days: Int) -> OfficeMoment {
        OfficeMoment(ticks: ticks + Int64(days) * OfficeMoment.ticksPerDay, offsetMinutes: offsetMinutes)
    }

    public func adding(ticks more: Int64) -> OfficeMoment {
        OfficeMoment(ticks: ticks + more, offsetMinutes: offsetMinutes)
    }

    var localTicks: Int64 { ticks + Int64(offsetMinutes) * 60 * OfficeMoment.ticksPerSecond }

    private var localDays: Int64 {
        let days = localTicks / OfficeMoment.ticksPerDay
        return localTicks < 0 && localTicks % OfficeMoment.ticksPerDay != 0 ? days - 1 : days
    }

    private var tickOfDay: Int64 { localTicks - localDays * OfficeMoment.ticksPerDay }

    /// "2026-11-23 10:00" on its own clock, the form comments are shown in.
    public var minuteText: String {
        String(format: "%@ %02d:%02d", day.text, hour, minute)
    }

    /// The way System.Text.Json writes a DateTimeOffset: 2026-11-23T10:00:00+01:00, and a fraction
    /// of a second only when there is one, without the zeros at its end.
    public var jsonText: String {
        let second = Int(tickOfDay / OfficeMoment.ticksPerSecond % 60)
        var text = String(format: "%@T%02d:%02d:%02d", day.text, hour, minute, second)
        let fraction = tickOfDay % OfficeMoment.ticksPerSecond
        if fraction > 0 {
            var digits = String(format: "%07lld", fraction)
            while digits.hasSuffix("0") { digits.removeLast() }
            text += "." + digits
        }

        let offset = abs(offsetMinutes)
        return text + String(format: "%@%02d:%02d", offsetMinutes < 0 ? "-" : "+", offset / 60, offset % 60)
    }

    /// What System.Text.Json reads as a DateTimeOffset: a day, an optional time with optional
    /// seconds and a fraction (cut to 7 places), and an optional "Z" or offset. A time without an
    /// offset is on the clock of this Mac.
    public static func parse(_ text: String) -> OfficeMoment? {
        var reader = MomentReader(Array(text.utf8))
        return reader.read()
    }
}

/// Reads the text of a moment, one character after another.
private struct MomentReader {
    private let bytes: [UInt8]
    private var at = 0

    init(_ bytes: [UInt8]) {
        self.bytes = bytes
    }

    mutating func read() -> OfficeMoment? {
        guard let year = digits(4), take("-"), let month = digits(2), take("-"), let day = digits(2),
              year >= 1, let date = MemoryFile.day(String(format: "%04d-%02d-%02d", year, month, day)) else {
            return nil
        }

        var tickOfDay: Int64 = 0
        if at < bytes.count {
            guard take("T"), let hour = digits(2), take(":"), let minute = digits(2), hour < 24, minute < 60 else {
                return nil
            }

            var second = 0
            if take(":") {
                guard let read = digits(2), read < 60 else { return nil }
                second = read
            }

            tickOfDay = Int64(hour * 3600 + minute * 60 + second) * OfficeMoment.ticksPerSecond
            if take(".") {
                guard let fraction = fractionTicks() else { return nil }
                tickOfDay += fraction
            }
        }

        let local = Int64(date.daysSinceEpoch) * OfficeMoment.ticksPerDay + tickOfDay
        guard let offset = offsetMinutes(local), at == bytes.count else {
            return nil
        }

        return OfficeMoment(ticks: local - Int64(offset) * 60 * OfficeMoment.ticksPerSecond, offsetMinutes: offset)
    }

    /// Up to 16 places, of which the first 7 count: a tick is 100 ns.
    private mutating func fractionTicks() -> Int64? {
        var places = 0
        var value: Int64 = 0
        while at < bytes.count, bytes[at] >= 0x30, bytes[at] <= 0x39 {
            if places < 7 {
                value = value * 10 + Int64(bytes[at] - 0x30)
            }
            places += 1
            at += 1
        }

        guard places >= 1, places <= 16 else { return nil }
        for _ in min(places, 7)..<7 {
            value *= 10
        }
        return value
    }

    /// The offset written after the time, or the offset of this Mac at that time.
    private mutating func offsetMinutes(_ local: Int64) -> Int? {
        if at == bytes.count {
            let seconds = Double(local) / Double(OfficeMoment.ticksPerSecond)
            return TimeZone.current.secondsFromGMT(for: Date(timeIntervalSince1970: seconds)) / 60
        }

        if take("Z") {
            return 0
        }

        let sign: Int
        if take("+") {
            sign = 1
        } else if take("-") {
            sign = -1
        } else {
            return nil
        }

        guard let hours = digits(2), hours <= 14 else { return nil }
        var minutes = 0
        if take(":") {
            guard let read = digits(2), read < 60 else { return nil }
            minutes = read
        }
        return sign * (hours * 60 + minutes)
    }

    private mutating func digits(_ count: Int) -> Int? {
        guard at + count <= bytes.count else { return nil }
        var value = 0
        for offset in 0..<count {
            let byte = bytes[at + offset]
            guard byte >= 0x30, byte <= 0x39 else { return nil }
            value = value * 10 + Int(byte - 0x30)
        }
        at += count
        return value
    }

    private mutating func take(_ character: Character) -> Bool {
        guard at < bytes.count, let ascii = character.asciiValue, bytes[at] == ascii else { return false }
        at += 1
        return true
    }
}
