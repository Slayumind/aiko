using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiko.Core;

/// The five jobs the bridge does for the memory.
public enum MemoryBridgeMode
{
    /// SessionStart hook: the rules of the memory.
    Rules,

    /// SessionStart hook: the facts. A hook of its own, because each hook output has its own cut.
    Facts,

    /// SessionStart hook: the long-term facts, a hook of its own for the same reason.
    LongTerm,

    /// UserPromptSubmit hook: bring the long-term facts whose keys are in the message, refresh facts by their keys, and remind the model when the person
    /// talks about themselves.
    Prompt,

    /// The MCP server with the remember and forget tools. It runs as long as the session.
    Serve,
}

/// What a memory job of the bridge decided: the text to print, if any, and the memory file to
/// write, if it changed. BadFile says the file on disk could not be read as a memory, so the
/// bridge must keep it aside before it writes a new one over it.
/// Given is the new record of what each session got (MemoryGiven), if it changed.
public sealed record MemoryBridgeStep(string? Output, string? MemoryJson, bool BadFile = false, string? Given = null);

/// Every decision the bridge makes for the memory. The bridge itself only reads stdin and the
/// file, calls one function here, and prints and writes what comes back.
public static class MemoryBridge
{
    /// "Aiko.Bridge.exe memory rules|facts|long|prompt|serve".
    public const string Argument = "memory";

    /// Claude Code cuts a hook output longer than this and gives the model a short preview.
    public const int HookLimit = 10_000;

    public const string WriteFailed = "Aiko could not write the memory file. Nothing was saved.";

    public static MemoryBridgeMode? ModeFor(IReadOnlyList<string> args) =>
        args.Count >= 2 && args[0] == Argument
            ? args[1] switch
            {
                "rules" => MemoryBridgeMode.Rules,
                "facts" => MemoryBridgeMode.Facts,
                "long" => MemoryBridgeMode.LongTerm,
                "prompt" => MemoryBridgeMode.Prompt,
                "serve" => MemoryBridgeMode.Serve,
                _ => null,
            }
            : null;

    /// Whether a hook of the memory was given to an agent beside Claude Code: "memory facts codex". It
    /// comes with every start of that agent, so the bridge asks AgentPersona.For whether the session gets
    /// the memory. Then the switch of the persona does not change the hooks the person has reviewed.
    public static bool IsForAgent(IReadOnlyList<string> args) => args.Count >= 3 && args[0] == Argument;

    public static string ArgumentFor(MemoryBridgeMode mode) => mode switch
    {
        MemoryBridgeMode.Rules => "rules",
        MemoryBridgeMode.Facts => "facts",
        MemoryBridgeMode.LongTerm => "long",
        MemoryBridgeMode.Prompt => "prompt",
        _ => "serve",
    };

    public static string RulesOutput(DateOnly today) => HookOutput("SessionStart", MemoryPrompt.Rules(today));

    /// A file nobody could read gives an empty list, not an error: the session must still start.
    public static string FactsOutput(string? memoryJson) =>
        HookOutput("SessionStart", FactsThatFit(MemoryFile.FromJson(memoryJson).Memory));

    /// The long-term facts at the start of a session, or no output when there are none. A context
    /// that was cut gets its facts again by their keys.
    public static MemoryBridgeStep OnLongTermStart(string hookInput, string? memoryJson, string? given, DateTimeOffset now)
    {
        var root = Parsed(hookInput);
        return new MemoryBridgeStep(
            LongTermThatFits(MemoryFile.FromJson(memoryJson).Memory) is { } text ? HookOutput("SessionStart", text) : null,
            MemoryJson: null,
            Given: MemoryGiven.OnStart(TextIn(root, "session_id"), TextIn(root, "source"), given, now));
    }

    /// Facts saved through the tools always fit. A file edited by hand may not, and a block over
    /// the cut reaches the model with no facts at all.
    ///
    /// So a fact over the limit stays out of the block, pinned or not: the settings window marks
    /// it "too long" and says the model does not see it, and that must be true. If the block is
    /// still over the cut, for example with more facts than the quotas allow, the longest facts
    /// stay out until it fits, the pinned ones last. All of them stay in the file.
    public static string FactsThatFit(MemoryFile memory) => ThatFits(memory, longTerm: false, MemoryPrompt.Facts)!;

