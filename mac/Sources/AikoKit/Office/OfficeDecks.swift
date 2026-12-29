import Foundation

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

/// One deck in the register of decks (D-554): the releases or goals that are not shipped in roadmap
/// order, how many are shipped, and now, the release or goal of this month: the first of this
/// month's column of the roadmap, a promise from a month that is over included. counts are the cards
/// of the deck in each horizon of the row (D-588), in the order of OfficeBoard.row; Today holds the
/// cards done today.
/// The twin of DeckLine in OfficeDecks.cs.
public struct DeckLine: Sendable, Equatable {
    public let environment: String
    public let deck: OfficeDeck
    public let counts: [Int]
    public let releases: [OfficeRelease]
    public let shipped: Int
    public let now: OfficeRelease?

    public func count(_ when: Horizon) -> Int { counts[when.rank] }

    public var total: Int { counts.reduce(0, +) }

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
    /// Whether no environment has a deck yet: the first run, before the first deck (D-602). The
    /// Office then says how to make one, on the column, the Plan, the dashboard and the keys line.
    public static func noneIn(_ offices: [OfficeData]) -> Bool {
        offices.allSatisfy(\.decks.isEmpty)
    }

    /// The pair «N новая колода» of an Office with no deck yet (D-602).
    public static var newDeckPair: KeyPair { InputMap.pair(.new, Strings.keysNewDeck) }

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

        return [chosen] + folders.filter { !FolderPaths.same($0, chosen) }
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

    /// The 13 deck colours (D-476, D-619). The green, the orange and the red of
    /// the statuses are not among them on purpose: green is an older name that looks as the lime.
    public static let colors = [
        "coral", "olive", "lime", "green", "teal", "cyan", "sky", "indigo", "violet", "orchid", "rose", "muted", "foreground",
    ]

    /// The colour the eye sees: green looks as the lime, for the green of the statuses says «done».
    public static func seenColor(_ color: String) -> String { color == "green" ? "lime" : color }

    /// The colours to choose from: every look once.
    public static let choiceColors = colors.filter { seenColor($0) == $0 }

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

    /// The register of decks (D-554): the decks of every environment in the order of its Office.
    /// Cases: spec/cases/office-decks.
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
        return DeckLine(
            environment: source.environment,
            deck: deck,
            counts: OfficeBoard.row.map { OfficeBoard.cards(office, deck.code, $0).count },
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
