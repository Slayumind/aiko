import Foundation

/// The line Aiko keeps in claudeMdExcludes of every environment but the first (D-543), the twin
/// of ClaudeMdExclude.cs. Claude Code reads CLAUDE.md in every folder above a session, and in the
/// home folder it finds the file of environment 1. A session of another environment then reads it
/// as project instructions: twice, when the environment has the same text of its own, or mixed with
/// its own rules when the text differs.
public enum ClaudeMdExclude {
    /// The setting of Claude Code: glob patterns or absolute paths of CLAUDE.md files it skips.
    public static let key = "claudeMdExcludes"

    public static let fileName = "CLAUDE.md"

    /// The end of every line of ours, whatever the home folder.
    private static let ourEnd = "/" + ClaudeConfigFolder.defaultFolderName + "/" + fileName

    /// The line for a config folder, or nil when it needs none: environment 1 itself, and an
    /// environment without a CLAUDE.md of its own, which would otherwise lose the rules it reads
    /// now. A file that only links to the one of environment 1 is not its own.
    public static func wanted(_ configFolder: String, userProfile: String, ownFile: Bool) -> String? {
        let home = slashed(userProfile)
        let first = home + "/" + ClaudeConfigFolder.defaultFolderName
        guard ownFile, slashed(configFolder).lowercased() != first.lowercased() else {
            return nil
        }
        return home + ourEnd
    }

    /// A line Aiko wrote, for this home folder or an old one.
    public static func isOurs(_ entry: String?) -> Bool {
        guard let entry else { return false }
        return entry.lowercased().hasSuffix(ourEnd.lowercased()) && !entry.contains("*")
    }

    /// Forward slashes and no slash at the end: the form Claude Code matches the paths in.
    private static func slashed(_ path: String) -> String {
        var text = path.replacingOccurrences(of: "\\", with: "/")
        while text.hasSuffix("/") { text.removeLast() }
        return text
    }
}
