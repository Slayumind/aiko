import AikoKit
import Foundation

/// Writes the mark that the message going to a session was dictated (DictatedMark). The hook of that
/// message takes it away. The twin of DictatedMarks.cs.
enum DictatedMarks {
    /// Called before the words go: the hook runs right after the Enter. Without the mark the agent
    /// reads the message as a typed one, as it did before.
    static func write(_ session: String) {
        guard let path = path(session) else { return }
        try? FileManager.default.createDirectory(atPath: Store.folders.dictatedFolder, withIntermediateDirectories: true)
        try? DictatedMark.toJson(Date()).write(toFile: path, atomically: true, encoding: .utf8)
    }

    static func forget(_ session: String) {
        guard let path = path(session) else { return }
        try? FileManager.default.removeItem(atPath: path)
    }

    private static func path(_ session: String) -> String? {
        TerminalEvent.fileName(session).map { (Store.folders.dictatedFolder as NSString).appendingPathComponent($0) }
    }
}
