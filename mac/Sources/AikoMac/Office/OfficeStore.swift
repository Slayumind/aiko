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
        }
    }

    /// The Office goes off screen: the watch goes with it.
    func leave() {
        watch?.stop()
        watch = nil
    }

    /// One change of the Office. A refusal changes nothing and is given back for the window to say;
    /// a file that cannot be locked, read or written is the refusal busy, with a line in the log.
    @discardableResult
    func change(_ change: (OfficeData) -> OfficeResult) -> OfficeResult {
        let result = guarded {
            try OfficeDisk.change(folder, Self.today) { book in
                let changed = change(book.office)
                return (OfficeBook(changed.office, book.archive), changed)
            }
        }
        reload()
        return result ?? .refused(office, .busy)
    }

    /// One change of the Office and its archive together, as archiving a card is.
    @discardableResult
    func changeBook(_ change: (OfficeBook) -> OfficeBookResult) -> OfficeBookResult {
        let result = guarded {
            try OfficeDisk.change(folder, Self.today) { book in
                let changed = change(book)
                return (changed.book, changed)
            }
        }
        reload()
        return result ?? OfficeBookResult(book, refusal: .busy)
    }

    /// The daily copies of this Office, newest first.
    func backups() -> [OfficeBackup] {
        OfficeDisk.backups(folder)
    }

    /// Brings the Office back from a copy; the Office as it is now is copied first.
    func restore(_ backup: OfficeBackup) {
        _ = guarded { try OfficeDisk.restore(folder, backup, Self.today) }
        reload()
    }

    /// Reads the files again; a screen is told only when something is different. A file that is
    /// busy for a moment leaves the Office on screen as it was. Another store of the same folder
    /// calls it after its own change, so it need not wait for the watch.
    func reload() {
        if let fresh = guarded({ try OfficeDisk.read(folder, Self.today) }), fresh != book {
            book = fresh
        }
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
