using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiko.Core.Terminal;

/// What the persona says once as a session nears the end of its limit (D-614). The prompt hook of
/// the persona reads the limits of the environment; at 75 % and at 90 % it gives the model one line
/// of context, once a step for each session and window of the limit. The model writes the words
/// itself, about the work at hand. At 100 % the session can no longer answer, so nothing is said.
public static class LimitVoice
{
    /// How long a session is remembered after it last heard of its limit.
    public static readonly TimeSpan Kept = TimeSpan.FromDays(8);

    /// One session and the last step it heard of, in which window of the limit.
    public sealed record Heard(string Session, LimitStep Step, DateTimeOffset? ResetsAt, DateTimeOffset At);

    /// The context for the model and the new record of what was heard, or nulls when there is
    /// nothing to say.
    public static (string? Context, string? Json) OnPrompt(string hookInput, LimitSnapshot? snapshot, string? heardJson, DateTimeOffset now)
    {
        if (SessionIn(hookInput) is not { } session || snapshot is null || LimitBadge.For(snapshot, now) is not { } badge || badge.Tone == LimitTone.Unknown)
        {
            return (null, null);
        }

        var step = BranchChips.Tone(badge.Percent);
        if (step is not (LimitStep.Near or LimitStep.Close))
        {
            return (null, null);
        }

        var heard = Read(heardJson).Where(entry => now - entry.At < Kept).ToList();
        var before = heard.FirstOrDefault(entry => entry.Session == session);
        if (before is not null && before.ResetsAt == badge.ResetsAt && before.Step >= step)
        {
            return (null, null);
        }

        heard.RemoveAll(entry => entry.Session == session);
        heard.Add(new Heard(session, step, badge.ResetsAt, now));
        return (Context(badge, now), Write(heard));
    }

    /// The line for the model, in English as every line of context.
    public static string Context(LimitBadge badge, DateTimeOffset now)
    {
        var window = badge.Kind == LimitKind.SevenDay ? "weekly" : "five-hour";
        var reset = badge.ResetsAt is { } at && at > now ? " It resets " + at.ToLocalTime().ToString("ddd HH:mm", CultureInfo.InvariantCulture) + "." : "";
        return string.Create(CultureInfo.InvariantCulture, $"Aiko limits: the {window} limit of this environment is at {badge.Percent} %.{reset} ")
            + "Say it once, in your own voice, in the opening italic line of your next reply, and tie it to the work at hand: "
            + "what you will finish first or do more carefully now. Write the words yourself and do not repeat them later. "
            + "Do not suggest moving the work to another environment.";
    }

    private static string? SessionIn(string hookInput)
    {
        try
        {
            return JsonNode.Parse(hookInput)?["session_id"]?.GetValue<string>() is { Length: > 0 } id ? id : null;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static List<Heard> Read(string? json)
    {
        if (json is null)
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<Heard>>(json, Options) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string Write(List<Heard> heard) => JsonSerializer.Serialize(heard, Options);

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };
}
