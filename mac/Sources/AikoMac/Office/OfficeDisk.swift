import AikoKit
import Foundation

/// The Office of one environment on the disk, as the window reads and changes it: office.json and
/// archive.json in its folder, under the gate of office.json that the bridges of every session take
/// too, and the daily copies in backups/. The rules are in AikoKit; this only reads, writes and
/// copies. The window part of src/Shared/OfficeDisk.cs, the twin of the bridge's OfficeDisk.swift,
/// which the app cannot link.
enum OfficeDisk {
    /// The Office as it is now, with focus brought to today. Nothing is written.
    static func read(_ folder: String, _ today: DateOnly) throws -> OfficeBook {
        var book = try readRaw(folder).book
        book.office = OfficeDay.roll(book.office, today)
        return book
    }

    /// One change made to what the files hold now. The files are written only when the change gave
    /// a different text; a spoiled file is kept as .bad before it is written over.
    static func change<T>(_ folder: String, _ today: DateOnly, _ change: (OfficeBook) -> (OfficeBook, T)) throws -> T {
        let officePath = OfficeFolders.officePath(.macOS, folder)
        let archivePath = OfficeFolders.archivePath(.macOS, folder)
        return try LockedFile.withLock(officePath) {
            let before = try readRaw(folder)
            var rolled = before.book
            rolled.office = OfficeDay.roll(before.book.office, today)
            let (after, result) = change(rolled)

            try writeIfChanged(officePath, OfficeFile.write(before.book.office), OfficeFile.write(after.office), before.officeSpoiled)
            try writeIfChanged(archivePath, OfficeFile.write(before.book.archive), OfficeFile.write(after.archive), before.archiveSpoiled)
            return result
        }
    }

    /// Makes today's copy once and removes the copies older than 30 days.
    static func backup(_ folder: String, _ today: DateOnly) throws {
        let files = FileManager.default
        let backups = OfficeFolders.backupsPath(.macOS, folder)
        let officePath = OfficeFolders.officePath(.macOS, folder)
        guard files.fileExists(atPath: officePath) else {
            return
        }

        try files.createDirectory(atPath: backups, withIntermediateDirectories: true)
        let plan = OfficeBackups.plan(try files.contentsOfDirectory(atPath: backups), today)
        if plan.makeToday {
            try LockedFile.withLock(officePath) {
                try copyIfThere(officePath, (backups as NSString).appendingPathComponent(OfficeBackups.officeName(today)))
                try copyIfThere(
                    OfficeFolders.archivePath(.macOS, folder),
                    (backups as NSString).appendingPathComponent(OfficeBackups.archiveName(today)))
            }
        }

        for name in plan.remove {
            try files.removeItem(atPath: (backups as NSString).appendingPathComponent(name))
        }
    }

    /// The copies that can be brought back, newest first.
    static func backups(_ folder: String) -> [OfficeBackup] {
        let names = (try? FileManager.default.contentsOfDirectory(atPath: OfficeFolders.backupsPath(.macOS, folder))) ?? []
        return OfficeBackups.available(names)
    }

    /// Brings the Office back from a copy. Today's copy is made first, so the Office as it was
    /// before the restore can be brought back too.
    static func restore(_ folder: String, _ backup: OfficeBackup, _ today: DateOnly) throws {
        try self.backup(folder, today)
        let backups = OfficeFolders.backupsPath(.macOS, folder)
        let officePath = OfficeFolders.officePath(.macOS, folder)
        try LockedFile.withLock(officePath) {
            guard let office = try LockedFile.read((backups as NSString).appendingPathComponent(backup.officeName)) else {
                throw LockedFile.Failed.read
            }

            let archive = try backup.archiveName.flatMap { try LockedFile.read((backups as NSString).appendingPathComponent($0)) }
            try LockedFile.write(officePath, office, keepBadFile: false)
            try LockedFile.write(
                OfficeFolders.archivePath(.macOS, folder), archive ?? OfficeFile.write(OfficeArchive.empty), keepBadFile: false)
        }
    }

    /// When a copy was made: the file is new when it is made, so its creation time says it.
    static func madeAt(_ folder: String, _ backup: OfficeBackup) -> Date? {
        let path = (OfficeFolders.backupsPath(.macOS, folder) as NSString).appendingPathComponent(backup.officeName)
        return (try? FileManager.default.attributesOfItem(atPath: path))?[.creationDate] as? Date
    }

    /// The number of cards in a copy, or nil when it cannot be read.
    static func cardsIn(_ folder: String, _ backup: OfficeBackup) -> Int? {
        let path = (OfficeFolders.backupsPath(.macOS, folder) as NSString).appendingPathComponent(backup.officeName)
        return (try? LockedFile.read(path)).flatMap { $0 }.map { OfficeFile.readOffice($0).value.cards.count }
    }

    private static func copyIfThere(_ from: String, _ to: String) throws {
        let files = FileManager.default
        guard files.fileExists(atPath: from) else {
            return
        }

        if files.fileExists(atPath: to) {
            try files.removeItem(atPath: to)
        }
        try files.copyItem(atPath: from, toPath: to)
        // copyItem keeps the dates of the source, so the copy of the day said the time the Office
        // was first made. The copy gets its own time: madeAt reads it in the settings.
        let now = Date()
        try? files.setAttributes([.creationDate: now, .modificationDate: now], ofItemAtPath: to)
    }

    private struct Raw {
        let book: OfficeBook
        let officeSpoiled: Bool
        let archiveSpoiled: Bool
    }

    /// A file that is there and cannot be read throws: "no file" would let the next change write an
    /// empty Office over it.
    private static func readRaw(_ folder: String) throws -> Raw {
        let office = OfficeFile.readOffice(try LockedFile.read(OfficeFolders.officePath(.macOS, folder)))
        let archive = OfficeFile.readArchive(try LockedFile.read(OfficeFolders.archivePath(.macOS, folder)))
        return Raw(book: OfficeBook(office.value, archive.value), officeSpoiled: office.spoiled, archiveSpoiled: archive.spoiled)
    }

    private static func writeIfChanged(_ path: String, _ before: String, _ after: String, _ spoiled: Bool) throws {
        if before != after {
            try LockedFile.write(path, after, keepBadFile: spoiled)
        }
    }
}
