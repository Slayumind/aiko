using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiko.Core.Terminal;

/// What a session in the terminal did last, as its second line says it (D-352).
public enum TerminalEventKind
{
    /// A message of the person went to the model.
    Thinking,
    Reading,
    Editing,
    Running,
    Searching,

    /// A page or a search on the web.
    Browsing,

    /// An agent of its own was started.
    Delegating,

    /// Any other tool. The detail is its name.
    Using,

    /// A permission prompt: the detail is what is asked for.
    AsksPermission,

    /// A question to the person.
    AsksQuestion,
    Finished,
    Failed,
    OutOfLimit,
}

/// The last hook event of a session of the terminal. The bridge writes it into the file of the
/// session; the window reads it. Detail is short and safe to show: the name of a file without its
/// folder, the start of a command, the name of a tool. The prompt and the answers are never read.
/// Conversation is the id Claude Code gave the hook: /clear starts a new conversation in the same
/// session, and this is the one to come back to (D-453). Empty when the hook named none.
public sealed record TerminalEvent(TerminalEventKind Kind, string Detail, long At, string Conversation = "")
{
    /// The variable that tells the hook which session of the terminal it runs for (D-360).
    public const string SessionVariable = "AIKO_TERMINAL_SESSION";

    /// The argument the bridge answers to with this hook.
    public const string HookArgument = "terminal-event";

    /// The agent of the hook, written after the argument; Claude Code when nothing is.
    public static AgentDescription AgentFrom(IReadOnlyList<string> args) =>
        (args.Count > 1 ? AgentCatalog.Find(args[1]) : null) ?? AgentCatalog.Claude;

    /// The events the hook of the terminal is called for.
    public static readonly IReadOnlyList<string> HookEvents =
    [
        "UserPromptSubmit", "PreToolUse", "PermissionRequest", "Notification", "Stop", "StopFailure",
    ];

    /// Characters of a detail at most; a longer one ends in an ellipsis.
    public const int DetailLength = 40;

    private static readonly HashSet<string> QuestionNotifications = ["elicitation_dialog", "agent_needs_input"];

    public bool IsWaiting => Kind is TerminalEventKind.AsksPermission or TerminalEventKind.AsksQuestion;

    /// The turn is over.
    public bool IsEnd => Kind is TerminalEventKind.Finished or TerminalEventKind.Failed or TerminalEventKind.OutOfLimit;

    /// Whether this event goes into the file over the one written there. Async hooks run side by
    /// side, so the hook of the last tool can finish after Stop; a turn that ended stays
    /// ended until the person sends a message or Claude Code asks something.
    public bool Replaces(TerminalEvent? written) =>
        written is not { IsEnd: true } || IsEnd || IsWaiting || Kind == TerminalEventKind.Thinking;

    /// The file of a session: its id and ".json". Null for an id that is not one Aiko gives, so a
    /// variable from elsewhere can never point the bridge at another file.
    public static string? FileName(string? sessionId) =>
        sessionId is { Length: > 0 and <= 64 } id && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
            ? id + ".json"
            : null;

    /// Null for an event that changes nothing in the row, or for input that is not a hook call.
    /// now is in milliseconds since 1970.
    public static TerminalEvent? FromHook(string? json, long now, AgentDescription agent)
    {
        if (Parse(json) is not { } root)
        {
            return null;
        }

        var tool = Text(root, "tool_name") ?? "";
        var input = root["tool_input"] as JsonObject;
        (TerminalEventKind Kind, string Detail)? found = Text(root, "hook_event_name") switch
        {
            "UserPromptSubmit" => (TerminalEventKind.Thinking, ""),
            // Only the start of a tool: async hooks overtake each other, and the end of one tool
            // came seconds after the start of the next (a live check, D-366).
            "PreToolUse" => ToolEvent(agent, tool, input),
            // In the plan mode Claude Code asks a permission for ExitPlanMode: it stays a question (D-580).
            "PermissionRequest" when agent.Questions.Contains(tool) => (TerminalEventKind.AsksQuestion, ""),
            "PermissionRequest" => (TerminalEventKind.AsksPermission, ToolEvent(agent, tool, input).Detail),
            // A permission prompt is told by PermissionRequest six seconds earlier (spike 2026-10),
            // and with the detail; the notification would only wipe it.
            "Notification" when QuestionNotifications.Contains(Text(root, "notification_type") ?? "") => (TerminalEventKind.AsksQuestion, ""),
            // The person stopped the turn: it is over, and the next move is theirs.
            "Stop" or "Interrupt" => (TerminalEventKind.Finished, ""),
            "StopFailure" => (Text(root, "error_type") == "rate_limit" ? TerminalEventKind.OutOfLimit : TerminalEventKind.Failed, ""),
            _ => null,
        };

        return found is { } one ? new TerminalEvent(one.Kind, Short(one.Detail), now, ConversationIn(root)) : null;
    }

    public string ToJson()
    {
        var root = new JsonObject
        {
            ["kind"] = char.ToLowerInvariant(Kind.ToString()[0]) + Kind.ToString()[1..],
            ["detail"] = Detail,
            ["at"] = At,
        };
        if (Conversation.Length > 0)
        {
            root["conversation"] = Conversation;
        }

        return root.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n";
    }

