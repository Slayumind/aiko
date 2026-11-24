import AikoKit
import Combine
import Foundation

/// The Office of one environment for the window, the twin of OfficeStore.cs. It reads through
/// OfficeDisk and makes every change through the core, so the window keeps the same rules as the
/// agent tools. While the Office is on screen it watches the folder: a change an agent made in a
/// session shows at once. When the Office closes, the watch goes with it (Aiko is not seen by the
/// system when nothing changes).
@MainActor
final class OfficeStore: ObservableObject {
    /// The name of the environment whose Office this is.
    let environment: String

    let folder: String

    /// The Office and its archive as they are now, with focus on today. A screen draws from it and
    /// draws again when it changes, by the window or by an agent.
    @Published private(set) var book: OfficeBook

    /// What went wrong with the files, in words for the screen, or nil when all is well: files
    /// that could not be read, a spoiled file, or the last change that was not written. A change
    /// that goes through clears what that change said. The twin of OfficeStore.Trouble.
    @Published private(set) var trouble: String?

    private var readTrouble: String?
    private var changeTrouble: String?
    private var watch: JsonFolderWatch?

    init(environment: String, folder: String) {
        self.environment = environment
        self.folder = folder
        book = OfficeBook(.empty, .empty)
        // The copy of the day is made when the Office is first read that day, before anything
        // can change it (D-499).
        _ = guarded { try OfficeDisk.backup(folder, Self.today) }
        reload()
    }

    static var now: OfficeMoment { .now() }

    static var today: DateOnly { now.day }

    var office: OfficeData { book.office }

    /// Starts the watch of the folder. Call it when the Office comes on screen.
    func watchFolder() {
        if watch == nil {
            let made = JsonFolderWatch(folder: folder) { [weak self] in self?.reload() }
            made.start()
            watch = made
            // A read that failed before is tried again when the Office comes on screen.
            if readTrouble != nil {
                reload()
            }
        }
    }

    /// The Office goes off screen: the watch goes with it.
    func leave() {
        watch?.stop()
        watch = nil
    }

    /// One change of the Office. A refusal changes nothing and is given back for the window to say.
    /// A file that is busy, has no rights or is spoiled is the refusal busy, and trouble says which.
    @discardableResult
    func change(_ change: (OfficeData) -> OfficeResult) -> OfficeResult {
        let result = write { book in
            let changed = change(book.office)
            return (OfficeBook(changed.office, book.archive), changed)
        }
        return result ?? .refused(office, .busy)
    }

    /// One change of the Office and its archive together, as archiving a card is.
    @discardableResult
    func changeBook(_ change: (OfficeBook) -> OfficeBookResult) -> OfficeBookResult {
        let result = write { book in
            let changed = change(book)
            return (changed.book, changed)
        }
        return result ?? OfficeBookResult(book, refusal: .busy)
    }

    /// The daily copies of this Office, newest first.
    func backups() -> [OfficeBackup] {
        OfficeDisk.backups(folder)
    }

    /// Brings the Office back from a copy; the Office as it is now is copied first.
    func restore(_ backup: OfficeBackup) {
        let done = guarded { try OfficeDisk.restore(folder, backup, Self.today) } != nil
        changeTrouble = done ? nil : Strings.officeBusy
        reload()
    }

    /// Reads the files again; a screen is told only when something is different. A read that fails
    /// keeps the Office as it was last read and says so in trouble: an empty Office never takes the
    /// place of one that could not be read. Another store of the same folder calls it after its own
    /// change, so it need not wait for the watch.
    func reload() {
        do {
            let (fresh, spoiled) = try OfficeDisk.readChecked(folder, Self.today)
            readTrouble = spoiled.map { Strings.format(Strings.officeSpoiled, $0) }
            if fresh != book {
                book = fresh
            }
        } catch {
            Log.write("office: could not read")
            readTrouble = Strings.officeUnread
        }
        let now = changeTrouble ?? readTrouble
        if now != trouble {
            trouble = now
        }
    }

    /// One change under the lock of the Office, the twin of OfficeDisk.TryChange: nil when it was
    /// not made. A spoiled file is not written over, as the agent tools do not.
    private func write<T>(_ change: (OfficeBook) -> (OfficeBook, T)) -> T? {
        var spoiled: String?
        var result: T?
        do {
            let made: T? = try OfficeDisk.change(folder, Self.today) { book, file in
                spoiled = file
                guard file == nil else { return (book, nil) }
                let (changed, outcome) = change(book)
                return (changed, outcome)
            }
            changeTrouble = spoiled.map { Strings.format(Strings.officeSpoiled, $0) }
            result = spoiled == nil ? made : nil
        } catch let partly as OfficePartlyWritten {
            changeTrouble = Strings.format(Strings.officePartlyWritten, partly.written, partly.notWritten)
        } catch {
            changeTrouble = Strings.officeBusy
        }
        if changeTrouble != nil {
            Log.write("office: a change was not made")
        }
        reload()
        return result
    }

    /// A file that is busy or has no rights leaves the Office as it was, with a line in the log.
    private func guarded<T>(_ work: () throws -> T) -> T? {
        do {
            return try work()
        } catch {
            Log.write("office: \(error)")
            return nil
        }
    }
}
