using System.Text.Json;
using System.Text.Json.Nodes;
using Aiko.Core.Terminal;

namespace Aiko.Core;

/// When a part of the arguments is added. New and Back are the two kinds of start; the rest are
/// there when the request has them, Planning and Prompt only in a new conversation.
public enum ArgumentMoment
{
    New,
    Back,
    Hooks,
    Pictures,
    Planning,
    Prompt,
}

/// One part of the arguments. A name in braces, such as {conversation}, stands for a whole argument.
public sealed record ArgumentPart(ArgumentMoment When, IReadOnlyList<string> Add);

/// How the detail of a tool is read from its input: the name of a file, a first line or a host.
public enum ToolDetail
{
    File,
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

    /// Null for Claude Code, whose account is read and opened in its own way (ClaudeInstall).
    public AgentAccount? Account { get; init; }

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
                Account = AccountIn(root["account"]),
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