    /// Never throws: a broken or unknown file is no event.
    public static TerminalEvent? FromJson(string? json)
    {
        if (Parse(json) is not { } root
            || Enum.GetNames<TerminalEventKind>().FirstOrDefault(name => name.Equals(Text(root, "kind"), StringComparison.OrdinalIgnoreCase)) is not { } kind
            || root["at"] is not JsonValue at
            || !at.TryGetValue<long>(out var time))
        {
            return null;
        }

        return new TerminalEvent(Enum.Parse<TerminalEventKind>(kind), Short(Text(root, "detail") ?? ""), time, ConversationIn(root, "conversation"));
    }

    /// A tool that stops the turn until the person answers, such as a question with choices, says
    /// that the session waits (RESEARCH, D-539). A tool the description does not name says its name.
    private static (TerminalEventKind Kind, string Detail) ToolEvent(AgentDescription agent, string tool, JsonObject? input)
    {
        if (agent.Questions.Contains(tool))
        {
            return (TerminalEventKind.AsksQuestion, "");
        }

        if (!agent.Tools.TryGetValue(tool, out var meaning))
        {
            return (TerminalEventKind.Using, ToolName(tool));
        }

        var text = meaning.Fields.Select(field => Text(input, field)).FirstOrDefault(value => value is not null);
        return (meaning.Does, meaning.Detail switch
        {
            ToolDetail.File => NameOf(text ?? ""),
            ToolDetail.Patch => NameOf(FileOfPatch(text)),
            ToolDetail.Host => Host(text),
            _ => FirstLine(text),
        });
    }

    /// The first file of a patch: «*** Update File: src/a.cs». Nothing else of the patch is read.
    private static string FileOfPatch(string? patch)
    {
        const string mark = " File: ";
        var line = (patch ?? "").Split('\n').FirstOrDefault(one => one.StartsWith("*** ", StringComparison.Ordinal) && one.Contains(mark, StringComparison.Ordinal));
        return line is null ? "" : line[(line.IndexOf(mark, StringComparison.Ordinal) + mark.Length)..].Trim();
    }

    /// The name of the file only: a folder may hold names the person would not show.
    private static string NameOf(string path)
    {
        var cut = path.TrimEnd('/', '\\');
        var at = cut.LastIndexOfAny(['/', '\\']);
        return at >= 0 ? cut[(at + 1)..] : cut;
    }

    private static string Host(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : "";

    /// A tool of a server is named mcp__server__tool: the tool part says the most.
    private static string ToolName(string tool)
    {
        var at = tool.LastIndexOf("__", StringComparison.Ordinal);
        return tool.StartsWith("mcp__", StringComparison.Ordinal) && at > 4 ? tool[(at + 2)..] : tool;
    }

    private static string FirstLine(string? text)
    {
        var line = (text ?? "").Trim();
        var end = line.IndexOfAny(['\r', '\n']);
        return end >= 0 ? line[..end] : line;
    }

    /// One line, spaces squeezed, at most DetailLength characters with the ellipsis.
    public static string Short(string text)
    {
        var line = new StringBuilder();
        foreach (var c in text)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                if (line.Length > 0 && line[^1] != ' ')
                {
                    line.Append(' ');
                }
            }
            else
            {
                line.Append(c);
            }
        }

        var clean = line.ToString().TrimEnd();
        return clean.Length <= DetailLength ? clean : clean[..(DetailLength - 1)].TrimEnd() + "…";
    }

    /// The id of a conversation is a GUID; anything else is ignored, because it becomes an argument
    /// of Claude Code at the next start.
    private static string ConversationIn(JsonObject root, string key = "session_id") =>
        Guid.TryParseExact(Text(root, key), "D", out _) ? Text(root, key)! : "";

    private static JsonObject? Parse(string? json)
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

    private static string? Text(JsonObject? root, string key) =>
        root?[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}

/// The settings a session of the terminal starts with, through --settings: the hook of the
/// terminal for every event it needs. Claude Code adds these hooks to the ones of the person and of
/// the plugins, and settings.json is not touched. async keeps the session from waiting, and an
/// async hook decides no permission.
public static class TerminalHooks
{
    /// A rule that lets Claude Code read the pictures of this session and change nothing there. An
    /// added folder (--add-dir) gave it full access and a question at every start (D-451). Signs
    /// that mean something in a rule become "?", which stands for any one character.
    public static string PicturesRule(string picturesFolder)
    {
        var path = picturesFolder.Replace('\\', '/').TrimEnd('/');
        if (path.Length > 1 && path[1] == ':')
        {
            path = "/" + char.ToLowerInvariant(path[0]) + path[2..];
        }

        var safe = string.Concat(path.Select(sign => "()[]{}*?!#".Contains(sign) ? '?' : sign));
        return $"Read(/{safe}/**)";
    }

