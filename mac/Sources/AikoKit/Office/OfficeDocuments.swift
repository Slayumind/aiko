import Foundation

/// The folder a session for a card or a release starts in. On Windows it is in TerminalHost.Office.cs.
public enum OfficeDocuments {
    /// A session for a card or a release starts in the first folder of its deck, or in the Office
    /// folder when the deck has none (D-481).
    public static func sessionFolder(_ office: OfficeData, deck: String?, officeFolder: String) -> String {
        deck.flatMap { office.findDeck($0)?.folders.first } ?? officeFolder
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
