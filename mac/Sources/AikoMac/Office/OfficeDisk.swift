import AikoKit
import Foundation

/// The Office of one environment on the disk, as the window reads and changes it: office.json and
/// archive.json in its folder, under the gate of office.json that the bridges of every session take
/// too. The rules are in AikoKit; this only reads and writes. The window part of src/Shared/
/// OfficeDisk.cs, the twin of the bridge's OfficeDisk.swift, which the app cannot link.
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
