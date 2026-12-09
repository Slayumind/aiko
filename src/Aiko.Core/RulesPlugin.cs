using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiko.Core;

/// The files of the aiko-rules plugin: the working agreement at the start of a session and the
/// guard before a command that cannot be undone (D-594). They hold in every environment Aiko
/// knows, with the persona or without it, with an Office or without one: the rules are how the
/// owner works with any agent, not part of Aiko's character (D-606). Built by the bridge like the
/// other plugins (D-201).
public static class RulesPlugin
{
    public const string Name = "aiko-rules";

    /// The folder beside the persona versions, under the folder of the environment. Its name is not
    /// a hash, so the clean-up of old persona versions leaves it alone.
    public const string FolderName = "rules";

    public static IReadOnlyDictionary<string, string> Files(string bridgeExePath) =>
        new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            [".claude-plugin/plugin.json"] = Manifest(),
            ["hooks/hooks.json"] = Hooks(bridgeExePath),
        };

    /// Whether the command asks for this plugin: "plugin aiko-rules".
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
            ["description"] = "How the owner works with agents: the working agreement and a question before commands that cannot be undone.",
        }.ToJsonString(Indented) + "\n";

    /// The agreement is waited for: the model must read it before the first message. The guard is
    /// waited for too, and a failure or a timeout of it blocks the command instead of letting it
    /// through.
    private static string Hooks(string bridgeExePath) =>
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
                        ["args"] = new JsonArray(WorkingAgreement.Argument),
                    }),
                }),
                ["PreToolUse"] = new JsonArray(new JsonObject
                {
                    ["matcher"] = Guard.GuardHook.Matcher,
                    ["hooks"] = new JsonArray(new JsonObject
                    {
                        ["type"] = "command",
                        ["command"] = bridgeExePath,
                        ["args"] = new JsonArray(Guard.GuardHook.Argument),
                        ["timeout"] = Guard.GuardAsk.HookTimeout,
                        ["onFailure"] = "block",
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
