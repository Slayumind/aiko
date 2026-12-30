using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiko.Core.Terminal;

/// Tells the agent that a message was dictated. A recogniser mishears names and terms, and an agent
/// that does not know it reads the wrong word as the wish of the person.
///
/// The window writes the mark when it sends dictated words: only the time, never the words. The hook
/// of the next message takes it away and gives the model one line of context. The file is named by
/// TerminalEvent.FileName. Rows: spec/cases/dictated-mark.
public static class DictatedMark
{
    /// A busy agent takes the next message late. A mark older than this belongs to a message that
    /// never reached the hook.
    public static readonly TimeSpan Kept = TimeSpan.FromMinutes(30);

    public const string Context =
        "Aiko voice: this message, or a part of it, was dictated and turned into text by a recogniser. "
        + "Words may be misheard, most often names, terms, commands and file names. Read them by their meaning and by the work at hand. "
        + "When a piece makes no sense and a wrong guess would change what you do, ask before you act and quote that piece word for word. "
        + "When the meaning is clear, just do the work and say nothing about the dictation.";

    public static string ToJson(DateTimeOffset now) => new JsonObject { ["at"] = now.ToUnixTimeMilliseconds() }.ToJsonString() + "\n";

    /// The line for the model, or null when there is no mark or it is not of this message.
    public static string? Said(string? json, DateTimeOffset now) =>
        At(json) is { } at && at <= now.ToUnixTimeMilliseconds() && now.ToUnixTimeMilliseconds() - at <= Kept.TotalMilliseconds ? Context : null;

    private static long? At(string? json)
    {
        try
        {
            return json is not null && JsonNode.Parse(json) is JsonObject root && root["at"] is JsonValue value && value.TryGetValue<long>(out var at) ? at : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
