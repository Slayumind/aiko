using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiko.Core.Guard;

/// A question of the hook to the owner: may this command run once (D-594). The bridge writes it
/// into the file of the session in the folder of permissions; the window shows it as a strip above
/// the input of that session and writes the answer beside it. Times are in milliseconds.
public sealed record GuardAsk(string Id, GuardKind Kind, string Command, string Folder, long AskedAt)
{
    /// How long the hook waits for an answer; without one the command does not run.
    public static readonly TimeSpan Wait = TimeSpan.FromMinutes(30);

    /// The timeout of the hook in Claude Code, in seconds: a minute more than the wait, so the hook
    /// always answers itself. A timeout of the hook is a refusal too (onFailure: block).
    public const int HookTimeout = 31 * 60;

    public long ExpiresAt => AskedAt + (long)Wait.TotalMilliseconds;

    public bool Expired(long now) => now >= ExpiresAt;

    /// The file of one question of a session: «session.question.ask.json». Each question has its
    /// own file, so subagents of one session that ask at once do not write over each other. Null for
    /// a session id Aiko does not give.
    public static string? AskFile(string? session, string id) => Name(session, id, ".ask.json");

    /// The file of the answer to one question.
    public static string? AnswerFile(string? session, string id) => Name(session, id, ".answer.json");

