using System.Text.Json;

namespace Aiko.Core;

/// What the memory server does with one line: the line to print back, or null when the message
/// needs no answer, and the memory after it. Changed is true when the file must be written.
public sealed record MemoryServerReply(string? Line, MemoryFile Memory, bool Changed);

/// The memory tools as an MCP server, one JSON-RPC message per line.
///
/// Nothing here reads stdin, a file or a clock. The bridge reads a line, reads the memory file,
/// calls Answer, writes the file when it changed and prints the line. So every rule of the
/// protocol can be tested as "this line in, that line out".
public static class MemoryServer
{
    public const string Name = "aiko-memory";

    public const string RememberTool = "remember";

    public const string ForgetTool = "forget";

    /// The protocol we answer with when the client names none.
    public const string DefaultProtocol = McpWire.DefaultProtocol;

    public static MemoryServerReply Answer(string line, MemoryFile memory, DateOnly today, string version)
    {
        if (McpWire.Parse(line) is not { } request)
        {
            return Unchanged(memory, McpWire.ParseErrorLine());
        }

        // A message without an id is a notification: the protocol forbids an answer.
        if (request.Id is not { } id)
        {
            return Unchanged(memory, null);
        }

        return request.Method switch
        {
            "initialize" => Unchanged(memory, McpWire.Result(id, w => McpWire.WriteHello(w, request.Params, Name, version))),
            "ping" => Unchanged(memory, McpWire.Result(id, _ => { })),
            "tools/list" => Unchanged(memory, McpWire.Result(id, w => McpWire.WriteTools(w, Tools))),
            "tools/call" => Call(id, request.Params, memory, today),
            _ => Unchanged(memory, McpWire.Error(id, McpWire.MethodNotFound, "Method not found")),
        };
    }

    /// A tool result that says the call failed, for the request in this line. Null when the line
    /// is not a request, so there is nobody to answer.
    public static string? ToolFailure(string line, string text) => McpWire.ToolFailure(line, text);

    private static MemoryServerReply Call(string id, JsonElement parameters, MemoryFile memory, DateOnly today)
    {
        var arguments = McpWire.Arguments(parameters);
        var tool = McpWire.Text(parameters, "name");
        MemoryEdit? edit = tool switch
        {
            RememberTool => MemoryEdits.Remember(memory, RequestFrom(arguments), today),
            ForgetTool => MemoryEdits.Forget(memory, McpWire.Text(arguments, "id")),
            _ => null,
        };
        return edit is null
            ? Unchanged(memory, McpWire.ToolResult(id, $"Unknown tool {tool}.", isError: true))
            : new MemoryServerReply(McpWire.ToolResult(id, edit.Reply, isError: false), edit.Memory, edit.Changed);
    }

    private static MemoryRequest RequestFrom(JsonElement arguments) => new()
    {
        Id = McpWire.Text(arguments, "id"),
        Category = McpWire.Text(arguments, "category"),
        Text = McpWire.Text(arguments, "fact"),
        Meaning = McpWire.Text(arguments, "meaning"),
        Pin = McpWire.Flag(arguments, "pin"),
        Keys = McpWire.Strings(arguments, "keys"),
        Source = McpWire.Text(arguments, "source"),
    };

    // Both always load: a memory that costs a search is a memory the model skips.
    private static readonly IReadOnlyList<McpTool> Tools =
    [
        new(
            RememberTool,
            "Save a new fact about the user to Aiko memory, or say by its id that a fact was useful today.",
            [
                new("category", "string", CategoryHelp, Enum: MemoryRules.Categories.Select(MemoryRules.NameOf).ToList()),
                new("fact", "string", FactHelp),
                new("meaning", "string", "Short note in English: what this changes in your answers."),
                new("id", "string", "Id of an existing fact (F12) that changed your answer, or to reword it."),
                new("source", "string", SourceHelp, Enum: [MemoryEdits.Rule, MemoryEdits.Said, MemoryEdits.Inferred]),
                new("pin", "boolean", "Pinned facts are never forgotten."),
                new("keys", "array", KeysHelp, ItemType: "string", MaxItems: MemoryRules.MaxKeys),
            ],
            ["category"],
            AlwaysLoad: true),
        new(
            ForgetTool,
            "Remove a fact from Aiko memory by id.",
            [new("id", "string", "Id of the fact to forget.")],
            ["id"],
            AlwaysLoad: true),
    ];

    private static MemoryServerReply Unchanged(MemoryFile memory, string? line) => new(line, memory, Changed: false);

    private const string CategoryHelp =
        "you: who the user is, what they know and learn (\"learns Swift\"); "
        + "work: how they like to work with you (\"short answer first\"); "
        + "projects: what they work on, one line each (\"makes the Aiko tray app\"); "
        + "interests: taste and hobbies (\"loves the Souls series\")";

    private const string FactHelp =
        "The fact in English, one short line. Quote the user's own words as they said them. "
        + "The fact, its meaning and keys together are at most 200 characters. Leave out when only refreshing.";

    private const string SourceHelp =
        "Where a new fact comes from. rule: the user said it as a rule or asked to remember it, it goes into "
        + "long-term memory at once; said: their other words; inferred: your own conclusion.";

    private const string KeysHelp =
        "1-3 names or terms the user would say when this comes up again, in the user's own language "
        + "and spelling (\"Swift\", \"Ember\", \"C#\"). Not common words. A mention of a key refreshes "
        + "the fact by itself. Pinned facts and work habits take no keys.";
}
