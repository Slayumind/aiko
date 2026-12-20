using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aiko.Core.Office;

namespace Aiko.Core;

/// The marketplace for the agents beside Claude Code: the same skills under the same names, as plain
/// folders. Claude Code builds the Office plugin by a command; other agents read only folders, and
/// get the hooks and the Office server with the start of a session (AgentDescription), so their
/// Office plugin holds the skill alone.
public static class AgentShelf
{
    private const string ManifestPath = ".claude-plugin/plugin.json";

    /// The list of the two plugins.
    public static string Marketplace() => Json(new JsonObject
    {
        ["name"] = AikoMarketplace.Name,
        ["owner"] = new JsonObject { ["name"] = "Aiko" },
        ["plugins"] = new JsonArray(
            Entry(SkillCatalog.PluginName, "Aiko's skills."),
            Entry(OfficePlugin.Name, "How to work with the Office of Aiko.")),
    });

    /// The Office plugin: its manifest, with the hash of the skill as the version, and the skill.
    public static IReadOnlyDictionary<string, string> OfficeFiles()
    {
        var files = ShellText.Marked(OfficePlugin.SkillFiles().Select(file => (file.Path, Encoding.UTF8.GetBytes(file.Text))))
            .ToDictionary(file => file.Path, file => Encoding.UTF8.GetString(file.Content), StringComparer.Ordinal);
        files[ManifestPath] = Json(new JsonObject
        {
            ["name"] = OfficePlugin.Name,
            ["version"] = "1.0.0+" + SkillPlugin.ContentHash(files.Select(file => (file.Key, Encoding.UTF8.GetBytes(file.Value)))),
            ["description"] = "How to work with the Office of Aiko.",
        });
        return files;
    }

    /// The version of the Office plugin, to see whether an agent has the current one.
    public static string OfficeVersion() => SkillPlugin.VersionOf(OfficeFiles()[ManifestPath])!;

    /// The plugins an environment wants, with their versions: the skills where Aiko is on, the
    /// Office where it has one, the same rule as for Claude Code (PluginPlan).
    public static IReadOnlyDictionary<string, string> Wanted(AikoEnvironment environment, string? skillsVersion)
    {
        var wanted = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (environment.Persona && skillsVersion is not null)
        {
            wanted[SkillCatalog.PluginName] = skillsVersion;
        }

        if (environment.OfficeFolder is not null)
        {
            wanted[OfficePlugin.Name] = OfficeVersion();
        }

        return wanted;
    }

    /// The commands that bring the folder of an agent from what it took last to what it should have.
    /// Empty when nothing differs.
    public static IReadOnlyList<IReadOnlyList<string>> Commands(
        AgentPlugins plugins, string marketplaceFolder, IReadOnlyDictionary<string, string> taken, IReadOnlyDictionary<string, string> wanted)
    {
        var gone = taken.Keys.Where(name => !wanted.ContainsKey(name)).Select(plugins.RemoveOf).ToList();
        var fresh = wanted.Where(plugin => taken.GetValueOrDefault(plugin.Key) != plugin.Value).Select(plugin => plugins.AddOf(plugin.Key)).ToList();
        return fresh.Count == 0 ? gone : [.. gone, plugins.MarketOf(marketplaceFolder), .. fresh];
    }

    /// The note of what an agent took last: "name version" a line.
    public static string Note(IReadOnlyDictionary<string, string> wanted) =>
        string.Concat(wanted.OrderBy(plugin => plugin.Key, StringComparer.Ordinal).Select(plugin => $"{plugin.Key} {plugin.Value}\n"));

    public static IReadOnlyDictionary<string, string> ReadNote(string? note) =>
        (note ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim().Split(' '))
            .Where(words => words.Length == 2)
            .DistinctBy(words => words[0])
            .ToDictionary(words => words[0], words => words[1], StringComparer.Ordinal);

    private static JsonObject Entry(string name, string description) => new()
    {
        ["name"] = name,
        ["description"] = description,
        ["source"] = $"./{SkillPlugin.FolderName}/{name}",
    };

    private static string Json(JsonObject root) =>
        root.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n";
}
