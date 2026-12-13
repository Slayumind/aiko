import AikoKit
import Foundation

/// The Office of one environment on the disk: office.json and archive.json in its folder, and the
/// daily copies in backups/. The app and the bridges of every session change it, each under the
/// gate of office.json, the same lock file Windows takes. The rules are in AikoKit; this only reads,
/// writes and copies. The bridge part of src/Shared/OfficeDisk.cs: the restore is the app's job.
enum OfficeDisk {
    /// The Office as it is now, with focus brought to today, and the name of the file that could not
    /// be read as an Office (office.json or archive.json), or nil. Nothing is written. A spoiled
    /// file reads as empty, so every caller decides what to do with it.
    static func readChecked(_ folder: String, _ today: DateOnly) throws -> (book: OfficeBook, spoiled: String?) {
        let raw = try readRaw(folder)
        var book = raw.book
        book.office = OfficeDay.roll(book.office, today)
        return (book, raw.officeSpoiled ? OfficeFile.officeName : raw.archiveSpoiled ? OfficeFile.archiveName : nil)
    }

    /// The Offices of the other environments, only read: the day plan and the shared norm need
    /// them. One rule for every caller, the twin of OfficeDisk.ReadOthers: an environment whose
    /// office.json is not there, cannot be read or is spoiled is skipped.
    static func readOthers(_ others: [AikoEnvironment], _ today: DateOnly) -> [DayPlanOffice] {
        others.compactMap { other in
            guard let folder = other.officeFolder,
                  let text = try? Disk.readMemory(OfficeFolders.officePath(platform, folder)) else {
                return nil
            }

            let office = OfficeFile.readOffice(text)
            return office.spoiled ? nil : DayPlanOffice(other.name, OfficeDay.roll(office.value, today), here: false)
        }
    }

    /// One change made to what the files hold now. The change learns which file could not be read
    /// as an Office (office.json or archive.json), or nil. A file is written only when the change
    /// asks for it (OfficeFile.needsWrite); a spoiled one is copied under a .bad name before it is
    /// written over. The first write of a day makes the daily copy first.
    static func change<T>(_ folder: String, _ today: DateOnly, _ change: (OfficeBook, String?) -> (OfficeBook, T)) throws -> T {
        let officePath = OfficeFolders.officePath(platform, folder)
        let archivePath = OfficeFolders.archivePath(platform, folder)
        return try Disk.withLock(officePath + ".lock") {
            let before = try readRaw(folder)
            var rolled = before.book
            rolled.office = OfficeDay.roll(before.book.office, today)
            let spoiled = before.officeSpoiled ? OfficeFile.officeName : before.archiveSpoiled ? OfficeFile.archiveName : nil
            var (after, result) = change(rolled, spoiled)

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

    private static var platform: PlatformConventions { AikoFolders.forThisMac().platform }

    private struct Raw {
        let book: OfficeBook
        let officeSpoiled: Bool
        let archiveSpoiled: Bool
    }

    /// One file a change writes: the path, the text, whether what lies there now is spoiled, and
    /// whether it is written at all.
    private struct Write {
        let path: String
        let text: String
        let spoiled: Bool
        let needed: Bool
    }

    /// A file that is there and cannot be read throws: "no file" would let the next change write
    /// an empty Office over it.
    private static func readRaw(_ folder: String) throws -> Raw {
        let office = OfficeFile.readOffice(try Disk.readMemory(OfficeFolders.officePath(platform, folder)))
        let archive = OfficeFile.readArchive(try Disk.readMemory(OfficeFolders.archivePath(platform, folder)))
        return Raw(book: OfficeBook(office.value, archive.value), officeSpoiled: office.spoiled, archiveSpoiled: archive.spoiled)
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

                try Disk.writeInOneStep(FileWrite(path: write.path, text: write.text))
                written = (write.path as NSString).lastPathComponent
            } catch {
                guard let written else {
                    throw error
                }

                throw OfficePartlyWritten(written: written, notWritten: (write.path as NSString).lastPathComponent)
            }
        }
    }

    /// Today's copy, when there is none yet, and the clean-up of the old ones. The caller holds the lock.
    private static func copyToday(_ folder: String, _ today: DateOnly) throws {
        let files = FileManager.default
        let backups = OfficeFolders.backupsPath(platform, folder)
        let officePath = OfficeFolders.officePath(platform, folder)
        guard files.fileExists(atPath: officePath) else {
            return
        }

        try files.createDirectory(atPath: backups, withIntermediateDirectories: true)
        let plan = OfficeBackups.plan(try files.contentsOfDirectory(atPath: backups), today)
        if plan.makeToday {
            try copyIfThere(officePath, (backups as NSString).appendingPathComponent(OfficeBackups.officeName(today)))
            try copyIfThere(
                OfficeFolders.archivePath(platform, folder),
                (backups as NSString).appendingPathComponent(OfficeBackups.archiveName(today)))
        }

        for name in plan.remove {
            try files.removeItem(atPath: (backups as NSString).appendingPathComponent(name))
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
        // A copy keeps the dates of its source; the copy of today is dated today, as the app does,
        // so the settings show when it was made.
        let now = Date()
        try? files.setAttributes([.creationDate: now, .modificationDate: now], ofItemAtPath: to)
    }
}

/// A change was written into one Office file and not into the other: the cards it moved may be in
/// both files now, never in none (OfficeArchiving.archiveFirst).
struct OfficePartlyWritten: Error {
    let written: String
    let notWritten: String
}
