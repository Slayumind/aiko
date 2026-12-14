import Foundation

/// One decision of a project: its name as cards write it, "D-12", and what the log says of it.
public struct Decision: Sendable, Equatable {
    public let id: String
    public let title: String
    public let date: String?
    public let body: String

    /// The date as a day, nil when it is none.
    public var day: DateOnly? { date.flatMap(MemoryFile.day) }

    public init(id: String, title: String, date: String?, body: String) {
        self.id = id
        self.title = title
        self.date = date
        self.body = body
    }
}

/// The decisions in a file of the log (D-644): a heading "## D-12 · 2026-12-01 · Title", with or
/// without the date, and the text under it up to the next heading of its level. The marks of
/// Markdown go, and a paragraph of the file is one line. Rows: spec/cases/card-links.
public enum DecisionLog {
    private static let head = OfficeRegex(#"^#{1,6}\s+(?<id>D-\d{1,5})(?![\w-])[\s·:.,—–-]*(?:(?<date>\d{4}-\d{2}-\d{2})[\s·:.,—–-]*)?(?<title>.*)$"#)
    private static let starts = OfficeRegex(#"^(?:[-*+]\s|\d+[.)]\s|\||>|\*\*)"#)
    private static let marks = try! NSRegularExpression(pattern: #"(\*\*|\*)(?=\S)([^*]+?)(?<=\S)\1"#)

    /// Whether a path of a project is a file of its log: DECISIONS.md, or a Markdown file in a folder
    /// "decisions", where the old part of a long log goes.
    public static func isLog(_ path: String) -> Bool {
        let path = path.lowercased()
        return path.hasSuffix(".md") && (FileMention.name(path) == "decisions.md" || ("/" + path).contains("/decisions/"))
    }

    public static func read(_ text: String) -> [Decision] {
        var decisions: [Decision] = []
        var body: [String] = []
        var open: (id: String, title: String, date: String?, level: Int)?
        func close() {
            if let at = open {
                decisions.append(Decision(id: at.id, title: at.title, date: at.date, body: paragraphs(body)))
            }
            open = nil
            body = []
        }

        for line in text.replacingOccurrences(of: "\r\n", with: "\n").components(separatedBy: "\n") {
            let level = line.prefix { $0 == "#" }.count
            if level > 0, let match = head.firstMatch(line), let id = OfficeRegex.group(match, "id", in: line) {
                close()
                open = (id, plain(OfficeRegex.group(match, "title", in: line) ?? ""), OfficeRegex.group(match, "date", in: line), level)
            } else if level > 0, let now = open, level <= now.level {
                close()
            } else {
                body.append(line)
            }
        }
        close()
        return decisions
    }

    /// The lines of a file wrapped at some width become paragraphs: an empty line, a heading, an item
    /// of a list, a row of a table and a line that starts in bold begin a new one.
    private static func paragraphs(_ lines: [String]) -> String {
        var paragraphs: [String] = []
        var goesOn = false
        for raw in lines {
            let line = raw.trimmedText
            if line.isEmpty {
                goesOn = false
                continue
            }
            let heading = line.hasPrefix("#")
            if goesOn, !heading, !starts.matches(line) {
                paragraphs[paragraphs.count - 1] += " " + plain(line)
            } else {
                paragraphs.append(plain(String(line.drop { $0 == "#" })))
            }
            goesOn = !heading
        }
        return paragraphs.joined(separator: "\n")
    }

    private static func plain(_ text: String) -> String {
        let text = text.trimmedText
        return marks.stringByReplacingMatches(in: text, range: NSRange(location: 0, length: text.unitCount), withTemplate: "$2")
            .replacingOccurrences(of: "`", with: "")
    }
}
