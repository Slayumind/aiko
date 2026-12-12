import Foundation

/// One row of the register of decks (D-475): the deck, its nearest release or goal and the counts
/// the owner reads at a glance.
public struct DeckRow: Sendable, Equatable {
    public let deck: OfficeDeck
    public let next: OfficeRelease?
    public let criteriaDone: Int
    public let criteriaAll: Int
    public let todo: Int
    public let today: Int
    public let blockers: Int

    public init(
        _ deck: OfficeDeck, _ next: OfficeRelease?, _ criteriaDone: Int, _ criteriaAll: Int,
        _ todo: Int, _ today: Int, _ blockers: Int
    ) {
        self.deck = deck
        self.next = next
        self.criteriaDone = criteriaDone
        self.criteriaAll = criteriaAll
        self.todo = todo
        self.today = today
        self.blockers = blockers
    }
}

/// A deck by its environment and its code. A code is one deck in the whole Office (D-529), but two
/// Offices made apart may still both have it: the environment tells them apart. The twin of DeckId
/// in OfficeDecks.cs.
public struct DeckId: Sendable, Equatable, Hashable {
    public let environment: String
    public let code: String

    public init(_ environment: String, _ code: String) {
        self.environment = environment
        self.code = code
    }
}

/// One deck in the register of decks (D-554): the cards by status, the releases or goals that are
/// not shipped in roadmap order, how many are shipped, and now, the release or goal of this month:
/// the first of this month's column of the roadmap, a promise from a month that is over included.
/// The twin of DeckLine in OfficeDecks.cs.
public struct DeckLine: Sendable, Equatable {
    public let environment: String
    public let deck: OfficeDeck
    public let backlog: Int
    public let todo: Int
    public let done: Int
    public let releases: [OfficeRelease]
    public let shipped: Int
    public let now: OfficeRelease?

    public var area: Bool { deck.kind == .area }

    public var id: DeckId { DeckId(environment, deck.code) }

    public var ticked: Int { now?.criteria.filter(\.done).count ?? 0 }

    public var criteria: Int { now?.criteria.count ?? 0 }

    /// The bar of now: one division per criterion in the colour of the deck, a ticked one at full
    /// brightness (D-551). Empty without now.
    public var bar: [BarBlock] {
        guard let now else {
            return []
        }

        return StepBars.layout(now.criteria.map { BarItem(deck.code, $0.done ? 1 : 0) })
    }
}

/// The decks of one environment, in the order of its Office.
public struct DeckEnvironment: Sendable, Equatable {
    public let environment: String
    public let decks: [DeckLine]
}

/// The register of the decks of all environments and its summary for the panel. The twin of
/// DecksRegister in OfficeDecks.cs.
public struct DecksRegister: Sendable, Equatable {
    public let environments: [DeckEnvironment]

    public var decks: [DeckLine] { environments.flatMap(\.decks) }

    public var count: Int { environments.map(\.decks.count).reduce(0, +) }

    public func find(_ id: DeckId?) -> DeckLine? {
        guard let id else {
            return nil
        }

        return decks.first { $0.id == id }
    }
}

