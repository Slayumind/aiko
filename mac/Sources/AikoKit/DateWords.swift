import Foundation

/// Dates as words in the language of the window, not of macOS (D-609): one place for the name of a
/// month inside a line and for «6 декабря», "December 6". The names come from OfficeCalendar. The
/// twin of DateWords.cs.
public enum DateWords {
    private static var russian: Bool { Strings.language == .russian }

    /// The name of a month inside a line, as each language writes it: «декабрь», "December".
    public static func month(_ month: Int) -> String {
        OfficeCalendar.monthName(month, genitive: false, russian: russian)
    }

    /// The month of a roadmap key such as "2026-12", or nil when the key is not a month.
    public static func month(_ key: String?) -> String? {
        guard let key, let day = MemoryFile.day(key + "-01") else { return nil }
        return month(day.month)
    }

    /// Three letters of a month in both languages: «дек», "Dec".
    public static func shortMonth(_ month: Int) -> String {
        String(self.month(month).prefix(3))
    }

    /// The day and three letters of the month, for a narrow column: «23 ноя», "Nov 23".
    public static func shortDay(_ day: DateOnly) -> String {
        let month = shortMonth(day.month)
        return russian ? "\(day.day) \(month)" : "\(month) \(day.day)"
    }

    /// The time of day on the clock of the moment: «16:20», "4:20 PM".
    public static func time(_ at: OfficeMoment) -> String {
        OfficeCalendar.time(at, on: at, russian: russian)
    }

    /// Two days of one stretch, the month once when it is the same: «7–13 декабря», "December 7–13",
    /// «30 ноября – 6 декабря», "November 30 – December 6".
    public static func days(_ first: DateOnly, _ last: DateOnly) -> String {
        if first.year != last.year || first.month != last.month {
            return dayMonth(first) + " – " + dayMonth(last)
        }

        return russian ? "\(first.day)–" + dayMonth(last) : dayMonth(first) + "–\(last.day)"
    }

    /// The day and the month: «6 декабря», "December 6".
    public static func dayMonth(_ day: DateOnly) -> String {
        OfficeCalendar.dayMonth(day, russian: russian)
    }
}
