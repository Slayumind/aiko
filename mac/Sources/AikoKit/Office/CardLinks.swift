import Foundation

/// What a link in the words of a card opens.
public enum CardLinkKind: String, Sendable, Equatable {
    case card
    case decision
    case file
}

/// A name in the words of a card that leads somewhere: the number of a card, the id of a decision or
/// the whole path of a file with its line. title says what it is: the title of the card or the
/// decision, the path of the file.
public struct CardLink: Sendable, Equatable {
    public let kind: CardLinkKind
    public let target: String
    public let title: String
    public let line: Int?

    public init(_ kind: CardLinkKind, _ target: String, title: String, line: Int? = nil) {
        self.kind = kind
        self.target = target
        self.title = title
        self.line = line
    }
}

/// A piece of the words of a card: plain text, or a name that leads somewhere.
public struct TextPiece: Sendable, Equatable {
    public let text: String
    public let link: CardLink?

    public init(_ text: String, _ link: CardLink? = nil) {
        self.text = text
        self.link = link
    }
}

/// A folder of a deck and the paths of the files in it, with "/".
public struct FolderFiles: Sendable, Equatable {
    public let folder: String
    public let files: [String]

    public init(_ folder: String, _ files: [String]) {
        self.folder = folder
        self.files = files
    }
}

/// What the projects of a deck hold for the links of its cards: their decisions and their files.
public struct DeckSources: Sendable {
    private let decisions: [String: Decision]
    private let files: [String: [String]]
    private let folders: [String]
    private let onDisk: @Sendable (String) -> Bool

    public static let none = DeckSources(decisions: [], folders: [])

    /// onDisk asks whether a file is there, for one that git ignores and the lists do not hold.
    public init(decisions: [Decision], folders: [FolderFiles], onDisk: @escaping @Sendable (String) -> Bool = { _ in false }) {
        self.decisions = Dictionary(decisions.map { ($0.id, $0) }) { first, _ in first }
        self.folders = folders.map { FolderPaths.normal($0.folder) }
        self.onDisk = onDisk
        var files: [String: [String]] = [:]
        for folder in folders {
            for file in folder.files {
                let path = FolderPaths.normal(folder.folder) + "/" + file
                let name = FileMention.name(file).lowercased()
                if files[name]?.contains(where: { $0.sameIgnoringCase(path) }) != true {
                    files[name, default: []].append(path)
                }
            }
        }
        self.files = files
    }

    public func decision(_ id: String) -> Decision? { decisions[id] }

    /// The one file a path names: from the top of a folder of the deck, or whole, or its last folders
    /// and name, or the name alone. Nil when the deck has none or several.
    public func file(_ path: String) -> String? {
        var asked = path.replacingOccurrences(of: "\\", with: "/")
        if asked.hasPrefix("./") { asked = String(asked.dropFirst(2)) }
        let same = files[FileMention.name(asked).lowercased()] ?? []
        if asked.contains("/") {
            let tops = folders.map { $0 + "/" + asked }
            if let top = same.first(where: { file in tops.contains { $0.sameIgnoringCase(file) } }) { return top }
            if let hidden = tops.first(where: onDisk) { return hidden }
        }

        let end = "/" + asked.lowercased()
        let found = same.filter { $0.sameIgnoringCase(asked) || $0.lowercased().hasSuffix(end) }
        return found.count == 1 ? found[0] : nil
    }
}

/// The links in the words of a card (D-644): nobody keeps them by hand, the words already name the
/// cards, the decisions and the files. Rows: spec/cases/card-links.
public enum CardLinks {
    /// A run of characters with no space, quote or bracket in it: a path stands in one.
    private static let word = try! NSRegularExpression(pattern: #"[^\s"'`«»“”„()\[\]<>{},|*…]+"#)
    private static let name = try! NSRegularExpression(pattern: #"(?<![\w-])(?:D-\d{1,5}|[A-Za-z][A-Za-z0-9]{1,5}-\d{1,9})(?![\w-])"#)
    private static let ends = CharacterSet(charactersIn: ".,;:!?")

    /// The words in pieces, in order; joined they give the words back. A name that leads nowhere, or to
    /// the card itself, stays in the plain text. card is nil for words that belong to no card.
    public static func split(_ text: String, _ office: OfficeData, card: Int?, _ sources: DeckSources) -> [TextPiece] {
        let whole = text as NSString
        var pieces: [TextPiece] = []
        var plain = 0
        func add(_ from: Int, _ length: Int, _ link: CardLink) {
            if from > plain { pieces.append(TextPiece(whole.substring(with: NSRange(location: plain, length: from - plain)))) }
            pieces.append(TextPiece(whole.substring(with: NSRange(location: from, length: length)), link))
            plain = from + length
        }

        for found in all(word, text) {
            let words = trimmedEnd(whole.substring(with: found))
            if let file = FileLink.parse(words), let path = sources.file(file.path) {
                add(found.location, words.unitCount, CardLink(.file, path, title: path, line: file.line))
                continue
            }
            for at in all(name, words) {
                if let link = link((words as NSString).substring(with: at), office, card, sources) {
                    add(found.location + at.location, at.length, link)
                }
            }
        }

        if plain < whole.length { pieces.append(TextPiece(whole.substring(from: plain))) }
        return pieces
    }

    /// The cards whose words name this one: open ones first, then the newest.
    public static func mentions(_ office: OfficeData, _ number: Int) -> [OfficeCard] {
        guard let named = office.findCard(number), named.deck != nil else { return [] }
        let reference = OfficeRefs.of(named)
        return office.cards
            .filter { card in card.number != number && words(card).contains { names($0, reference) } }
            .sorted { ($0.done ? 1 : 0, -$0.number) < ($1.done ? 1 : 0, -$1.number) }
    }

    private static func link(_ name: String, _ office: OfficeData, _ card: Int?, _ sources: DeckSources) -> CardLink? {
        if let decision = sources.decision(name) {
            return CardLink(.decision, decision.id, title: decision.title)
        }
        guard let named = OfficeRefs.find(office, name), named.number != card else { return nil }
        return CardLink(.card, String(named.number), title: named.title)
    }

    private static func words(_ card: OfficeCard) -> [String] { [card.title, card.description] + card.comments.map(\.body) }

    /// The plain search first: an Office has hundreds of cards, and few name this one.
    private static func names(_ words: String, _ reference: String) -> Bool {
        words.range(of: reference, options: .caseInsensitive) != nil
            && all(name, words).contains { (words as NSString).substring(with: $0).sameIgnoringCase(reference) }
    }

    private static func all(_ pattern: NSRegularExpression, _ text: String) -> [NSRange] {
        pattern.matches(in: text, range: NSRange(location: 0, length: text.unitCount)).map(\.range)
    }

    private static func trimmedEnd(_ word: String) -> String {
        var word = word
        while let last = word.unicodeScalars.last, ends.contains(last) { word.unicodeScalars.removeLast() }
        return word
    }
}
