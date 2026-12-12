import Foundation

/// What a text rule found. The tools say it as a note beside the answer; the change is still made.
public enum OfficeTextWarning: String, Sendable, CaseIterable {
    /// The title is longer than titleMax characters.
    case longTitle = "LongTitle"

    /// The description has no checklist line.
    case noChecklist = "NoChecklist"

    /// The prose of the description is longer than maxSentences sentences.
    case longDescription = "LongDescription"

    /// The comment has more than maxCommentLines lines or maxCommentLength characters.
    case longComment = "LongComment"

    /// A release has fewer than criteriaMin or more than criteriaMax criteria.
    case criteriaCount = "CriteriaCount"

    /// A criterion says "works", "better", "fast" or "easy" and has no number: it cannot be checked.
    case vagueCriterion = "VagueCriterion"

    /// A criterion waits for time to pass ("within a week"): a criterion is a check that can be
    /// done now.
    case calendarCriterion = "CalendarCriterion"
}

/// The form of Office texts (D-473): titles, descriptions and comments are short, so a person and
/// an agent both read them at a glance. The tools only check length and form and warn; how to
/// write well is the skill's job. The same rules hold in Russian and in English. Lengths are UTF-16
/// units, as on Windows.
public enum OfficeText {
    /// A title fits one line of a list.
    public static let titleMax = 50

    /// "One or two sentences" of prose before the checklist.
    public static let maxSentences = 2

    /// A comment is a few lines: what changed and what is left.
    public static let maxCommentLines = 6
    public static let maxCommentLength = 600

    /// A release proves its goal with 3 to 7 criteria (release criteria after Johanna Rothman).
    public static let criteriaMin = 3
    public static let criteriaMax = 7

    public static func title(_ title: String?) -> [OfficeTextWarning] {
        guard let title, title.trimmedText.unitCount > titleMax else {
            return []
        }

        return [.longTitle]
    }

    /// The description of a card. An idea needs no checklist: it is not a plan of work yet.
    public static func description(_ description: String?, _ type: CardType) -> [OfficeTextWarning] {
        var warnings: [OfficeTextWarning] = []
        let text = description ?? ""
        if type != .idea && Checklist.items(text).isEmpty {
            warnings.append(.noChecklist)
        }

        if sentences(prose(text)) > maxSentences {
            warnings.append(.longDescription)
        }

        return warnings
    }

    /// The criteria of a release. Each one is a yes or no check that can be done now; a quality
    /// criterion carries a number. Words that cannot be checked are allowed beside a number:
    /// "opens faster than 2 s" is a criterion.
    public static func criteria(_ criteria: [String]) -> [OfficeTextWarning] {
        let texts = criteria.filter { !$0.isBlankText }
        var warnings: [OfficeTextWarning] = []
        if texts.count < criteriaMin || texts.count > criteriaMax {
            warnings.append(.criteriaCount)
        }

        if texts.contains(where: { vagueWord.matches($0) && !digit.matches($0) }) {
            warnings.append(.vagueCriterion)
        }

        if texts.contains(where: { calendarWindow.matches($0) }) {
            warnings.append(.calendarCriterion)
        }

        return warnings
    }

    public static func comment(_ body: String?) -> [OfficeTextWarning] {
        let text = (body ?? "").trimmedText
        let lines = splitLines(text).filter { !$0.isBlankText }.count
        return lines > maxCommentLines || text.unitCount > maxCommentLength ? [.longComment] : []
    }

    /// The lines of a description that are plain text: not a checklist item, not a list line,
    /// not a heading and not a line of links.
    public static func prose(_ description: String) -> String {
        splitLines(description)
            .map(\.trimmedText)
            .filter { !$0.isEmpty && !notProse.matches($0) }
            .joined(separator: " ")
    }

    /// A line of what changed or of what a person can do now: one line, its spaces as one, or nil
    /// when nothing is said.
    public static func line(_ text: String?) -> String? {
        let line = (text ?? "").split(whereSeparator: \.isWhitespace).joined(separator: " ")
        return line.isEmpty ? nil : line
    }

    /// Sentences end with ".", "!", "?" or "…" before a space or the end. A number like "1.5" or a
    /// file name like "office.json" does not end one.
    public static func sentences(_ prose: String) -> Int {
        let text = prose.trimmedText
        if text.isEmpty {
            return 0
        }

        let ends = sentenceEnd.count(text)
        let last = (text as NSString).substring(from: text.unitCount - 1)
        return sentenceEnd.matches(last) ? ends : ends + 1
    }

    /// The text split at "\n" after "\r\n" became "\n", the way the Windows core splits it.
    static func splitLines(_ text: String) -> [String] {
        text.replacingOccurrences(of: "\r\n", with: "\n")
            .split(separator: "\n", omittingEmptySubsequences: false)
            .map(String.init)
    }

    private static let notProse = OfficeRegex(#"^([-*+]\s|\d+[.)]\s|#|>|(links|ссылки)\s*:)"#, ignoreCase: true)

    private static let sentenceEnd = OfficeRegex(#"[.!?…]+(?=\s|$)"#)

    private static let vagueWord = OfficeRegex(
        #"(?<!\w)(works?|working|better|faster|fast|easy|easier|nice|properly|correctly|intuitive|user-friendly|работает|работают|лучше|быстр\w*|удобн\w*|хорош\w*|нормальн\w*|правильно|корректно|интуитивн\w*)(?!\w)"#,
        ignoreCase: true)

    private static let digit = OfficeRegex(#"\d"#)

    private static let calendarWindow = OfficeRegex(
        #"(?<!\w)(within|for|after)\s+(a|an|one|two|three|\d+)\s+(day|days|week|weeks|month|months)(?!\w)|(?<!\w)(в течение|через|спустя)\s+(\d+\s+)?(дн\w*|недел\w*|месяц\w*)(?!\w)"#,
        ignoreCase: true)
}
