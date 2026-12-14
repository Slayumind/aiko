import AikoKit
import Foundation

/// What the folders of a deck hold for the links of its cards (D-644): their files and the decisions
/// of their logs. A repository right inside a folder of the deck counts as a folder too: the outer
/// one does not list its files. Read off the main thread when a card opens (FolderCache). The twin of
/// DeckProjects.cs.
@MainActor
enum DeckProjects {
    /// A log longer than this is not one a person writes.
    private nonisolated static let mostLog = 4 * 1024 * 1024

    private static let sources = FolderCache { read($0.components(separatedBy: "\n")) }

    /// The sources if they are ready, or none yet; ready is called once they are.
    static func get(_ deck: OfficeDeck?, ready: @escaping @MainActor () -> Void) -> DeckSources {
        let folders = (deck?.folders ?? []).filter(isFolder)
        guard !folders.isEmpty else { return .none }
        return sources.get(folders.joined(separator: "\n"), ready: ready) ?? .none
    }

    nonisolated static func read(_ folders: [String]) -> DeckSources {
        var all: [String] = []
        for folder in folders.flatMap(withRepositories) where !all.contains(folder) { all.append(folder) }
        let read = all.map { FolderFiles($0, ProjectFiles.read($0)) }
        return DeckSources(decisions: read.flatMap(decisions), folders: read) { FileManager.default.fileExists(atPath: $0) }
    }

    private nonisolated static func isFolder(_ path: String) -> Bool {
        var folder: ObjCBool = false
        return FileManager.default.fileExists(atPath: path, isDirectory: &folder) && folder.boolValue
    }

    private nonisolated static func withRepositories(_ folder: String) -> [String] {
        let inner = ((try? FileManager.default.contentsOfDirectory(atPath: folder)) ?? []).sorted()
        return [folder] + inner.map { (folder as NSString).appendingPathComponent($0) }
            .filter { FileManager.default.fileExists(atPath: ($0 as NSString).appendingPathComponent(".git")) }
    }

    private nonisolated static func decisions(_ folder: FolderFiles) -> [Decision] {
        folder.files.filter(DecisionLog.isLog).flatMap { file -> [Decision] in
            let path = (folder.folder as NSString).appendingPathComponent(file)
            guard let data = FileManager.default.contents(atPath: path), data.count <= mostLog else { return [] }
            return DecisionLog.read(String(decoding: data, as: UTF8.self))
        }
    }
}
