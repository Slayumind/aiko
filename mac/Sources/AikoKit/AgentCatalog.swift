import Foundation

/// The agents this version of Aiko can run: every description that ships with the core.
///
/// The twin of AgentCatalog.cs. The descriptions are a resource of AikoKit, copies of the files in
/// src/Aiko.Core/AgentDescriptions; AgentDescriptionTests fails when the two differ.
public enum AgentCatalog {
    /// The agent of a session or an environment that names none, as every file did before there
    /// could be a second one.
    public static let claudeId = "claude"

    static let resource = "AgentDescriptions"

    public static let all: [AgentDescription] = read()

    /// Every session needs it, so a build without it stops here and not at some later start.
    public static let claude: AgentDescription = {
        guard let claude = find(claudeId) else {
            preconditionFailure("the description of Claude Code is missing from the build")
        }
        return claude
    }()

    /// Read without regard to case. Nil for an agent this version does not know.
    public static func find(_ id: String?) -> AgentDescription? {
        guard let id = id?.lowercased() else {
            return nil
        }
        return all.first { $0.id.lowercased() == id }
    }

    private static func read() -> [AgentDescription] {
        guard let folder = folder(),
              let files = try? FileManager.default.contentsOfDirectory(at: folder, includingPropertiesForKeys: nil)
        else {
            return []
        }

        return files
            .filter { $0.pathExtension == "json" }
            .sorted { $0.lastPathComponent < $1.lastPathComponent }
            .compactMap { AgentDescription.parse(try? String(contentsOf: $0, encoding: .utf8)) }
    }

    /// The folder in Contents/Resources of the app, where Scripts/make-app.sh puts it, as for the
    /// office skill (OfficePlugin.skillFolder). Bundle.module is the way for a build of SwiftPM.
    private static func folder() -> URL? {
        if let app = Bundle.main.resourceURL?.appendingPathComponent(resource),
           FileManager.default.fileExists(atPath: app.path) {
            return app
        }

        return Bundle.module.url(forResource: resource, withExtension: nil)
    }
}
