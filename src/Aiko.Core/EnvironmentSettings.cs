using System.Text.Json;
using System.Text.Json.Serialization;

namespace Aiko.Core;

/// One environment: a name the user chose and the Claude Code config folders inside it.
/// In 0.1 each environment has one folder, but the core keeps a list from the start.
public sealed record AikoEnvironment(string Name, IReadOnlyList<string> ConfigDirectories)
{
    public static readonly IReadOnlyDictionary<string, string> NoFolders = new Dictionary<string, string>();

    /// The folders of the agents beside Claude Code, by the id of their description: each keeps the
    /// account of this environment (D-649). One this version does not know stays in the file.
    public IReadOnlyDictionary<string, string> AgentFolders { get; init; } = NoFolders;

    /// The agents of this environment: Claude, then those with a folder, in the order of the catalog.
    public IReadOnlyList<string> Agents =>
        [AgentCatalog.ClaudeId, .. AgentCatalog.All.Select(agent => agent.Id).Where(id => id != AgentCatalog.ClaudeId && AgentFolders.ContainsKey(id))];

    /// The choice the person made for new conversations; null is Claude.
    public string? ChosenAgent { get; init; }

    /// The agent of a conversation started from a card, a release or a deck. A choice whose account
    /// is gone falls back to Claude.
    public string DefaultAgent => ChosenAgent is { } chosen && Agents.Contains(chosen) ? chosen : AgentCatalog.ClaudeId;

    public bool DirectMode { get; init; }

    /// Whether Aiko is on in this environment: her character, her skills and her memory. They
    /// are parts of one thing and come and go together (D-285). Off until the person turns it on.
    public bool Persona { get; init; }

    /// A command name the person typed. Null means the command follows the environment name.
    public string? CustomCommand { get; init; }

    /// Project folders bound to this environment. Claude Code started inside them runs here.
    public IReadOnlyList<string> ProjectFolders { get; init; } = [];

    /// The folder of this environment's Office (D-496), null while its Office is off. It is also
    /// the first project folder.
    public string? OfficeFolder { get; init; }

    /// The folder of an Office the person turned off on the page of this environment (D-601): it
    /// stays on disk and comes back when the Office is turned on again.
    public string? OfficeParked { get; init; }

    public string Command => CustomCommand ?? LaunchCommand.FromEnvironmentName(Name);

    public bool Holds(string folder) =>
        ConfigDirectories.Any(d => string.Equals(
            Path.TrimEndingDirectorySeparator(d),
            Path.TrimEndingDirectorySeparator(folder),
            StringComparison.OrdinalIgnoreCase));
}

public sealed record EnvironmentSettings(IReadOnlyList<AikoEnvironment> Environments)
{
    /// See AppSettings.CurrentSchema for why this is written from the start.
    /// 2 added custom commands, project folders and the default environment. A file of schema 1
    /// reads as before, with none of them set.
    /// 3 added the persona flag. Older files read with the persona off.
    /// 4 added the Office folder. Older files get one when Aiko starts (OfficeFolders.Ensure).
    /// 5 added the answer about the Office and the parked Office folder (D-601). A file of schema 4
    /// has no answer: OfficeConsent.Migrate gives one from what its Offices hold.
    /// 6 added the folders of the other agents and the agent of new conversations. Older files read
    /// with Claude alone.
    public const int CurrentSchema = 6;

    /// The tray has a ring and a dot, so Aiko keeps two environments (D-152).
    public const int MaxEnvironments = 2;

    public static readonly EnvironmentSettings Empty = new([]);

    public bool HasEnvironments => Environments.Count > 0;

    /// Which environment the ring shows. The click on the tray icon swaps it, so it is a name,
    /// not an index: renaming an environment must not silently point at the other one.
    public string? RingEnvironment { get; init; }

    /// Which environment runs in folders bound to none. A name, for the same reason as the ring.
    public string? DefaultEnvironment { get; init; }

    /// The answer to the step «Офис» of the checklist, for every environment at once (D-601):
    /// true keeps the plan in the Office, false is «not now», null is not asked yet.
    public bool? OfficeWanted { get; init; }

    public AikoEnvironment? Ring =>
        Environments.FirstOrDefault(e => e.Name == RingEnvironment) ?? Environments.FirstOrDefault();

    public AikoEnvironment? Dot =>
        Environments.Count < 2 ? null : Environments.FirstOrDefault(e => e.Name != Ring?.Name);

    /// The click swaps the ring and the dot; with one environment there is nothing to swap.
    public EnvironmentSettings SwapRing() =>
        Dot is { } other ? this with { RingEnvironment = other.Name } : this;

    /// Environment 1 is always the one in .claude: the VS Code panel, Claude Desktop and a plain
    /// claude all use that folder, whatever Aiko says (D-156).
    public AikoEnvironment? First(string userProfile) =>
        Environments.FirstOrDefault(e => e.ConfigDirectories.Any(d => ClaudeConfigFolder.IsDefault(d, userProfile)));

    /// The environment beside the one in .claude. Without a .claude environment there is no
    /// second one either: the wizard sets up environment 1 first.
    public AikoEnvironment? Second(string userProfile) =>
        First(userProfile) is null ? null : Kept(userProfile).Skip(1).FirstOrDefault();

