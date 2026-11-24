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

/// A copy of the Office and its archive from one day.
public struct OfficeBackup: Sendable, Equatable {
    public let day: DateOnly
    public let officeName: String
    public let archiveName: String?

    public init(_ day: DateOnly, _ officeName: String, _ archiveName: String?) {
        self.day = day
        self.officeName = officeName
        self.archiveName = archiveName
    }
}

/// A copy of the Office is made once a day and kept for 30 days; any of them can be brought back.
/// The names carry the day, so the rule needs only the list of names, not the disk.
public enum OfficeBackups {
    public static let keepDays = 30

    private static let officePrefix = "office-"
    private static let archivePrefix = "archive-"
    private static let fileExtension = ".json"

    public static func officeName(_ day: DateOnly) -> String {
        officePrefix + day.text + fileExtension
    }

    public static func archiveName(_ day: DateOnly) -> String {
        archivePrefix + day.text + fileExtension
    }

    public static func plan(_ names: [String], _ today: DateOnly) -> OfficeBackupPlan {
        let oldest = today.addingDays(-(keepDays - 1))
        let remove = names.filter { name in dayOf(name).map { $0 < oldest } ?? false }
        return OfficeBackupPlan(makeToday: !names.contains(officeName(today)), remove: remove)
    }

    /// The copies that can be brought back, newest first.
    public static func available(_ names: [String]) -> [OfficeBackup] {
        let days = Set(names.filter { hasPrefix($0, officePrefix) }.compactMap(dayOf))
        return days.sorted(by: >).map { day in
            let archive = archiveName(day)
            return OfficeBackup(day, officeName(day), names.contains { $0.sameIgnoringCase(archive) } ? archive : nil)
        }
    }

    /// The day in a name of a copy, or nil for any other file.
    public static func dayOf(_ name: String) -> DateOnly? {
        let units = Array(name.utf16)
        guard let prefix = [officePrefix, archivePrefix].first(where: { hasPrefix(name, $0) }),
              units.count >= prefix.unitCount + fileExtension.unitCount,
              text(units.suffix(fileExtension.unitCount)).sameIgnoringCase(fileExtension) else {
            return nil
        }

        return MemoryFile.day(text(units[prefix.unitCount..<(units.count - fileExtension.unitCount)]))
    }

    /// StartsWith with OrdinalIgnoreCase.
    private static func hasPrefix(_ name: String, _ prefix: String) -> Bool {
        text(name.utf16.prefix(prefix.unitCount)).sameIgnoringCase(prefix)
    }

    private static func text<Units: Collection>(_ units: Units) -> String where Units.Element == UInt16 {
        String(decoding: units, as: UTF16.self)
    }
}
