import Foundation

/// The files of the aiko-office plugin: the Office server and the hook at session start. Built by
/// the bridge like the persona plugin (D-201), and installed in every environment that has an
/// Office, whether Aiko's persona is on there or not.
public enum OfficePlugin {
    public static let name = "aiko-office"

    /// The key of the server in the plugin. Claude Code builds the tool names from it.
    public static let server = "office"

    /// The permission rule that lets the model call the Office tools without a question. The
    /// rules of what the agent may do live in the tools (D-469), as for the memory (D-279).
    public static let permission = "mcp__plugin_\(name)_\(server)"

    /// The folder beside the persona versions, under the folder of the environment. Its name is not
    /// a hash, so the clean-up of old persona versions leaves it alone.
    public static let folderName = "office"

    /// The folder of the office skill inside the resources of AikoKit. It is a copy of
    /// src/Aiko.Core/Office/OfficeSkill, which Windows builds into its core: SwiftPM cannot take
    /// files from outside the package. OfficePluginTests fails when the two copies differ.
    static let skillResource = "OfficeSkill"

    /// Relative path with forward slashes to file content, in the order the paths sort.
    public static func files(_ bridgePath: String, _ configDirectory: String) -> [(path: String, content: String)] {
        let own = [
            (path: ".claude-plugin/plugin.json", content: manifest()),
            (path: ".mcp.json", content: servers(bridgePath, configDirectory)),
            (path: "hooks/hooks.json", content: hooks(bridgePath, configDirectory)),
        ]
        return (own + skillFiles()).sorted { Array($0.path.utf16).lexicographicallyPrecedes(Array($1.path.utf16)) }
    }

    /// The office skill: how to write goals, criteria and cards, and how to keep the context
    /// small. Every Markdown file of the skill folder, under skills/office/, with "\n" line ends.
    public static func skillFiles() -> [(path: String, content: String)] {
        guard let folder = skillFolder() else {
            return []
        }

        return markdownFiles(in: folder).map { relative, url in
            let text = (try? String(contentsOf: url, encoding: .utf8)) ?? ""
            return (path: "skills/office/" + relative, content: text.replacingOccurrences(of: "\r\n", with: "\n"))
        }
    }

    /// Whether the command asks for this plugin: "plugin aiko-office".
    public static func isRequest(_ args: [String]) -> Bool {
        args == [PersonaPluginOutput.verb, name]
    }

    public static func pluginsFolder(_ folders: AikoFolders, _ configDirectory: String) -> String {
        folders.platform.join(PersonaPluginOutput.environmentFolder(folders, configDirectory), folderName)
    }

    public static func versionFolder(_ folders: AikoFolders, _ configDirectory: String, _ contentHash: String) -> String {
        folders.platform.join(pluginsFolder(folders, configDirectory), contentHash)
    }

    /// The hash of the plugin Claude Code last took for this folder, as for the persona.
    public static func syncedFile(_ folders: AikoFolders, _ configDirectory: String) -> String {
        folders.platform.join(pluginsFolder(folders, configDirectory), PersonaPluginOutput.syncedName)
    }

    /// The skill in Contents/Resources of the app, where Scripts/make-app.sh puts it, for the app and
    /// for the bridge inside it. Bundle.module looks beside the app instead, which a signed app may
    /// not have, so it is only the way for a build of SwiftPM: the tests and `swift run`.
    static func skillFolder() -> URL? {
        if let app = Bundle.main.resourceURL?.appendingPathComponent(skillResource),
           FileManager.default.fileExists(atPath: app.path) {
            return app
        }

        return Bundle.module.url(forResource: skillResource, withExtension: nil)
    }

    /// The Markdown files under a folder, as paths relative to it with forward slashes.
    private static func markdownFiles(in folder: URL) -> [(String, URL)] {
        let base = folder.standardizedFileURL.path
        let walker = FileManager.default.enumerator(at: folder, includingPropertiesForKeys: nil)
        var found: [(String, URL)] = []
        while let url = walker?.nextObject() as? URL {
            let path = url.standardizedFileURL.path
            if url.pathExtension == "md", path.hasPrefix(base + "/") {
                found.append((String(path.dropFirst(base.count + 1)), url))
            }
        }

        return found
    }

    private static func manifest() -> String {
        json(JsonObject([
            ("name", .string(name)),
            ("description", .string("The Office of this Aiko environment: decks, cards, focus and releases as tools for the agent.")),
        ]))
    }

    private static func servers(_ bridgePath: String, _ configDirectory: String) -> String {
        json(JsonObject([
            ("mcpServers", .object(JsonObject([
                (server, .object(JsonObject([
                    ("command", .string(bridgePath)),
                    ("args", .array([.string(OfficeBridge.serveArgument), .string(configDirectory)])),
                ]))),
            ]))),
        ]))
    }

    /// Not async: the model must read the output before the first message.
    private static func hooks(_ bridgePath: String, _ configDirectory: String) -> String {
        let start = JsonObject([
            ("type", .string("command")),
            ("command", .string(bridgePath)),
            ("args", .array([.string(OfficeBridge.startArgument), .string(configDirectory)])),
        ])
        return json(JsonObject([
            ("hooks", .object(JsonObject([
                ("SessionStart", .array([.object(JsonObject([("hooks", .array([.object(start)]))]))])),
            ]))),
        ]))
    }

    private static func json(_ object: JsonObject) -> String {
        JsonNode.object(object).toJsonString(indented: true, escaping: .relaxed) + "\n"
    }
}
