import Foundation

/// The marketplace for the agents beside Claude Code: the same skills under the same names, as plain
/// folders. Claude Code builds the Office plugin by a command; other agents read only folders, and
/// get the hooks and the Office server with the start of a session (AgentDescription), so their
/// Office plugin holds the skill alone.
///
/// The twin of AgentShelf.cs. Windows also marks the texts for PowerShell (ShellText.cs); a Mac reads
/// them as they are.
public enum AgentShelf {
    private static let manifestPath = ".claude-plugin/plugin.json"

    /// The list of the two plugins.
    public static func marketplace() -> String {
        json([
            ("name", .string(AikoMarketplace.name)),
            ("owner", .object(JsonObject([("name", .string("Aiko"))]))),
            ("plugins", .array([
                entry(SkillCatalog.pluginName, "Aiko's skills."),
                entry(OfficePlugin.name, "How to work with the Office of Aiko."),
            ])),
        ])
    }

    /// The Office plugin: its manifest, with the hash of the skill as the version, and the skill.
    public static func officeFiles() -> [String: String] {
        let skill = OfficePlugin.skillFiles()
        var files = Dictionary(uniqueKeysWithValues: skill.map { ($0.path, $0.content) })
        let hash = SkillPlugin.contentHash(skill.map { (path: $0.path, content: Data($0.content.utf8)) })
        files[manifestPath] = json([
            ("name", .string(OfficePlugin.name)),
            ("version", .string("1.0.0+" + hash)),
            ("description", .string("How to work with the Office of Aiko.")),
        ])
        return files
    }

    /// The version of the Office plugin, to see whether an agent has the current one.
    public static func officeVersion() -> String { SkillPlugin.versionOf(officeFiles()[manifestPath]) ?? "" }

    /// The plugins an environment wants, with their versions: the skills where Aiko is on, the
    /// Office where it has one, the same rule as for Claude Code (PluginPlan).
    public static func wanted(_ environment: AikoEnvironment, _ skillsVersion: String?) -> [String: String] {
        var wanted: [String: String] = [:]
        if environment.persona, let skillsVersion {
            wanted[SkillCatalog.pluginName] = skillsVersion
        }
        if environment.officeFolder != nil {
            wanted[OfficePlugin.name] = officeVersion()
        }
        return wanted
    }

    /// The commands that bring the folder of an agent from what it took last to what it should have.
    /// Empty when nothing differs.
    public static func commands(
        _ plugins: AgentPlugins, _ marketplaceFolder: String, taken: [String: String], wanted: [String: String]
    ) -> [[String]] {
        let gone = taken.keys.sorted().filter { wanted[$0] == nil }.map(plugins.removeOf)
        let fresh = wanted.keys.sorted().filter { taken[$0] != wanted[$0] }.map(plugins.addOf)
        return fresh.isEmpty ? gone : gone + [plugins.marketOf(marketplaceFolder)] + fresh
    }

    /// The note of what an agent took last: "name version" a line.
    public static func note(_ wanted: [String: String]) -> String {
        wanted.sorted { $0.key < $1.key }.map { "\($0.key) \($0.value)\n" }.joined()
    }

    public static func readNote(_ note: String?) -> [String: String] {
        var taken: [String: String] = [:]
        for line in (note ?? "").split(whereSeparator: \.isNewline) {
            let words = line.split(separator: " ").map(String.init)
            if words.count == 2, taken[words[0]] == nil {
                taken[words[0]] = words[1]
            }
        }
        return taken
    }

    private static func entry(_ name: String, _ description: String) -> JsonNode {
        .object(JsonObject([
            ("name", .string(name)),
            ("description", .string(description)),
            ("source", .string("./\(SkillPlugin.folderName)/\(name)")),
        ]))
    }

    private static func json(_ pairs: [(String, JsonNode)]) -> String {
        JsonNode.object(JsonObject(pairs)).toJsonString(indented: true, escaping: .relaxed) + "\n"
    }
}
