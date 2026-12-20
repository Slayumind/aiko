using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiko.Core;

/// What Aiko reads in the file Codex keeps of a session, one JSON record a line (AIKO-716): the
/// limits here, the tokens in SpendReader. OpenAI does not promise the format, so a record Aiko does
/// not know says nothing and never becomes a zero. The talk around it is left. Rows:
/// spec/cases/agent-limits.
public static class CodexJournal
{
    /// The name of this format in the description of an agent (AgentJournal).
    public const string Format = "codex";

    private static readonly string[] Windows = ["primary", "secondary"];

    /// The limits after these lines: the newest record wins, and before is what other files said.
    public static LimitSnapshot Limits(string text, LimitSnapshot before)
    {
        var known = before;
        foreach (var line in text.Split('\n').Where(line => line.Contains("\"rate_limits\"", StringComparison.Ordinal)))
        {
            if (Record(line, "event_msg") is not { } record || Text(record.Payload["type"]) != "token_count"
                || record.Payload["rate_limits"] is not JsonObject limits || record.At < known.ReceivedAt)
            {
                continue;
            }

            var windows = Windows.Select(name => Window(limits[name])).OfType<LimitWindow>().ToList();
            if (windows.Count > 0)
            {
                known = new LimitSnapshot(before.Environment, LimitSource.SessionFile, record.At, windows);
            }
            else if (Text(limits["rate_limit_reached_type"]) is { Length: > 0 } && known.HasData)
            {
                known = Full(known, record.At);
            }
        }

        return known;
    }

    /// The agent says that the limit is out and gives no percent: the fuller window is at its end.
    private static LimitSnapshot Full(LimitSnapshot known, DateTimeOffset at)
    {
        var fullest = known.Windows.MaxBy(window => window.Percent).Kind;
        return known with
        {
            ReceivedAt = at,
            Windows = [.. known.Windows.Select(window => window.Kind == fullest ? window with { Percent = 100 } : window)],
        };
    }

    /// A window is known by its length. Null for another length, and for one without its numbers.
    private static LimitWindow? Window(JsonNode? node)
    {
        if (node is not JsonObject window || Number(window["used_percent"]) is not { } percent || Number(window["resets_at"]) is not { } resets)
        {
            return null;
        }

        LimitKind? kind = Number(window["window_minutes"]) switch
        {
            300 => LimitKind.FiveHour,
            10080 => LimitKind.SevenDay,
            _ => null,
        };
        return kind is { } known ? new LimitWindow(known, Percentage.FromDouble(percent), DateTimeOffset.FromUnixTimeSeconds((long)Math.Floor(resets))) : null;
    }

    /// One record of this type with its moment; null for another one, and for a line cut in the middle.
    internal static (DateTimeOffset At, JsonObject Payload)? Record(string line, string type)
    {
        try
        {
            return JsonNode.Parse(line) is JsonObject root && Text(root["type"]) == type && root["payload"] is JsonObject payload
                && DateTimeOffset.TryParse(Text(root["timestamp"]), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)
                ? (at, payload)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static double? Number(JsonNode? node) => node is JsonValue value && value.TryGetValue<double>(out var number) ? number : null;
}
