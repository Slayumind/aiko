using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiko.Core.Office;

/// The files of the aiko-office plugin: the Office server and the hook at session start. Built by
/// the bridge like the persona plugin (D-201), and installed in every environment that has an
/// Office, whether Aiko's persona is on there or not.
public static class OfficePlugin
{
    public const string Name = "aiko-office";

    /// The key of the server in the plugin. Claude Code builds the tool names from it.
    public const string Server = "office";

    /// The permission rule that lets the model call the Office tools without a question. The
    /// rules of what the agent may do live in the tools (D-469), as for the memory (D-279).
    public const string Permission = "mcp__plugin_" + Name + "_" + Server;

    /// The folder beside the persona versions, under the folder of the environment. Its name is not
    /// a hash, so the clean-up of old persona versions leaves it alone.
    public const string FolderName = "office";

    public static IReadOnlyDictionary<string, string> Files(string bridgeExePath, string configDirectory)
    {
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            [".claude-plugin/plugin.json"] = Manifest(),
            [".mcp.json"] = Servers(bridgeExePath, configDirectory),
            ["hooks/hooks.json"] = Hooks(bridgeExePath, configDirectory),
        };
        foreach (var (path, text) in SkillFiles())
        {
            files[path] = text;
        }

        return files;
    }

    /// The office skill: how to write goals, criteria and cards, and how to keep the context
    /// small. Its files live in Office/OfficeSkill beside this code and are built into the core.
    public static IEnumerable<(string Path, string Text)> SkillFiles()
    {
        var assembly = typeof(OfficePlugin).Assembly;
        const string prefix = "aiko-office/";
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix + "skills/", StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            yield return (name[prefix.Length..].Replace('\\', '/'), reader.ReadToEnd().Replace("\r\n", "\n"));
        }
    }

    /// Whether the command asks for this plugin: "plugin aiko-office".
    public static bool IsRequest(IReadOnlyList<string> args) => args is [PersonaPluginOutput.Verb, Name];

    public static string PluginsFolder(AikoFolders folders, string configDirectory) =>
        Path.Combine(PersonaPluginOutput.EnvironmentFolder(folders, configDirectory), FolderName);

    public static string VersionFolder(AikoFolders folders, string configDirectory, string contentHash) =>
        Path.Combine(PluginsFolder(folders, configDirectory), contentHash);

    /// The hash of the plugin Claude Code last took for this folder, as for the persona.
    public static string SyncedFile(AikoFolders folders, string configDirectory) =>
        Path.Combine(PluginsFolder(folders, configDirectory), "synced");

    private static string Manifest() =>
        new JsonObject
        {
            ["name"] = Name,
            ["description"] = "The Office of this Aiko environment: decks, cards, focus and releases as tools for the agent.",
        }.ToJsonString(Indented) + "\n";

    private static string Servers(string bridgeExePath, string configDirectory) =>
        new JsonObject
        {
            ["mcpServers"] = new JsonObject
            {
                [Server] = new JsonObject
                {
                    ["command"] = bridgeExePath,
                    ["args"] = new JsonArray(OfficeBridge.ServeArgument, configDirectory),
                },
            },
        }.ToJsonString(Indented) + "\n";

    /// Not async: the model must read the output before the first message.
    private static string Hooks(string bridgeExePath, string configDirectory) =>
        new JsonObject
        {
            ["hooks"] = new JsonObject
            {
                ["SessionStart"] = new JsonArray(new JsonObject
                {
                    ["hooks"] = new JsonArray(new JsonObject
                    {
                        ["type"] = "command",
                        ["command"] = bridgeExePath,
                        ["args"] = new JsonArray(OfficeBridge.StartArgument, configDirectory),
                    }),
                }),

                // The judge of done at the end of a turn (D-603). It returns at once when no card of
                // the session waits for it; a run of the judge takes up to a couple of minutes.
                ["Stop"] = new JsonArray(new JsonObject
                {
                    ["hooks"] = new JsonArray(new JsonObject
                    {
                        ["type"] = "command",
                        ["command"] = bridgeExePath,
                        ["args"] = new JsonArray(OfficeJudge.HookArgument, configDirectory),
                        ["timeout"] = OfficeJudge.HookTimeoutSeconds,
                    }),
                }),
            },
        }.ToJsonString(Indented) + "\n";

    private static readonly JsonSerializerOptions Indented = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}
