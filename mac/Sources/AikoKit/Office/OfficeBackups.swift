import Foundation

/// What to do with the copies of the Office today: make one or not, and which old ones to remove.
public struct OfficeBackupPlan: Sendable, Equatable {
    public let makeToday: Bool
    public let remove: [String]

    public init(makeToday: Bool, remove: [String]) {
        self.makeToday = makeToday
        self.remove = remove
    }
}

/// A copy of the Office and its archive from one day. beforeRestore is 0 for the daily copy, and
/// 1, 2… for the copies made on that day just before a restore.
public struct OfficeBackup: Sendable, Equatable {
    public let day: DateOnly
    public let officeName: String
    public let archiveName: String?
    public let beforeRestore: Int

    public init(_ day: DateOnly, _ officeName: String, _ archiveName: String?, beforeRestore: Int = 0) {
        self.day = day
        self.officeName = officeName
        self.archiveName = archiveName
        self.beforeRestore = beforeRestore
    }
}

/// A copy of the Office is made once a day and kept for 30 days; any of them can be brought back.
/// A restore first keeps the Office as it was in a copy of its own, so the work of the day is never
/// lost. The names carry the day, so the rule needs only the list of names, not the disk.
public enum OfficeBackups {
    public static let keepDays = 30

    private static let officePrefix = "office-"
    private static let archivePrefix = "archive-"
    private static let beforeRestoreMark = "-before-restore-"
    private static let fileExtension = ".json"
    private static let dayLength = 10

    public static func officeName(_ day: DateOnly, beforeRestore: Int = 0) -> String {
        officePrefix + middle(day, beforeRestore) + fileExtension
    }

    public static func archiveName(_ day: DateOnly, beforeRestore: Int = 0) -> String {
        archivePrefix + middle(day, beforeRestore) + fileExtension
    }

    public static func plan(_ names: [String], _ today: DateOnly) -> OfficeBackupPlan {
        let oldest = today.addingDays(-(keepDays - 1))
        let remove = names.filter { name in dayOf(name).map { $0 < oldest } ?? false }
        return OfficeBackupPlan(makeToday: !names.contains(officeName(today)), remove: remove)
    }

    /// The copy to make today before a restore: the next number after the copies already there.
    public static func beforeRestore(_ names: [String], _ today: DateOnly) -> OfficeBackup {
        let number = (names.compactMap(parse).filter { $0.office && $0.day == today }.map(\.beforeRestore).max() ?? 0) + 1
        return OfficeBackup(
            today, officeName(today, beforeRestore: number), archiveName(today, beforeRestore: number), beforeRestore: number)
    }

    /// The copies that can be brought back, newest first: on one day the copies made before a
    /// restore come before the daily copy, which was made first.
    public static func available(_ names: [String]) -> [OfficeBackup] {
        var seen: [(day: DateOnly, number: Int)] = []
        for copy in names.compactMap(parse) where copy.office && !seen.contains(where: { $0 == (copy.day, copy.beforeRestore) }) {
            seen.append((copy.day, copy.beforeRestore))
        }

        return seen.sorted { ($0.day, $0.number) > ($1.day, $1.number) }.map { copy in
            let archive = archiveName(copy.day, beforeRestore: copy.number)
            return OfficeBackup(
                copy.day, officeName(copy.day, beforeRestore: copy.number),
                names.contains { $0.sameIgnoringCase(archive) } ? archive : nil, beforeRestore: copy.number)
        }
    }

    /// The day in a name of a copy, or nil for any other file.
    public static func dayOf(_ name: String) -> DateOnly? {
        parse(name)?.day
    }

    private static func middle(_ day: DateOnly, _ beforeRestore: Int) -> String {
        day.text + (beforeRestore > 0 ? beforeRestoreMark + String(beforeRestore) : "")
    }

    /// "office-2026-11-24.json" or "archive-2026-11-24-before-restore-2.json"; nil for any other file.
    private static func parse(_ name: String) -> (office: Bool, day: DateOnly, beforeRestore: Int)? {
        let units = Array(name.utf16)
        let office = hasPrefix(name, officePrefix)
        guard let prefix = office ? officePrefix : hasPrefix(name, archivePrefix) ? archivePrefix : nil,
              units.count >= prefix.unitCount + dayLength + fileExtension.unitCount,
              text(units.suffix(fileExtension.unitCount)).sameIgnoringCase(fileExtension) else {
            return nil
        }

        let middle = Array(units[prefix.unitCount..<(units.count - fileExtension.unitCount)])
        guard let day = MemoryFile.day(text(middle.prefix(dayLength))) else {
            return nil
        }

        let rest = text(middle.dropFirst(dayLength))
        if rest.isEmpty {
            return (office, day, 0)
        }

        let mark = Array(beforeRestoreMark.utf16)
        let digits = text(rest.utf16.dropFirst(mark.count))
        guard text(rest.utf16.prefix(mark.count)).sameIgnoringCase(beforeRestoreMark), !digits.isEmpty,
              digits.utf16.allSatisfy({ (48...57).contains($0) }), let number = Int(digits), number > 0 else {
            return nil
        }

        return (office, day, number)
    }

    /// StartsWith with OrdinalIgnoreCase.
    private static func hasPrefix(_ name: String, _ prefix: String) -> Bool {
        text(name.utf16.prefix(prefix.unitCount)).sameIgnoringCase(prefix)
    }

    private static func text<Units: Collection>(_ units: Units) -> String where Units.Element == UInt16 {
        String(decoding: units, as: UTF16.self)
    }
}
