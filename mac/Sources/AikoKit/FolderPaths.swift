import Foundation

/// Whether two folders are one, and whether a folder holds a path, as every part of Aiko compares
/// them: the slashes of both systems, no slash at the end, letters of either case (the disks of
/// Windows and of a Mac do not tell them apart). The twin of FolderPaths.cs.
public enum FolderPaths {
    /// "C:\\Work\\" becomes "C:/Work": one slash, none at the end.
    public static func normal(_ folder: String) -> String {
        var text = folder.trimmedText.replacingOccurrences(of: "\\", with: "/")
        while text.hasSuffix("/") {
            text.removeLast()
        }
        return text
    }

    public static func same(_ a: String, _ b: String) -> Bool {
        normal(a).lowercased() == normal(b).lowercased()
    }

    /// The folder itself or anything inside it.
    public static func contains(_ folder: String, _ path: String) -> Bool {
        if folder.isBlankText {
            return false
        }

        let root = normal(folder).lowercased()
        let inside = normal(path).lowercased()
        return inside == root || inside.hasPrefix(root + "/")
    }

    /// Inside the folder, and not the folder itself.
    public static func below(_ folder: String, _ path: String) -> Bool {
        contains(folder, path) && !same(folder, path)
    }
}