    public static string SettingsJson(string bridgeExePath)
    {
        var events = new JsonObject();
        foreach (var name in TerminalEvent.HookEvents)
        {
            events[name] = new JsonArray(new JsonObject
            {
                ["hooks"] = new JsonArray(new JsonObject
                {
                    ["type"] = "command",
                    ["command"] = bridgeExePath,
                    ["args"] = new JsonArray(TerminalEvent.HookArgument),
                    ["async"] = true,
                }),
            });
        }

        return new JsonObject { ["hooks"] = events }.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }) + "\n";
    }
}

/// What a running session of Claude Code is doing, from its title and its last hook event (D-352,
/// D-360). Times are in milliseconds. seenAt is when the person last looked at the session, and
/// answeredAt when the person last typed into it: a question that came before is answered.
///
/// After Esc on a permission prompt Claude Code calls no hook (RESEARCH), so "waiting" would stay
/// for ever. Typing into the session is what ends it: that is how the person answers.
public static class TerminalPulse
{
    /// Whether the person sees the open session: the window is on screen and in focus, with the
    /// keyboard. A window left open under a browser is on screen, yet nobody looks at it; counted as
    /// seen, it turned every "done" there into nothing (D-389).
    public static bool Sees(bool inView, bool inFocus) => inView && inFocus;

    public static TerminalActivity Of(ClaudeTitle? title, TerminalEvent? last, long seenAt, long answeredAt)
    {
        // A title that asks stays until the question is answered, so a key that only moves in the
        // list of answers changes nothing.
        if (title is { Asks: true } || (last is { IsWaiting: true } && last.At > answeredAt))
        {
            return TerminalActivity.Waiting;
        }

        if (title is { Working: true })
        {
            return TerminalActivity.Working;
        }

        return last is { IsEnd: true } && last.At > seenAt ? TerminalActivity.Done : TerminalActivity.Idle;
    }

    /// What the second line of the row says the session does (D-661); null when it does nothing of
    /// its own now. The line is always in sight, so it says only what is true at this moment:
    /// - a session that waits with no event of its own asks a question, only its title told so;
    /// - a session that works again after an answer or a new message thinks, whatever came before;
    /// - at rest only a turn that broke has something to say.
    public static TerminalEvent? Says(TerminalActivity activity, TerminalEvent? last) => activity switch
    {
        TerminalActivity.Waiting => last is { IsWaiting: true } ? last : new TerminalEvent(TerminalEventKind.AsksQuestion, "", last?.At ?? 0),
        TerminalActivity.Working => last is { IsWaiting: false, IsEnd: false } ? last : new TerminalEvent(TerminalEventKind.Thinking, "", last?.At ?? 0),
        _ => last is { Kind: TerminalEventKind.Failed or TerminalEventKind.OutOfLimit } ? last : null,
    };

    /// Whether input that went to the program was typed by the person. The terminal also sends
    /// sequences of its own: focus in and out, answers about the cursor. Those are control
    /// sequences (ESC [ ... final) and say nothing. Arrows are such sequences too, but a prompt is
    /// answered with Enter, a digit or Esc, and those count, also when the key itself comes as a
    /// sequence (IsKeyWithSign).
    public static bool IsTyped(string input)
    {
        for (var at = 0; at < input.Length; at++)
        {
            if (input[at] != '\u001b' || at + 1 >= input.Length)
            {
                return true;
            }

            if (input[at + 1] == 'O' && at + 2 < input.Length)
            {
                at += 2;
                continue;
            }

            if (input[at + 1] != '[')
            {
                return true;
            }

            // Parameters and intermediates, then the final character.
            var end = at + 2;
            while (end < input.Length && input[end] is >= ' ' and <= '?')
            {
                end++;
            }

            if (end >= input.Length || input[end] is < '@' or > '~')
            {
                return true;
            }

            if (IsKeyWithSign(input[(at + 2)..end], input[end]))
            {
                return true;
            }

            at = end;
        }

        return false;
    }

    /// Whether a sequence is a key with a sign that went down. The pseudo console of Windows asks the
    /// terminal for every key as ESC [ key ; scan ; sign ; down ; state ; count _, and a program may
    /// ask for the kitty protocol: ESC [ sign:other ; modifiers:event u, where event 3 is a key let
    /// go. An arrow, F2 or Shift alone has no sign.
    private static bool IsKeyWithSign(string parameters, char final)
    {
        var parts = parameters.Split(';');
        return final switch
        {
            '_' => NumberAt(parts, 3) == 1 && NumberAt(parts, 2) > 0,
            'u' => IsKittySign(NumberAt(parts, 0)) && (parts.Length < 2 || NumberAt(parts[1].Split(':'), 1) != KittyLetGo),
            _ => false,
        };
    }

    private const int KittyLetGo = 3;

    /// The kitty protocol gives keys with no sign the numbers of a private range of Unicode; the
    /// digits, the signs and Enter of the number pad stand there too.
    private static bool IsKittySign(int key) => key is (> 0 and < 0xE000) or (>= 57399 and <= 57416) or > 0xF8FF;

    /// The number at this place, up to the first colon; 0 when there is none.
    private static int NumberAt(string[] parts, int at) =>
        at < parts.Length && int.TryParse(parts[at].Split(':')[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number) ? number : 0;
}
