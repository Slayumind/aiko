using System.Text.Json;
using System.Text.Json.Nodes;
using Aiko.Core.Terminal;

namespace Aiko.Core;

/// When a part of the arguments is added. New and Back are the two kinds of start; the rest are
/// there when the request has them, Planning and Prompt only in a new conversation. Aiko is there when
/// the bridge is known: the hooks of an agent that takes them as arguments; Office is there when the
/// environment has its Office. Sandbox is there when the trial of the sandbox ended well.
public enum ArgumentMoment
{
    New,
    Back,
    Sandbox,
    Aiko,
    Office,
    Memory,
    Hooks,
    Pictures,
    Planning,
    Prompt,
}

/// The files an agent keeps of its sessions: their format (CodexJournal), the folder in the folder of
/// its account, and the providers that run on this computer. A model of this computer has no limit, and
/// its tokens cost nothing, so they are not in the spend.
public sealed record AgentJournal(string Format, string Folder, IReadOnlyList<string> Local);

/// One part of the arguments. A name in braces, such as {conversation}, stands for a whole argument.
public sealed record ArgumentPart(ArgumentMoment When, IReadOnlyList<string> Add);

/// How the detail of a tool is read from its input: the name of a file, the file of a patch, a first
/// line or a host.
public enum ToolDetail
{
    File,
    Patch,
    Line,
    Host,
}

/// What a tool does in the words of the row, and the fields of its input to read: the first one
/// that is there.
public sealed record ToolMeaning(TerminalEventKind Does, ToolDetail Detail, IReadOnlyList<string> Fields);

/// How a person gets an account of the agent into a folder: the program, its usual places on each
/// platform, the arguments that sign in and that ask whether the folder is signed in, whose account
/// it is, and the page that says how to install the program.
public sealed record AgentAccount(
    string Program,
    IReadOnlyList<string> WindowsPlaces,
    IReadOnlyList<string> MacPlaces,
    IReadOnlyList<string> SignIn,
    IReadOnlyList<string> Status,
    string Company,
    string InstallPage);

/// The commands that give an agent the skills of Aiko as plugins: the folder of the marketplace, then
/// one plugin of it. The same commands bring a new version.
public sealed record AgentPlugins(IReadOnlyList<string> Market, IReadOnlyList<string> Add, IReadOnlyList<string> Remove)
{
    public IReadOnlyList<string> MarketOf(string folder) => [.. Market.Select(word => word.Replace("{market}", folder, StringComparison.Ordinal))];

    public IReadOnlyList<string> AddOf(string plugin) => Named(Add, plugin);

    public IReadOnlyList<string> RemoveOf(string plugin) => Named(Remove, plugin);

    private static IReadOnlyList<string> Named(IReadOnlyList<string> command, string plugin) =>
        [.. command.Select(word => word.Replace("{plugin}", plugin, StringComparison.Ordinal))];
}

