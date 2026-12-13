import Foundation

/// The words of the strip of a question of the guard (D-594): what cannot be undone, where the
/// command runs, how long it waits and when it expires. The twin of GuardWords.cs.
public enum GuardWords {
    public static func loses(_ kind: GuardKind) -> String {
        switch kind {
        case .push: return Strings.guardLosesPush
        case .resetHard: return Strings.guardLosesReset
        case .clean: return Strings.guardLosesClean
        case .removeTree: return Strings.guardLosesTree
        case .unread: return Strings.guardLosesUnread
        case .removeOutside: return Strings.guardLosesOutside
        }
    }

    /// The environment, the folder by its last name and the branch, when the folder is in a
    /// repository.
    public static func place(_ environment: String, _ folder: String, _ branch: String?) -> String {
        var parts = [environment]
        if let name = FolderPaths.normal(folder).split(separator: "/").last {
            parts.append(name + "/")
        }
        if let branch, !branch.isEmpty {
            parts.append(Strings.format(Strings.guardBranch, branch))
        }
        return parts.filter { !$0.isEmpty }.joined(separator: " · ")
    }

    /// By the one count of a wait (DashWaiting.age).
    public static func waits(_ ask: GuardAsk, _ now: Int64) -> String {
        Strings.format(Strings.guardWaits, DashWaiting.age(now - ask.askedAt))
    }

    /// At least a minute, so the last minute does not read «<1м».
    public static func expires(_ ask: GuardAsk, _ now: Int64) -> String {
        Strings.format(Strings.guardExpires, DashWaiting.age(max(60_000, ask.expiresAt - now)))
    }

    /// The branch of a repository from the text of its .git/HEAD: «ref: refs/heads/main» gives
    /// main; a detached head gives the start of its commit.
    public static func branch(_ head: String?) -> String? {
        let text = (head ?? "").trimmedText
        let prefix = "ref: refs/heads/"
        if text.hasPrefix(prefix) {
            return String(text.dropFirst(prefix.count))
        }

        return text.count >= 7 && text.allSatisfy { $0.isASCII && $0.isHexDigit } ? String(text.prefix(7)) : nil
    }
}
