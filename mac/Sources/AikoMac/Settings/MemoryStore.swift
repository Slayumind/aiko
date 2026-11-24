import AikoKit
import Foundation

/// The memory file, as the settings read and change it. The twin of MemoryStore.cs.
///
/// The bridge writes the same file from hooks and from the memory server of every open session,
/// so a change here takes the lock and writes as LockedFile does.
enum MemoryStore {
    static var path: String { Store.folders.memoryFile }

    /// What is in the file now. A file that cannot be read shows as an empty memory; it is kept
    /// aside as ".bad" only when something is written over it.
    static func load() -> MemoryFile {
        guard let text = try? read() else {
            return .empty
        }

        return MemoryFile.fromJson(text).memory
    }

    /// Reads the file under the lock, applies the change and writes the result when it changed.
    /// Nil when the file could not be locked, read or written: then nothing changed.
    static func change(_ change: (MemoryFile) -> MemoryHandEdit) -> MemoryHandEdit? {
        do {
            return try withLock {
                let read = MemoryFile.fromJson(try read())
                let edit = change(read.memory)
                if edit.changed {
                    try write(edit.memory.toJson(), keepBadFile: read.unreadable)
                }

                return edit
            }
        } catch {
            // The step only: the path has the person's name in it.
            Log.write("memory: the file could not be changed (\(error))")
            return nil
        }
    }

    /// For "Open file": a memory that was never written has no file to open yet.
    static func ensureFile() -> Bool {
        do {
            try withLock {
                if !FileManager.default.fileExists(atPath: path) {
                    try write(MemoryFile.empty.toJson(), keepBadFile: false)
                }
            }
            return true
        } catch {
            return false
        }
    }

    private static func read() throws -> String? {
        try LockedFile.read(path)
    }

    private static func withLock<T>(_ work: () throws -> T) throws -> T {
        try LockedFile.withLock(path, work)
    }

    private static func write(_ json: String, keepBadFile: Bool) throws {
        try LockedFile.write(path, json, keepBadFile: keepBadFile)
    }
}