    /// Environments beyond the two Aiko keeps. A list from before the two-environment rule can
    /// have them. The core never drops one by itself: removing an environment also takes Aiko's
    /// line out of that folder's settings, and that is the person's call in settings.
    public IReadOnlyList<AikoEnvironment> Extras(string userProfile)
    {
        var kept = Kept(userProfile);
        return Environments.Where(e => !kept.Contains(e)).ToList();
    }

    /// Environment 1 first, then the others with the ring ahead of the rest: the ring was the
    /// person's own choice of what to watch.
    private IReadOnlyList<AikoEnvironment> Kept(string userProfile)
    {
        var first = First(userProfile);
        var others = Environments
            .Where(e => e != first)
            .OrderBy(e => e.Name == RingEnvironment ? 0 : 1);

        return (first is null ? others : others.Prepend(first)).Take(MaxEnvironments).ToList();
    }

    public AikoEnvironment? Default(string userProfile) =>
        Environments.FirstOrDefault(e => e.Name == DefaultEnvironment)
        ?? First(userProfile)
        ?? Environments.FirstOrDefault();

    public static EnvironmentSettings FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Empty;
        }

        try
        {
            var file = JsonSerializer.Deserialize(json, EnvironmentsJson.Default.SettingsFile);
            if (file?.Environments is null)
            {
                return Empty;
            }

            var environments = file.Environments
                .Where(e => !string.IsNullOrWhiteSpace(e.Name) && e.ConfigDirectories is { Count: > 0 })
                .Select(e => new AikoEnvironment(e.Name!, e.ConfigDirectories!)
                {
                    DirectMode = e.DirectMode,
                    Persona = e.Persona,
                    CustomCommand = string.IsNullOrWhiteSpace(e.Command) ? null : e.Command,
                    ProjectFolders = e.ProjectFolders?.Where(p => !string.IsNullOrWhiteSpace(p)).ToList() ?? [],
                    AgentFolders = e.Agents?.Where(a => !string.IsNullOrWhiteSpace(a.Value)).ToDictionary() ?? AikoEnvironment.NoFolders,
                    ChosenAgent = string.IsNullOrWhiteSpace(e.DefaultAgent) ? null : e.DefaultAgent,
                    OfficeFolder = string.IsNullOrWhiteSpace(e.OfficeFolder) ? null : e.OfficeFolder,
                    OfficeParked = string.IsNullOrWhiteSpace(e.OfficeParked) ? null : e.OfficeParked,
                })
                .ToList();

            return environments.Count > 0
                ? new EnvironmentSettings(environments)
                {
                    RingEnvironment = file.RingEnvironment,
                    DefaultEnvironment = file.DefaultEnvironment,
                    OfficeWanted = file.OfficeWanted,
                }
                : Empty;
        }
        catch (JsonException)
        {
            return Empty;
        }
    }

    public string ToJson() =>
        JsonSerializer.Serialize(
            new SettingsFile
            {
                SchemaVersion = CurrentSchema,
                RingEnvironment = RingEnvironment ?? Ring?.Name,
                DefaultEnvironment = DefaultEnvironment,
                OfficeWanted = OfficeWanted,
                Environments = Environments
                    .Select(e => new EnvironmentFile
                    {
                        Name = e.Name,
                        ConfigDirectories = e.ConfigDirectories,
                        DirectMode = e.DirectMode,
                        Persona = e.Persona,
                        Command = e.CustomCommand,
                        ProjectFolders = e.ProjectFolders.Count > 0 ? e.ProjectFolders : null,
                        Agents = e.AgentFolders.Count > 0 ? e.AgentFolders.ToDictionary() : null,
                        DefaultAgent = e.ChosenAgent,
                        OfficeFolder = e.OfficeFolder,
                        OfficeParked = e.OfficeParked,
                    })
                    .ToList(),
            },
            EnvironmentsJson.Default.SettingsFile) + Environment.NewLine;

    internal sealed class SettingsFile
    {
        public int SchemaVersion { get; set; }
        public string? RingEnvironment { get; set; }
        public string? DefaultEnvironment { get; set; }
        public bool? OfficeWanted { get; set; }
        public List<EnvironmentFile>? Environments { get; set; }
    }

    internal sealed class EnvironmentFile
    {
        public string? Name { get; set; }
        public IReadOnlyList<string>? ConfigDirectories { get; set; }
        public bool DirectMode { get; set; }
        public bool Persona { get; set; }
        public string? Command { get; set; }
        public IReadOnlyList<string>? ProjectFolders { get; set; }
        public Dictionary<string, string>? Agents { get; set; }
        public string? DefaultAgent { get; set; }
        public string? OfficeFolder { get; set; }
        public string? OfficeParked { get; set; }
    }
}

/// Written by the source generator instead of found by reflection at run time. The shim is
/// published trimmed, and a trimmed program cannot read JSON through reflection at all.
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(EnvironmentSettings.SettingsFile))]
internal sealed partial class EnvironmentsJson : JsonSerializerContext;
