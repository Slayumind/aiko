import Foundation

/// A JSON file the app and the bridges of every session change: the memory, the Office. A change
/// follows the bridge's rules (aiko-bridge/Disk.swift): take the lock file beside it, read the file
/// again, change what was read, write through a temporary file. Without the lock the window would
/// write back what it showed a minute ago and undo what an agent saved since.
///
/// The lock and the write are written a second time here: Disk.swift belongs to the bridge program,
/// and AikoKit does not touch the disk.
enum LockedFile {
    enum Failed: Error {
        case lock
        case read
        case write
    }

    /// The text of the file, nil only when there is no file. Bytes that are not UTF-8 are read as
    /// broken text, so the reader marks the file spoiled and it is kept aside before anything
    /// replaces it.
    static func read(_ path: String) throws -> String? {
        guard FileManager.default.fileExists(atPath: path) else {
            return nil
        }

        guard let data = try? Data(contentsOf: URL(fileURLWithPath: path)) else {
            throw Failed.read
        }

        var text = String(decoding: data, as: UTF8.self)
        if text.unicodeScalars.first == "\u{FEFF}" {
            text.unicodeScalars.removeFirst()
        }
        return text
    }

    /// The same lock file and the same patience as the bridge: 80 tries, 25 ms apart. The lock
    /// opens by itself when the file is closed.
    static func withLock<T>(_ path: String, _ work: () throws -> T) throws -> T {
        let folder = (path as NSString).deletingLastPathComponent
        guard (try? FileManager.default.createDirectory(atPath: folder, withIntermediateDirectories: true)) != nil
        else {
            throw Failed.lock
        }

        let descriptor = open(path + ".lock", O_CREAT | O_RDWR | O_CLOEXEC, 0o600)
        guard descriptor >= 0 else {
            throw Failed.lock
        }
        defer { close(descriptor) }

        var attempt = 0
        while flock(descriptor, LOCK_EX | LOCK_NB) != 0 {
            guard attempt < lockAttempts else {
                throw Failed.lock
            }
            attempt += 1
            usleep(lockPauseMicroseconds)
        }

        return try work()
    }

    /// Written beside the old file and moved over it in one step, so the bridge never reads half a
    /// file. A file that could not be read is kept as ".bad" first.
    static func write(_ path: String, _ text: String, keepBadFile: Bool) throws {
        if keepBadFile && FileManager.default.fileExists(atPath: path) && rename(path, path + ".bad") != 0 {
            throw Failed.write
        }

        let temporary = "\(path).\(ProcessInfo.processInfo.processIdentifier).tmp"
        guard (try? text.write(toFile: temporary, atomically: false, encoding: .utf8)) != nil else {
            throw Failed.write
        }

        if rename(temporary, path) != 0 {
            try? FileManager.default.removeItem(atPath: temporary)
            throw Failed.write
        }
    }

    private static let lockAttempts = 80
    private static let lockPauseMicroseconds: UInt32 = 25_000
}
