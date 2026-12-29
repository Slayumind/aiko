import Foundation

/// What the disk shows of one folder: the names in it, or that it cannot be read. The twin of FolderLook.
public struct FolderLook: Sendable, Equatable {
    public let names: [String]
    public let readable: Bool

    public init(_ names: [String], readable: Bool = true) {
        self.names = names
        self.readable = readable
    }

    public static let unreadable = FolderLook([], readable: false)
}

/// Whether an agent saved a conversation, by the path in its description (AgentDescription.saved),
/// so that a started session comes back to it and not to an empty one. The disk comes through look:
/// the names of a folder, unreadable, or nil where no folder is. The twin of ConversationSaved.cs.
public enum ConversationSaved {
    /// An empty path or id is not saved: the folder of the account is never taken for the
    /// conversation. A folder on the way that cannot be read is unsure, and unsure resumes, as a
    /// started session did before.
    public static func onDisk(_ saved: String, _ account: String, _ id: String, look: (String) -> FolderLook?) -> Bool {
        guard !saved.isEmpty, !id.isEmpty else { return false }

        var found = [account]
        for part in saved.replacingOccurrences(of: "{conversation}", with: id).split(separator: "/").map(String.init) {
            var next: [String] = []
            for folder in found {
                guard let shown = look(folder) else { continue }
                guard shown.readable else { return true }
                var base = folder
                while base.hasSuffix("/") || base.hasSuffix("\\") { base.removeLast() }
                next += shown.names.filter { matches(part, $0) }.map { base + "/" + $0 }
            }
            found = next
        }
        return !found.isEmpty
    }

    /// A name against a part of the path: * is any text, ? one character, case aside.
    public static func matches(_ pattern: String, _ name: String) -> Bool {
        let escaped = NSRegularExpression.escapedPattern(for: pattern)
            .replacingOccurrences(of: "\\*", with: ".*").replacingOccurrences(of: "\\?", with: ".")
        return name.range(of: "^" + escaped + "$", options: [.regularExpression, .caseInsensitive]) != nil
    }
}
