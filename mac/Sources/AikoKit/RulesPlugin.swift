import Foundation

/// The files of the aiko-rules plugin: the working agreement at the start of a session and the
/// guard before a command that cannot be undone (D-594). They hold in every environment Aiko
/// knows, with the persona or without it, with an Office or without one: the rules are how the
/// owner works with any agent, not part of Aiko's character (D-606). Built by the bridge like the
/// other plugins (D-201). The twin of RulesPlugin.cs.
public enum RulesPlugin {
    public static let name = "aiko-rules"

    /// The folder beside the persona versions, under the folder of the environment. Its name is not
    /// a hash, so the clean-up of old persona versions leaves it alone.
    public static let folderName = "rules"

    /// Relative path with forward slashes to file content, in the order the paths sort.
    public static func files(_ bridgePath: String) -> [(path: String, content: String)] {
        [(".claude-plugin/plugin.json", manifest()), ("hooks/hooks.json", hooks(bridgePath))]
    }

    /// Whether the command asks for this plugin: "plugin aiko-rules".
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

    private static func manifest() -> String {
        json(JsonObject([
            ("name", .string(name)),
            ("description", .string(
                "How the owner works with agents: the working agreement and a question before commands that cannot be undone.")),
        ]))
    }

    /// The agreement is waited for: the model must read it before the first message. The guard is
    /// waited for too, and a failure or a timeout of it blocks the command instead of letting it
    /// through.
    private static func hooks(_ bridgePath: String) -> String {
        let agreement = JsonObject([
            ("type", .string("command")),
            ("command", .string(bridgePath)),
            ("args", .array([.string(WorkingAgreement.argument)])),
        ])
        let check = JsonObject([
            ("type", .string("command")),
            ("command", .string(bridgePath)),
            ("args", .array([.string(GuardHook.argument)])),
            ("timeout", .number(String(GuardAsk.hookTimeout))),
            ("onFailure", .string("block")),
        ])
        let start = JsonObject([("hooks", .array([.object(agreement)]))])
        let before = JsonObject([("matcher", .string(GuardHook.matcher)), ("hooks", .array([.object(check)]))])
        return json(JsonObject([
            ("hooks", .object(JsonObject([
                ("SessionStart", .array([.object(start)])),
                ("PreToolUse", .array([.object(before)])),
            ]))),
        ]))
    }

    private static func json(_ object: JsonObject) -> String {
        JsonNode.object(object).toJsonString(indented: true, escaping: .relaxed) + "\n"
    }
}
