import Foundation

// Small helpers the Office files share. They give Swift the few things C# has built in and the
// Office core leans on: `with` for a changed copy of a record, Trim and IsNullOrWhiteSpace,
// OrdinalIgnoreCase, the stable order of OrderBy, the calendar steps of DateOnly and regular
// expressions over UTF-16 text, as .NET reads them.

/// A value the Office changes as a copy, like a C# record.
protocol OfficeRecord {}

extension OfficeRecord {
    /// A copy with some fields changed, like `record with { … }`.
    func with(_ change: (inout Self) -> Void) -> Self {
        var copy = self
        change(&copy)
        return copy
    }
}

extension String {
    /// string.Trim: white space at both ends, line breaks included.
    var trimmedText: String { trimmingCharacters(in: .whitespacesAndNewlines) }

    /// string.IsNullOrWhiteSpace for a text that is there.
    var isBlankText: Bool { trimmedText.isEmpty }

    /// StringComparison.OrdinalIgnoreCase.
    func sameIgnoringCase(_ other: String) -> Bool {
        caseInsensitiveCompare(other) == .orderedSame
    }

    /// string.Length: UTF-16 units.
    var unitCount: Int { utf16.count }

    /// int.TryParse: a whole number of the 32 bits of an int, with a sign or not, white space
    /// around it allowed.
    var integerValue: Int? {
        guard let value = Int32(trimmedText) else { return nil }
        return Int(value)
    }
}

extension Optional where Wrapped == String {
    /// string.IsNullOrWhiteSpace.
    var isBlankText: Bool { self?.isBlankText ?? true }
}

extension Array {
    /// OrderBy and ThenBy: elements that compare the same keep the order they came in.
    func stableSorted(by areInIncreasingOrder: (Element, Element) -> Bool) -> [Element] {
        enumerated()
            .sorted { left, right in
                if areInIncreasingOrder(left.element, right.element) { return true }
                if areInIncreasingOrder(right.element, left.element) { return false }
                return left.offset < right.offset
            }
            .map(\.element)
    }
}

extension DateOnly {
    /// DateOnly.MinValue: the day of a card that was archived without a date.
    public static let minValue = DateOnly(1, 1, 1)

    public func addingDays(_ days: Int) -> DateOnly {
        DateOnly.fromDaysSinceEpoch(daysSinceEpoch + days)
    }

    /// DateOnly.AddMonths: a day the new month does not have becomes its last day.
    public func addingMonths(_ months: Int) -> DateOnly {
        let index = year * 12 + (month - 1) + months
        let newYear = index / 12
        let newMonth = index % 12 + 1
        let first = DateOnly(newYear, newMonth, 1)
        let next = newMonth == 12 ? DateOnly(newYear + 1, 1, 1) : DateOnly(newYear, newMonth + 1, 1)
        return DateOnly(newYear, newMonth, min(day, next.daysSinceEpoch - first.daysSinceEpoch))
    }

    /// "2026-11-23".
    var text: String { MemoryFile.written(self) }
}

/// A regular expression over the UTF-16 units of a text, the units .NET counts in.
struct OfficeRegex: Sendable {
    private let expression: NSRegularExpression

    /// The dot of .NET takes every character but a line feed, a lone carriage return too; the dot
    /// of ICU stops at both. The patterns that run on one line at a time ask for the .NET dot with `oneLine`.
    init(_ pattern: String, ignoreCase: Bool = false, oneLine: Bool = false) {
        var options: NSRegularExpression.Options = []
        if ignoreCase { options.insert(.caseInsensitive) }
        if oneLine { options.insert(.dotMatchesLineSeparators) }

        // The patterns are constants of this core: a broken one is a bug, found by the first test.
        expression = try! NSRegularExpression(pattern: pattern, options: options)
    }

    func matches(_ text: String) -> Bool {
        firstMatch(text) != nil
    }

    func firstMatch(_ text: String) -> NSTextCheckingResult? {
        expression.firstMatch(in: text, range: NSRange(location: 0, length: text.unitCount))
    }

    func count(_ text: String) -> Int {
        expression.numberOfMatches(in: text, range: NSRange(location: 0, length: text.unitCount))
    }

    /// The text of a named group, or nil when the group took no part in the match.
    static func group(_ match: NSTextCheckingResult, _ name: String, in text: String) -> String? {
        let range = match.range(withName: name)
        return range.location == NSNotFound ? nil : (text as NSString).substring(with: range)
    }
}
