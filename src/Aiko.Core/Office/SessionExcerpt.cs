using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiko.Core.Office;

/// The end of a session of Claude Code as plain lines for the judge (D-603): what the person wrote,
/// what the agent said, which tools it called and what they gave back. The file is the transcript
/// Claude Code keeps, one JSON object per line. Its format is Claude Code's own and may change, so
/// this is the one place that reads it: a line it does not know is skipped, never an error.
/// Rows: spec/cases/office-judge, "excerpt".
public static class SessionExcerpt
{
    public static string Of(string transcript, int length = OfficeJudge.ExcerptLength, int resultLength = OfficeJudge.ResultLength)
    {
        var lines = new List<string>();
        foreach (var raw in transcript.Split('\n'))
        {
            if (Parse(raw.Trim()) is not { } entry || entry["message"] is not JsonObject message)
            {
                continue;
            }

            var role = Text(entry["type"]) ?? Text(message["role"]);
            switch (message["content"])
            {
                case JsonValue value when value.TryGetValue<string>(out var words):
                    lines.Add(Said(role, words));
                    break;
                case JsonArray blocks:
                    lines.AddRange(blocks.OfType<JsonObject>().Select(block => Block(role, block, resultLength)).OfType<string>());
                    break;
            }
        }

        var text = string.Join("\n", lines.Where(line => line.Length > 0));
        return text.Length <= length ? text : text[^length..];
    }

    private static string? Block(string? role, JsonObject block, int resultLength) => Text(block["type"]) switch
    {
        "text" => Said(role, Text(block["text"]) ?? ""),
        "tool_use" => $"tool {Text(block["name"])}: {Cut(block["input"]?.ToJsonString() ?? "", resultLength)}",
        "tool_result" => "result: " + Cut(ResultText(block["content"]), resultLength),
        _ => null,
    };

    private static string Said(string? role, string words) =>
        words.Trim().Length == 0 ? "" : (role == "assistant" ? "agent: " : "person: ") + words.Trim();

    private static string ResultText(JsonNode? content) => content switch
    {
        JsonValue value when value.TryGetValue<string>(out var text) => text,
        JsonArray parts => string.Join("\n", parts.OfType<JsonObject>().Select(part => Text(part["text"])).OfType<string>()),
        _ => "",
    };

    /// A long result keeps its start and its end: the command and the verdict of a test run.
    private static string Cut(string text, int length)
    {
        text = text.Trim();
        if (text.Length <= length)
        {
            return text;
        }

        var half = length / 2;
        return new StringBuilder(text[..half]).Append(" … ").Append(text[^half..]).ToString();
    }

    private static JsonObject? Parse(string line)
    {
        if (line.Length == 0)
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(line) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