/// Everything Aiko knows of one agent program: which variable points at its folder, who gives a
/// conversation its id, its arguments in order, what its sessions leave in the environment and
/// what its tools do. It is data, a file in AgentDescriptions with a copy on the Mac: a new agent
/// is a new file, not a new branch in the code.
public sealed record AgentDescription(
    string Id,
    string ConfigVariable,
    string ConfigFolder,
    bool GivenConversation,
    IReadOnlyList<ArgumentPart> Arguments,
    IReadOnlyList<string> Leftovers,
    IReadOnlySet<string> Questions,
    IReadOnlyDictionary<string, ToolMeaning> Tools)
{
    /// What people call it.
    public string Name { get; init; } = Id;

    /// Its program in a sentence, «Claude Code did not start»; the name when nothing else is given.
    public string Program { get; init; } = Id;

    /// Null for Claude Code, whose account is read and opened in its own way (ClaudeInstall).
    public AgentAccount? Account { get; init; }

    /// Where the agent keeps a conversation in its folder, with * for a folder or a part of a name
    /// Aiko does not know, and {conversation} for the id.
    public string Saved { get; init; } = "";

    /// Where the limits and the tokens of its sessions are read; null for Claude Code, which reports them
    /// itself.
    public AgentJournal? Journal { get; init; }

    /// Whether the title of its terminal names the conversation, as Claude Code's does. Otherwise
    /// only the turning sign at its start means something: a turn goes on.
    public bool NamesTitle { get; init; }

    /// How the title begins while the agent waits for the person, in every form it blinks in. It also
    /// tells of a question, for which Codex runs no hook. Empty for an agent whose title says nothing.
    public IReadOnlyList<string> TitleAsks { get; init; } = [];

    /// Whether the person has to review the hooks of Aiko inside the agent before they run.
    public bool ReviewsHooks { get; init; }

    /// The arguments that start the server of the agent, which says whether the hooks are reviewed
    /// (HooksReview). Empty for an agent with no such server.
    public IReadOnlyList<string> HooksServer { get; init; } = [];

    /// Whether its tool Bash runs the shell of the system: PowerShell on Windows.
    public bool SystemShell { get; init; }

    /// A command that does nothing inside the sandbox of the agent that needs no administrator. It
    /// ends well where this computer has that sandbox. Without the sandbox named at the start, Codex
    /// stops every new folder with a question about administrator rights. Empty for no such trial.
    public IReadOnlyList<string> SandboxTry { get; init; } = [];

    /// The keys of the window this agent needs itself, by their names in the input map: Codex opens its
    /// warnings with F2. In its terminal they go to it.
    public IReadOnlySet<string> OwnKeys { get; init; } = new HashSet<string>();

    /// Null for an agent that gets the plugins in another way, as Claude Code does (PluginSync).
    public AgentPlugins? Plugins { get; init; }

    /// The conversation to come back to. An agent that takes the id from Aiko has the id of the
    /// session until it moves on; one that names its conversations has none until it tells it.
    public string ConversationOf(string sessionId, string conversation) =>
        conversation.Length > 0 ? conversation : GivenConversation ? sessionId : "";

    /// Whether a variable is what a session of this agent left for its children. A name that ends
    /// in * is a prefix.
    public bool Leaves(string variable) =>
        variable.Equals(ConfigVariable, StringComparison.OrdinalIgnoreCase)
        || Leftovers.Any(name => name.EndsWith('*')
            ? variable.StartsWith(name[..^1], StringComparison.OrdinalIgnoreCase)
            : variable.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// Null for a text that is not a whole description: half of one would start an agent wrongly.
    public static AgentDescription? Parse(string? json)
    {
        if (Root(json) is not { } root
            || Text(root["id"]) is not { Length: > 0 } id
            || root["config"] is not JsonObject config
            || Text(config["variable"]) is not { Length: > 0 } variable
            || Text(config["folder"]) is not { Length: > 0 } folder
            || Text(root["conversation"]) is not ("given" or "own")
            || root["arguments"] is not JsonArray parts
            || root["tools"] is not JsonObject tools
            || (root["account"] is not null && AccountIn(root["account"]) is null))
        {
            return null;
        }

        var arguments = parts.Select(PartIn).OfType<ArgumentPart>().ToList();
        var meanings = new Dictionary<string, ToolMeaning>(StringComparer.Ordinal);
        foreach (var (name, node) in tools)
        {
            if (MeaningIn(node) is { } meaning)
            {
                meanings[name] = meaning;
            }
        }

        return arguments.Count == parts.Count && meanings.Count == tools.Count
            ? new AgentDescription(
                id, variable, folder, Text(root["conversation"]) == "given", arguments,
                Texts(root["leftovers"]), Texts(root["questions"]).ToHashSet(StringComparer.Ordinal), meanings)
            {
                Name = Text(root["name"]) is { Length: > 0 } called ? called : id,
                Program = Text(root["program"]) ?? Text(root["name"]) ?? id,
                Account = AccountIn(root["account"]),
                Saved = Text(root["saved"]) ?? "",
                Journal = root["journal"] is JsonObject journal ? new AgentJournal(Text(journal["format"]) ?? "", Text(journal["folder"]) ?? "", Texts(journal["local"])) : null,
                NamesTitle = Text(root["title"]) == "named",
                TitleAsks = Texts(root["titleAsks"]),
                ReviewsHooks = Text(root["hooks"]) == "reviewed",
                HooksServer = Texts(root["hooksServer"]),
                SystemShell = Text(root["shell"]) == "system",
                OwnKeys = Texts(root["keys"]).ToHashSet(StringComparer.Ordinal),
                SandboxTry = Texts(root["sandboxTry"]),
                Plugins = root["plugins"] is JsonObject plugins ? new AgentPlugins(Texts(plugins["market"]), Texts(plugins["add"]), Texts(plugins["remove"])) : null,
            }
            : null;
    }

    private static JsonObject? Root(string? json)
    {
        try
        {
            return string.IsNullOrWhiteSpace(json) ? null : JsonNode.Parse(json) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static AgentAccount? AccountIn(JsonNode? node) =>
        node is JsonObject account
        && Text(account["program"]) is { Length: > 0 } program
        && Texts(account["signIn"]) is { Count: > 0 } signIn
        && Texts(account["status"]) is { Count: > 0 } status
        && Text(account["company"]) is { Length: > 0 } company
        && Text(account["install"]) is { Length: > 0 } install
            ? new AgentAccount(program, Texts(account["windows"]), Texts(account["macos"]), signIn, status, company, install)
            : null;

    private static ArgumentPart? PartIn(JsonNode? node) =>
        node is JsonObject part && Word<ArgumentMoment>(Text(part["when"])) is { } when
            ? new ArgumentPart(when, Texts(part["add"]))
            : null;

    /// ["running", "line", "command"]: what it does, how the detail is read, the fields to read.
    private static ToolMeaning? MeaningIn(JsonNode? node) =>
        Texts(node) is [var does, var detail, .. var fields]
        && Word<TerminalEventKind>(does) is { } kind
        && Word<ToolDetail>(detail) is { } how
            ? new ToolMeaning(kind, how, [.. fields])
            : null;

    private static T? Word<T>(string? word)
        where T : struct, Enum
    {
        foreach (var value in Enum.GetValues<T>())
        {
            if (value.ToString().Equals(word, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        return null;
    }

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static List<string> Texts(JsonNode? node) =>
        node is JsonArray list ? [.. list.Select(Text).OfType<string>()] : [];
}