/// The register of decks and what a new deck may look like: its icon, its colour and its code.
public enum OfficeDecks {
    /// A folder of a deck is a full path: C:\… or \\server\… on Windows, /… on the Mac.
    public static func isFolder(_ folder: String) -> Bool {
        folder.trimmedText.range(of: #"^(?:[A-Za-z]:[\\/]|\\\\[^\\]|/)"#, options: .regularExpression) != nil
    }

    /// The folders of a deck with this one first, where its sessions start (D-481); the same folder
    /// written another way is not kept twice. An empty folder takes them all away.
    public static func withFolder(_ folders: [String], _ folder: String) -> [String] {
        let chosen = folder.trimmedText
        if chosen.isEmpty {
            return []
        }

        let same = OfficeRefs.normal(chosen).lowercased()
        return [chosen] + folders.filter { OfficeRefs.normal($0).lowercased() != same }
    }

    /// The 52 icons a deck may have, the keys of assets/icons/DECK-KEYS.txt.
    public static let icons = [
        "add-block", "add-comment", "aiko", "audit-alt", "book-bookmark", "briefcase-blank", "center", "chart-tree",
        "chess-rook-alt", "comment", "comment-block", "copy", "design", "dice-alt", "file", "file-add",
        "file-material", "file-pdf", "file-upload", "fire-flame", "flag", "folder-open", "galaxy-alt", "gallery",
        "gamepad", "hand", "hand-close", "heart", "hexagon", "home-heart", "house-medical", "image",
        "key", "location-crosshairs", "modules", "move-material", "multiple", "paint-roller", "pencil", "pharmacy",
        "play", "plus", "print", "screen", "search", "star", "swatchbook", "table",
        "trash", "trophy", "ufo", "users",
    ]

    /// The 13 deck colours (D-476, D-619). Green is the green of the statuses; the orange and the red
    /// of the statuses are not among them on purpose.
    public static let colors = [
        "coral", "olive", "lime", "green", "teal", "cyan", "sky", "indigo", "violet", "orchid", "rose", "muted", "foreground",
    ]

    /// The colour of a deck as a file has it: two colours left the set (D-619), and a deck that
    /// still has one of them takes its nearest neighbour.
    public static func storedColor(_ color: String) -> String {
        switch color {
        case "steel": return "sky"
        case "lavender": return "orchid"
        default: return color
        }
    }

    private static let maxCode = 6
    private static let maxLetters = 4

    /// One row per deck, in the order of the decks. The nearest release or goal is the first one of
    /// the deck's roadmap; "today" counts the cards of the deck taken for today, done ones included,
    /// as the mockup does; blockers are the open blocker cards of the deck.
    public static func register(_ office: OfficeData, _ today: DateOnly) -> [DeckRow] {
        let inToday = OfficeDay.list(office, .today)
        return office.decks.map { deck in
            let next = OfficeReleases.roadmap(office, deck.code, today).first
            return DeckRow(
                deck,
                next,
                next?.criteria.filter(\.done).count ?? 0,
                next?.criteria.count ?? 0,
                OfficeCards.column(office, deck.code, .todo).count,
                inToday.filter { $0.deck == deck.code }.count,
                office.cards.filter { $0.deck == deck.code && $0.type == .blocker && $0.status != .done }.count)
        }
    }

    /// The register of decks (D-554): the decks of every environment in the order of its Office.
    /// The Mac still draws the register of D-475 with register(office, today) until its screen of
    /// D-554 is built. Cases: spec/cases/office-decks.
    public static func register(_ offices: [PlanOffice], _ today: DateOnly) -> DecksRegister {
        DecksRegister(environments: offices.map { source in
            DeckEnvironment(environment: source.environment, decks: source.office.decks.map { line(source, $0, today) })
        })
    }

    /// The first sentence of a deck's description, for the panels of the decks: a description goes
    /// on in markdown for the agent, the panel says only what the deck is. The first line up to the
    /// end of its first sentence, or the whole first line.
    public static func lead(_ description: String) -> String {
        let trimmed = description.trimmingCharacters(in: .whitespacesAndNewlines)
        // A CR LF is one Character in Swift: a line ends at any newline, as Split and Trim do in C#.
        let first = trimmed.split(maxSplits: 1, omittingEmptySubsequences: false, whereSeparator: \.isNewline).first.map(String.init) ?? ""
        let line = Array(first.trimmingCharacters(in: .whitespacesAndNewlines))
        for at in line.indices where ".!?".contains(line[at]) {
            if at + 1 == line.count || line[at + 1].isWhitespace {
                return String(line[...at])
            }
        }

        return String(line)
    }

    private static func line(_ source: PlanOffice, _ deck: OfficeDeck, _ today: DateOnly) -> DeckLine {
        let office = source.office
        func count(_ status: CardStatus) -> Int { OfficeCards.column(office, deck.code, status).count }
        return DeckLine(
            environment: source.environment,
            deck: deck,
            backlog: count(.backlog),
            todo: count(.todo),
            done: count(.done),
            releases: OfficeReleases.roadmap(office, deck.code, today),
            shipped: office.releases.filter { $0.deck == deck.code && $0.shipped }.count,
            now: OfficeReleases.column(office, .thisMonth, today, deck: deck.code).first)
    }

    /// A free code for a new deck, made from its name: the first letters of its words ("Code
    /// Crawler" is CC), or the first four letters of a name of one word ("Aiko" is AIKO). Russian
    /// letters are written in Latin ones. A taken code gets a digit: CC2. A code is taken in this
    /// Office and in the Offices of the other environments (elsewhere): one code means one deck in
    /// the whole Office (D-529). Nil when the name gives fewer than two letters or every digit is
    /// taken.
    public static func codeFor(_ office: OfficeData, _ name: String, elsewhere: Set<String>? = nil) -> String? {
        let words = latin(name)
            .split(separator: " ")
            .map { String($0.drop { $0.isASCII && $0.isNumber }) }
            .filter { !$0.isEmpty }

        let code: String
        switch words.count {
        case 0: code = ""
        case 1: code = String(words[0].prefix(maxLetters))
        default: code = String(words.prefix(maxCode).map { $0.first! })
        }

        if code.count < 2 {
            return nil
        }

        func free(_ candidate: String) -> Bool {
            office.findDeck(candidate) == nil && elsewhere?.contains(candidate) != true
        }

        if free(code) {
            return code
        }

        let stem = code.count < maxCode ? code : String(code.prefix(maxCode - 1))
        return (2...9).map { stem + String($0) }.first(where: free)
    }

    /// The name in capital Latin letters and digits, words split by spaces.
    private static func latin(_ name: String) -> String {
        var text = ""
        for whole in name.lowercased().unicodeScalars {
            if let latin = russian[whole] {
                text += latin
                continue
            }

            // "é" is "e" with a mark: the letter stays, the mark goes.
            for letter in String(whole).decomposedStringWithCanonicalMapping.unicodeScalars {
                if ("a"..."z").contains(letter) || ("0"..."9").contains(letter) {
                    text.unicodeScalars.append(letter)
                } else if letter.properties.generalCategory != .nonspacingMark {
                    text += " "
                }
            }
        }

        return text.uppercased()
    }

    private static let russian: [Unicode.Scalar: String] = [
        "а": "a", "б": "b", "в": "v", "г": "g", "д": "d", "е": "e", "ё": "e", "ж": "zh", "з": "z",
        "и": "i", "й": "y", "к": "k", "л": "l", "м": "m", "н": "n", "о": "o", "п": "p",
        "р": "r", "с": "s", "т": "t", "у": "u", "ф": "f", "х": "kh", "ц": "ts", "ч": "ch",
        "ш": "sh", "щ": "shch", "ъ": "", "ы": "y", "ь": "", "э": "e", "ю": "yu", "я": "ya",
    ]
}
