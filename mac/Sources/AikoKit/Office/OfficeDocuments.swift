import Foundation

/// What the windows of a card and a release decide that is not a rule of the Office: the prose of a
/// description without its checklist, the cards of a release in their order, the folder a session
/// for a card or a release starts in, and the month a release was moved from. On Windows these live
/// in OfficeCardPage.cs, OfficeReleasePage.cs, OfficeLook.cs and TerminalHost.Office.cs.
public enum OfficeDocuments {
    private static let itemLine = OfficeRegex(#"^\s*[-*]\s\[[ xX]\]"#, oneLine: true)

    /// The description without its checklist lines: those are drawn as the checklist.
    public static func prose(_ description: String) -> String {
        lines(description).filter { !itemLine.matches($0) }.joined(separator: "\n").trimmedText
    }

    /// The new prose with the checklist lines after it, as they were.
    public static func withChecklist(_ prose: String, _ description: String) -> String {
        let items = lines(description).filter { itemLine.matches($0) }
        let text = prose.trimmedText
        if items.isEmpty {
            return text
        }

        return (text.isEmpty ? "" : text + "\n\n") + items.joined(separator: "\n")
    }

    /// The cards of a release: To do first, then Backlog, then Done, each in its place in the deck.
    public static func releaseCards(_ office: OfficeData, _ release: Int) -> [OfficeCard] {
        func rank(_ status: CardStatus) -> Int {
            switch status {
            case .todo: return 0
            case .backlog: return 1
            case .done: return 2
            }
        }

        return office.cards
            .filter { $0.release == release }
            .enumerated()
            .sorted { left, right in
                let (a, b) = (left.element, right.element)
                if rank(a.status) != rank(b.status) { return rank(a.status) < rank(b.status) }
                if a.position != b.position { return a.position < b.position }
                return left.offset < right.offset
            }
            .map(\.element)
    }

    /// A session for a card or a release starts in the first folder of its deck, or in the Office
    /// folder when the deck has none (D-481).
    public static func sessionFolder(_ office: OfficeData, deck: String?, officeFolder: String) -> String {
        deck.flatMap { office.findDeck($0)?.folders.first } ?? officeFolder
    }

    /// The month ("2026-10") a release is shown as moved from: the month of a promise that is over,
    /// or the month of its last move. Nil when it was never moved.
    public static func movedFrom(_ release: OfficeRelease, _ today: DateOnly) -> String? {
        OfficeReleases.isOverdue(release, today) ? release.month : release.moves.last?.from
    }

    private static func lines(_ description: String) -> [String] {
        description.replacingOccurrences(of: "\r\n", with: "\n")
            .split(separator: "\n", omittingEmptySubsequences: false)
            .map(String.init)
    }
}

/// The dates of the Office windows in words, in Russian or in English whatever the system says, as
/// OfficeLook.Culture on Windows: month names, "23 ноября" or "November 23", the time of a comment.
/// The language is given, not read, so the words can be tested without the setting of the app.
public enum OfficeCalendar {
    private static let english = [
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December",
    ]

    private static let russian = [
        "январь", "февраль", "март", "апрель", "май", "июнь",
        "июль", "август", "сентябрь", "октябрь", "ноябрь", "декабрь",
    ]

    /// After "с" and in a date: "октября".
    private static let russianGenitive = [
        "января", "февраля", "марта", "апреля", "мая", "июня",
        "июля", "августа", "сентября", "октября", "ноября", "декабря",
    ]

    /// The name of a month, 1 to 12: "ноябрь" after "на", "ноября" after "с" when genitive.
    public static func monthName(_ month: Int, genitive: Bool, russian: Bool) -> String {
        let index = min(max(month, 1), 12) - 1
        if !russian {
            return english[index]
        }

        return genitive ? russianGenitive[index] : self.russian[index]
    }

    /// The name of a month of the roadmap ("2026-10"). A text that is not a month stays as it is.
    public static func monthName(_ month: String, genitive: Bool, russian: Bool) -> String {
        let parts = month.split(separator: "-")
        guard parts.count == 2, let number = Int(parts[1]), (1...12).contains(number) else {
            return month
        }

        return monthName(number, genitive: genitive, russian: russian)
    }

    /// "23 ноября" or "November 23".
    public static func dayMonth(_ date: DateOnly, russian: Bool) -> String {
        let month = monthName(date.month, genitive: true, russian: russian)
        return russian ? "\(date.day) \(month)" : "\(month) \(date.day)"
    }

    /// The short day of the week, as .NET writes "ddd": "вт" or "Tue".
    public static func weekday(_ date: DateOnly, russian: Bool) -> String {
        let names = russian ? ["пн", "вт", "ср", "чт", "пт", "сб", "вс"] : ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"]
        return names[date.isoWeekday - 1]
    }

    /// A day of Focus: "вт, 24 ноября" or "Tue, November 24".
    public static func weekdayDayMonth(_ date: DateOnly, russian: Bool) -> String {
        weekday(date, russian: russian) + ", " + dayMonth(date, russian: russian)
    }

    /// A month of the archive: "ноябрь 2026" or "November 2026".
    public static func monthYear(_ date: DateOnly, russian: Bool) -> String {
        "\(monthName(date.month, genitive: false, russian: russian)) \(date.year)"
    }

    /// The day a card was archived: "03.10" or "Oct 3".
    public static func shortDay(_ date: DateOnly, russian: Bool) -> String {
        guard !russian else {
            return (date.day < 10 ? "0" : "") + "\(date.day)." + (date.month < 10 ? "0" : "") + "\(date.month)"
        }

        return "\(english[min(max(date.month, 1), 12) - 1].prefix(3)) \(date.day)"
    }

    /// The time of a moment on the clock of now: "19:22" or "7:22 PM".
    public static func time(_ at: OfficeMoment, on now: OfficeMoment, russian: Bool) -> String {
        let local = OfficeMoment(ticks: at.ticks, offsetMinutes: now.offsetMinutes)
        let minute = local.minute < 10 ? "0\(local.minute)" : "\(local.minute)"
        if russian {
            return (local.hour < 10 ? "0\(local.hour)" : "\(local.hour)") + ":" + minute
        }

        let hour = local.hour % 12 == 0 ? 12 : local.hour % 12
        return "\(hour):\(minute) \(local.hour < 12 ? "AM" : "PM")"
    }

    /// How many days of the clock of now lie between a moment and now: 0 today, 1 yesterday.
    public static func daysAgo(_ at: OfficeMoment, _ now: OfficeMoment) -> Int {
        now.day.daysSinceEpoch - OfficeMoment(ticks: at.ticks, offsetMinutes: now.offsetMinutes).day.daysSinceEpoch
    }

    /// The day of a moment on the clock of now.
    public static func day(_ at: OfficeMoment, on now: OfficeMoment) -> DateOnly {
        OfficeMoment(ticks: at.ticks, offsetMinutes: now.offsetMinutes).day
    }

    /// Fills "{0}" and "{0:MMMM}" alike: the strings are shared with Windows, which formats the date
    /// itself; here the words come ready.
    public static func fill(_ format: String, _ words: [String]) -> String {
        var filled = format
        for (index, word) in words.enumerated() {
            filled = filled.replacingOccurrences(
                of: #"\{\#(index)(:[^}]*)?\}"#, with: NSRegularExpression.escapedTemplate(for: word), options: .regularExpression)
        }

        return filled
    }
}
