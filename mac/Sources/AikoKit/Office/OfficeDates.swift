import Foundation

/// A value for a text of strings.json: words, or a day that the text formats itself.
public enum DatedValue: Sendable, Equatable {
    case text(String)
    case day(DateOnly)
}

/// The days and months of the Office screens in the language of the window, as Windows writes them
/// (CultureInfo of OfficeLook.cs). A text of strings.json may carry a .NET date format after its
/// number, such as "{1:ddd, d MMMM}"; this fills it with the same words .NET gives: in Russian a
/// month next to a day number is in the genitive ("24 ноября"), a month alone is not ("ноябрь").
public enum OfficeDates {
    public static func locale(_ language: StringLanguage) -> Locale {
        Locale(identifier: language == .russian ? "ru_RU" : "en_US")
    }

    /// Fills "{0}" and "{0:format}" with the values. A number with no value stays as it is.
    public static func fill(_ text: String, _ values: [DatedValue], _ language: StringLanguage) -> String {
        var result = ""
        var rest = Substring(text)
        while let open = rest.firstIndex(of: "{") {
            result += rest[..<open]
            guard let close = rest[open...].firstIndex(of: "}") else {
                break
            }

            let inside = rest[rest.index(after: open)..<close]
            let parts = inside.split(separator: ":", maxSplits: 1, omittingEmptySubsequences: false)
            if let index = Int(parts[0]), values.indices.contains(index) {
                result += word(values[index], parts.count > 1 ? String(parts[1]) : nil, language)
            } else {
                result += rest[open...close]
            }
            rest = rest[rest.index(after: close)...]
        }

        return result + rest
    }

    /// A day in a .NET custom format: "ddd, d MMMM" gives "вт, 24 ноября" and "Tue, November 24".
    public static func format(_ day: DateOnly, _ pattern: String, _ language: StringLanguage) -> String {
        // .NET writes the Russian days in lower case ("вт"), ICU in capitals ("Вт"): the day goes in
        // as a quoted word.
        let weekday = { (letters: String) in
            let name = icuFormat(day, letters, language)
            return "'" + (language == .russian ? name.lowercased() : name) + "'"
        }
        return icuFormat(day, icuPattern(pattern, weekday: weekday), language)
    }

    /// The name of a month of the roadmap ("2026-10"): "октября" after "с", "октябрь" after "на".
    /// A text that is not a month stays as it is.
    public static func monthName(_ month: String, genitive: Bool, _ language: StringLanguage) -> String {
        guard let day = MemoryFile.day(month + "-01") else {
            return month
        }

        return icuFormat(day, genitive ? "MMMM" : "LLLL", language)
    }

    /// The .NET letters turned into the letters of ICU. A month without a day number is the
    /// stand-alone form, as .NET picks the nominative then.
    static func icuPattern(_ pattern: String, weekday: (String) -> String = { $0 }) -> String {
        let withDay = runs(pattern).contains { $0.letter == "d" && $0.count <= 2 }
        return runs(pattern).map { run -> String in
            switch run.letter {
            case "d" where run.count >= 4: return weekday("EEEE")
            case "d" where run.count == 3: return weekday("EEE")
            case "M" where run.count >= 3: return String(repeating: withDay ? "M" : "L", count: run.count)
            case "t": return "a"
            case "d", "M", "y", "H", "h", "m", "s": return String(repeating: run.letter, count: run.count)
            default:
                return run.letter.isLetter ? "'\(String(repeating: run.letter, count: run.count))'"
                    : String(repeating: run.letter, count: run.count)
            }
        }.joined()
    }

    private static func runs(_ pattern: String) -> [(letter: Character, count: Int)] {
        var runs: [(letter: Character, count: Int)] = []
        for letter in pattern {
            if let last = runs.last, last.letter == letter {
                runs[runs.count - 1].count += 1
            } else {
                runs.append((letter, 1))
            }
        }
        return runs
    }

    private static func word(_ value: DatedValue, _ pattern: String?, _ language: StringLanguage) -> String {
        switch value {
        case .text(let text): return text
        case .day(let day): return format(day, pattern ?? "d", language)
        }
    }

    private static func icuFormat(_ day: DateOnly, _ pattern: String, _ language: StringLanguage) -> String {
        let formatter = DateFormatter()
        formatter.locale = locale(language)
        formatter.calendar = Calendar(identifier: .gregorian)
        formatter.timeZone = TimeZone(secondsFromGMT: 0)
        formatter.dateFormat = pattern
        return formatter.string(from: Date(timeIntervalSince1970: TimeInterval(day.daysSinceEpoch) * 86_400))
    }
}