    /// The session and the question of a file of a question; null for any other file.
    public static (string Session, string Id)? OfAskFile(string name)
    {
        const string end = ".ask.json";
        if (!name.EndsWith(end, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var stem = name[..^end.Length];
        var dot = stem.LastIndexOf('.');
        return dot > 0 && dot < stem.Length - 1 ? (stem[..dot], stem[(dot + 1)..]) : null;
    }

    private static string? Name(string? session, string id, string end) =>
        Terminal.TerminalEvent.FileName(session) is { } file && id.Length > 0 && id.All(char.IsAsciiLetterOrDigit) ? file[..^5] + "." + id + end : null;

    /// The file of the kinds the owner allowed for the whole session (D-598).
    public static string? AllowFile(string? session) => Terminal.TerminalEvent.FileName(session) is { } file ? file[..^5] + ".allow.json" : null;

    /// Whether a file of the folder of permissions is left from an earlier run of the window: an
    /// allowance (D-598), or a question that expired because its hook was stopped with the session
    /// and could not take it away. An answer goes with its question.
    public static bool IsLeftover(string name, string? text, long now) =>
        name.EndsWith(".allow.json", StringComparison.OrdinalIgnoreCase)
        || OfAskFile(name) is not null && (FromJson(text)?.Expired(now) ?? true);

    public string ToJson() =>
        new JsonObject
        {
            ["id"] = Id,
            ["kind"] = Kind.ToString(),
            ["command"] = Command,
            ["folder"] = Folder,
            ["askedAt"] = AskedAt,
        }.ToJsonString(Options) + "\n";

    /// Never throws: a broken file is no question.
    public static GuardAsk? FromJson(string? json)
    {
        try
        {
            if (json is null || JsonNode.Parse(json) is not JsonObject root
                || root["id"]?.GetValue<string>() is not { Length: > 0 } id
                || !Enum.TryParse<GuardKind>(root["kind"]?.GetValue<string>(), out var kind))
            {
                return null;
            }

            return new GuardAsk(id, kind, root["command"]?.GetValue<string>() ?? "", root["folder"]?.GetValue<string>() ?? "", root["askedAt"]?.GetValue<long>() ?? 0);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    internal static readonly JsonSerializerOptions Options = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
}

/// The owner's answer to one question, by its id: allow once, allow this kind for the session
/// (D-598), or refuse.
public sealed record GuardAnswer(string Id, bool Allow, long At, bool ForSession = false)
{
    public string ToJson() =>
        new JsonObject { ["id"] = Id, ["allow"] = Allow, ["at"] = At, ["session"] = ForSession }.ToJsonString(GuardAsk.Options) + "\n";

    public static GuardAnswer? FromJson(string? json)
    {
        try
        {
            return json is not null && JsonNode.Parse(json) is JsonObject root && root["id"]?.GetValue<string>() is { Length: > 0 } id && root["allow"] is JsonValue allow
                ? new GuardAnswer(id, allow.GetValue<bool>(), root["at"]?.GetValue<long>() ?? 0, root["session"]?.GetValue<bool>() == true)
                : null;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}

/// The kinds of commands the owner allowed for one session (D-598): the window writes them when
/// the owner answers Ctrl+Y, the hook lets a command of such a kind run without a question. The
/// file lives as long as the session in the window: it goes when the session closes and when the
/// window starts, so a new session asks again.
public sealed record GuardAllowance(IReadOnlySet<GuardKind> Kinds)
{
    public static readonly GuardAllowance None = new(new HashSet<GuardKind>());

    public bool Has(GuardKind kind) => Kinds.Contains(kind);

    public GuardAllowance With(GuardKind kind) => new(new HashSet<GuardKind>(Kinds) { kind });

    public string ToJson() =>
        new JsonObject { ["kinds"] = new JsonArray([.. Kinds.Order().Select(kind => (JsonNode)kind.ToString())]) }.ToJsonString(GuardAsk.Options) + "\n";

    /// Never throws: a broken or missing file allows nothing.
    public static GuardAllowance FromJson(string? json)
    {
        try
        {
            if (json is null || JsonNode.Parse(json)?["kinds"] is not JsonArray kinds)
            {
                return None;
            }

            return new(kinds.Select(kind => Enum.TryParse<GuardKind>(kind?.GetValue<string>(), out var one) ? one : (GuardKind?)null)
                .OfType<GuardKind>().ToHashSet());
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException)
        {
            return None;
        }
    }
}

/// How the hook ends.
public enum GuardVerdict
{
    /// Not a command the guard asks about: no output, Claude Code goes on as it would.
    Pass,

    /// The owner allowed it once in Aiko.
    Allowed,

    /// The owner allowed this kind of command for the whole session in Aiko (D-598).
    AllowedForSession,

    /// The owner refused in Aiko.
    Refused,

    /// Thirty minutes went by without an answer.
    Expired,

    /// The session is not in the terminal of Aiko: Claude Code asks the owner itself.
    AskClaude,
}

/// The hook before a command (D-594). The rules are here; the bridge only reads the input, writes
/// the question, waits for the answer and prints what this class says.
public static class GuardHook
{
    /// The argument the bridge answers to with this hook.
    public const string Argument = "guard";

    /// The tools whose command the hook reads.
    public const string Matcher = "Bash|PowerShell";

    /// The shell behind the tool Bash: an agent that runs the shell of the system calls PowerShell by
    /// that name on Windows, and its escapes are other ones.
    public static GuardShell BashOf(AgentDescription agent, PlatformConventions platform) =>
        agent.SystemShell && platform.FallbackShell.Kind == ClaudeShell.PowerShell ? GuardShell.PowerShell : GuardShell.Bash;

    /// The command, its folder and the shell of the tool from the hook input; null for input that
    /// is not a call of Bash or PowerShell. bash is the shell behind the tool Bash.
    public static (string Command, string Folder, GuardShell Shell)? Read(string? input, GuardShell bash = GuardShell.Bash)
    {
        try
        {
            if (input is null || JsonNode.Parse(input) is not JsonObject root)
            {
                return null;
            }

            GuardShell? shell = root["tool_name"]?.GetValue<string>() switch
            {
                "Bash" => bash,
                "PowerShell" => GuardShell.PowerShell,
                _ => null,
            };
            if (shell is null)
            {
                return null;
            }

            return (root["tool_input"]?["command"]?.GetValue<string>() ?? "", root["cwd"]?.GetValue<string>() ?? "", shell.Value);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    /// The output for an agent. One with hooks of its own rules takes a yes as silence: Codex reads
    /// "allow" only together with a changed command, and "ask" as a failed hook that lets the command
    /// run, so a command outside the terminal of Aiko is refused there.
    public static string? Output(GuardVerdict verdict, GuardRisk? risk, AgentDescription agent) =>
        !agent.ReviewsHooks ? Output(verdict, risk)
            : verdict is GuardVerdict.Allowed or GuardVerdict.AllowedForSession ? null
            : Output(verdict == GuardVerdict.AskClaude ? GuardVerdict.Refused : verdict, risk);

    /// The output for Claude Code; null for Pass, which prints nothing.
    public static string? Output(GuardVerdict verdict, GuardRisk? risk)
    {
        var command = risk?.Command ?? "";
        (string Decision, string Reason)? said = verdict switch
        {
            GuardVerdict.Allowed => ("allow", $"The owner allowed this command once in Aiko: {command}"),
            GuardVerdict.AllowedForSession => ("allow", $"The owner allowed this kind of command for this session in Aiko: {command}"),
            GuardVerdict.Refused => ("deny", $"The owner refused this command in Aiko: {command}. Do not run it in another way. Say what is left undone and go on without it."),
            GuardVerdict.Expired => ("deny", $"Nobody answered in Aiko within {(int)GuardAsk.Wait.TotalMinutes} minutes, so this command did not run: {command}. Do not run it in another way. Tell the owner it waits for his yes."),
            GuardVerdict.AskClaude => ("ask", $"Aiko: {Why(risk?.Kind)}. Allow it once only if you meant it."),
            _ => null,
        };
        if (said is not { } one)
        {
            return null;
        }

        return new JsonObject
        {
            ["hookSpecificOutput"] = new JsonObject
            {
                ["hookEventName"] = "PreToolUse",
                ["permissionDecision"] = one.Decision,
                ["permissionDecisionReason"] = one.Reason,
            },
        }.ToJsonString(GuardAsk.Options);
    }

    /// The text of a failed hook, for stderr with exit code 2: a failure is a refusal.
    public const string FailedReason = "Aiko could not check this command, so it did not run. Ask the owner to run it himself.";

    /// What cannot be undone, in the words of the hook.
    public static string Why(GuardKind? kind) => kind switch
    {
        GuardKind.Push => "git push sends the commits away; only a new commit can take them back",
        GuardKind.ResetHard => "git reset --hard drops the changes that were not committed",
        GuardKind.Clean => "git clean -f deletes the files git does not track",
        GuardKind.RemoveTree => "a recursive delete removes a whole folder",
        GuardKind.RemoveOutside => "this deletes files outside the folder of the project",
        GuardKind.Unread => "Aiko cannot read this command, so it cannot tell what it does",
        _ => "this command cannot be undone",
    };

    /// The verdict from the answer the window wrote, if any, for the question asked.
    public static GuardVerdict? Answered(GuardAsk ask, GuardAnswer? answer, long now) =>
        answer is not null && answer.Id == ask.Id
            ? !answer.Allow ? GuardVerdict.Refused : answer.ForSession ? GuardVerdict.AllowedForSession : GuardVerdict.Allowed
            : ask.Expired(now) ? GuardVerdict.Expired : null;

    /// Before a question: a kind the owner allowed for this session runs without one (D-598).
    public static GuardVerdict? Allowed(GuardRisk risk, GuardAllowance allowance) =>
        allowance.Has(risk.Kind) ? GuardVerdict.AllowedForSession : null;
}
