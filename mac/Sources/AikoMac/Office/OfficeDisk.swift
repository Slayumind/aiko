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
        try readChecked(folder, today).book
    }

    /// The read of the window: the Office, and the name of a file that could not be read as an
    /// Office (office.json or archive.json), which reads as empty.
    static func readChecked(_ folder: String, _ today: DateOnly) throws -> (book: OfficeBook, spoiled: String?) {
        let raw = try readRaw(folder)
        var book = raw.book
        book.office = OfficeDay.roll(book.office, today)
        return (book, raw.spoiledName)
    }

    /// The Offices of the other environments, only read, for the count of both environments
    /// (D-491). One rule for every caller, the twin of OfficeDisk.ReadOthers: an environment whose
    /// office.json is not there, cannot be read or is spoiled is skipped, so it adds neither cards
    /// nor a norm.
    static func readOthers(_ others: [AikoEnvironment], _ today: DateOnly) -> [DayPlanOffice] {
        others.compactMap { other in
            other.officeFolder.flatMap { readOther($0, today) }.map { DayPlanOffice(other.name, $0, here: false) }
        }
    }

    /// One Office of another environment by the rule of readOthers, or nil when it is skipped.
    static func readOther(_ folder: String, _ today: DateOnly) -> OfficeData? {
        guard let text = try? LockedFile.read(OfficeFolders.officePath(.macOS, folder)) else {
            return nil
        }

        let office = OfficeFile.readOffice(text)
        return office.spoiled ? nil : OfficeDay.roll(office.value, today)
    }

    /// One change made to what the files hold now. The change learns which file could not be read
    /// as an Office, or nil. The files are written only when the change asks for it
    /// (OfficeFile.needsWrite); a spoiled file is copied under a .bad name before it is written
    /// over. The first write of a day makes the daily copy first. The files go in the order of
    /// OfficeArchiving.archiveFirst.
    static func change<T>(
        _ folder: String, _ today: DateOnly, _ change: (OfficeBook, String?) -> (OfficeBook, T)
    ) throws -> T {
        let officePath = OfficeFolders.officePath(.macOS, folder)
        let archivePath = OfficeFolders.archivePath(.macOS, folder)
        return try LockedFile.withLock(officePath) {
            let before = try readRaw(folder)
            var rolled = before.book
            rolled.office = OfficeDay.roll(before.book.office, today)
            var (after, result) = change(rolled, before.spoiledName)

            // Every write keeps the history of the links of sessions (D-611).
            after.office = SessionHistory.follow(rolled.office, after.office, OfficeMoment.now())

            let office = Write(
                path: officePath, text: OfficeFile.write(after.office), spoiled: before.officeSpoiled,
                needed: OfficeFile.needsWrite(
                    OfficeFile.write(before.book.office), OfficeFile.write(rolled.office), OfficeFile.write(after.office),
                    spoiled: before.officeSpoiled))
            let archiveBefore = OfficeFile.write(before.book.archive)
            let archive = Write(
                path: archivePath, text: OfficeFile.write(after.archive), spoiled: before.archiveSpoiled,
                needed: OfficeFile.needsWrite(
                    archiveBefore, archiveBefore, OfficeFile.write(after.archive), spoiled: before.archiveSpoiled))
            if office.needed || archive.needed {
                try copyToday(folder, today)
                try writeInOrder(
                    OfficeArchiving.archiveFirst(before.book.archive, after.archive) ? [archive, office] : [office, archive])
            }

            return result
        }
    }

    /// Makes today's copy once and removes the copies older than 30 days. The app calls it when it
    /// starts; the first change of a day does the same under its own lock.
    static func backup(_ folder: String, _ today: DateOnly) throws {
        try LockedFile.withLock(OfficeFolders.officePath(.macOS, folder)) {
            try copyToday(folder, today)
        }
    }

    /// The copies that can be brought back, newest first.
    static func backups(_ folder: String) -> [OfficeBackup] {
        let names = (try? FileManager.default.contentsOfDirectory(atPath: OfficeFolders.backupsPath(.macOS, folder))) ?? []
        return OfficeBackups.available(names)
    }

    /// Brings the Office back from a copy. The Office as it is now is copied first into a copy of
    /// its own, so the work of the day can be brought back too.
    static func restore(_ folder: String, _ backup: OfficeBackup, _ today: DateOnly) throws {
        let files = FileManager.default
        let backups = OfficeFolders.backupsPath(.macOS, folder)
        let officePath = OfficeFolders.officePath(.macOS, folder)
        let archivePath = OfficeFolders.archivePath(.macOS, folder)
        try LockedFile.withLock(officePath) {
            guard let office = try LockedFile.read((backups as NSString).appendingPathComponent(backup.officeName)) else {
                throw LockedFile.Failed.read
            }

            let archive = try backup.archiveName.flatMap { try LockedFile.read((backups as NSString).appendingPathComponent($0)) }
            if files.fileExists(atPath: officePath) || files.fileExists(atPath: archivePath) {
                try files.createDirectory(atPath: backups, withIntermediateDirectories: true)
                let kept = OfficeBackups.beforeRestore(try files.contentsOfDirectory(atPath: backups), today)
                try copyIfThere(officePath, (backups as NSString).appendingPathComponent(kept.officeName))
                try copyIfThere(archivePath, (backups as NSString).appendingPathComponent(kept.archiveName ?? ""))
            }

            try LockedFile.write(officePath, office, keepBadFile: false)
            try LockedFile.write(archivePath, archive ?? OfficeFile.write(OfficeArchive.empty), keepBadFile: false)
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

    /// Today's copy, when there is none yet, and the clean-up of the old ones. The caller holds the lock.
    private static func copyToday(_ folder: String, _ today: DateOnly) throws {
        let files = FileManager.default
        let backups = OfficeFolders.backupsPath(.macOS, folder)
        let officePath = OfficeFolders.officePath(.macOS, folder)
        guard files.fileExists(atPath: officePath) else {
            return
        }

        try files.createDirectory(atPath: backups, withIntermediateDirectories: true)
        let plan = OfficeBackups.plan(try files.contentsOfDirectory(atPath: backups), today)
        if plan.makeToday {
            try copyIfThere(officePath, (backups as NSString).appendingPathComponent(OfficeBackups.officeName(today)))
            try copyIfThere(
                OfficeFolders.archivePath(.macOS, folder),
                (backups as NSString).appendingPathComponent(OfficeBackups.archiveName(today)))
        }

        for name in plan.remove {
            try files.removeItem(atPath: (backups as NSString).appendingPathComponent(name))
        }
    }

    /// One file a change writes: the path, the text, whether what lies there now is spoiled, and
    /// whether it is written at all.
    private struct Write {
        let path: String
        let text: String
        let spoiled: Bool
        let needed: Bool
    }

    /// The first file, then the second. When the second fails after the first was written, the
    /// caller learns which one is on the disk.
    private static func writeInOrder(_ writes: [Write]) throws {
        var written: String?
        for write in writes where write.needed {
            do {
                if write.spoiled && FileManager.default.fileExists(atPath: write.path) {
                    let folder = (write.path as NSString).deletingLastPathComponent
                    let names = try FileManager.default.contentsOfDirectory(atPath: folder)
                    let bad = (folder as NSString).appendingPathComponent(
                        OfficeFile.badName((write.path as NSString).lastPathComponent, names))
                    // A copy, not a move: when the write below fails, office.json is still there.
                    try FileManager.default.copyItem(atPath: write.path, toPath: bad)
                }

                try LockedFile.write(write.path, write.text, keepBadFile: false)
                written = (write.path as NSString).lastPathComponent
            } catch {
                guard let written else {
                    throw error
                }

                throw OfficePartlyWritten(written: written, notWritten: (write.path as NSString).lastPathComponent)
            }
        }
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

        var spoiledName: String? {
            officeSpoiled ? OfficeFile.officeName : archiveSpoiled ? OfficeFile.archiveName : nil
        }
    }

    /// A file that is there and cannot be read throws: "no file" would let the next change write an
    /// empty Office over it.
    private static func readRaw(_ folder: String) throws -> Raw {
        let office = OfficeFile.readOffice(try LockedFile.read(OfficeFolders.officePath(.macOS, folder)))
        let archive = OfficeFile.readArchive(try LockedFile.read(OfficeFolders.archivePath(.macOS, folder)))
        return Raw(book: OfficeBook(office.value, archive.value), officeSpoiled: office.spoiled, archiveSpoiled: archive.spoiled)
    }
}

/// A change was written into one Office file and not into the other: the cards it moved may be in
/// both files now, never in none (OfficeArchiving.archiveFirst).
struct OfficePartlyWritten: Error {
    let written: String
    let notWritten: String
}