    public static string? LongTermThatFits(MemoryFile memory) => ThatFits(memory, longTerm: true, MemoryPrompt.LongTerm);

    private static string? ThatFits(MemoryFile memory, bool longTerm, Func<MemoryFile, string?> written)
    {
        memory = memory with { Facts = memory.Facts.Where(f => f.LongTerm == longTerm && MemoryRules.Fits(MemoryRules.LengthOf(f))).ToList() };
        var text = written(memory);
        while (text?.Length > HookLimit && LongestToLeaveOut(memory) is { } fact)
        {
            memory = memory with { Facts = memory.Facts.Where(f => f.Id != fact.Id).ToList() };
            text = written(memory);
        }

        return text;
    }

    /// more: another line for the model from the same hook, such as the voice of a limit (LimitVoice).
    /// given: the record of the long-term facts each session has got.
    public static MemoryBridgeStep OnPrompt(string hookInput, string? memoryJson, DateOnly today, string? given, DateTimeOffset now, string? more = null)
    {
        var root = Parsed(hookInput);
        if (TextIn(root, "prompt") is not { } prompt)
        {
            return new MemoryBridgeStep(null, null);
        }

        // A spoiled file reads as an empty memory, so it brings nothing.
        var read = MemoryFile.FromJson(memoryJson);
        var (facts, record) = MemoryGiven.OnPrompt(read.Memory, prompt, TextIn(root, "session_id"), given, now);
        string[] lines = [.. new[] { facts.Count > 0 ? MemoryPrompt.CameUp(facts) : null, MemoryNudge.Applies(prompt) ? MemoryNudge.Text : null, more }.OfType<string>()];
        var output = lines.Length > 0 ? HookOutput("UserPromptSubmit", string.Join("\n\n", lines)) : null;
        if (read.Unreadable)
        {
            return new MemoryBridgeStep(output, null);
        }

        var touch = MemoryEdits.TouchByPrompt(read.Memory, prompt, today);
        return new MemoryBridgeStep(output, touch.Touched.Count > 0 ? touch.Memory.ToJson() : null, Given: record);
    }

    public static MemoryBridgeStep OnServerLine(string line, string? memoryJson, DateOnly today, string version)
    {
        var read = MemoryFile.FromJson(memoryJson);
        var reply = MemoryServer.Answer(line, read.Memory, today, version);
        return reply.Changed
            ? new MemoryBridgeStep(reply.Line, reply.Memory.ToJson(), read.Unreadable)
            : new MemoryBridgeStep(reply.Line, null);
    }

    /// The answer to a tool call whose change could not be written. The model must not read
    /// "Saved" for a fact that is not in the file.
    public static string? WriteFailedReply(string line) => MemoryServer.ToolFailure(line, WriteFailed);

    /// The pinned ones go last, and only when they alone are over the cut: a block over it would
    /// reach the model with nothing at all.
    private static MemoryFact? LongestToLeaveOut(MemoryFile memory) =>
        memory.Facts
            .OrderBy(f => f.Pinned)
            .ThenByDescending(MemoryRules.LengthOf)
            .ThenBy(f => f.Seen)
            .ThenBy(f => f.Number)
            .FirstOrDefault();

    private static string? TextIn(JsonObject? root, string name) =>
        root is not null && root.TryGetPropertyValue(name, out var found) && found is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static JsonObject? Parsed(string hookInput)
    {
        try
        {
            return JsonNode.Parse(hookInput) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// additionalContext goes to the model; the person does not see it.
    internal static string HookOutput(string hookEvent, string context) =>
        new JsonObject
        {
            ["hookSpecificOutput"] = new JsonObject
            {
                ["hookEventName"] = hookEvent,
                ["additionalContext"] = context,
            },
        }.ToJsonString(Readable);

    private static readonly JsonSerializerOptions Readable = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}
