using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiko.Core.Terminal;

/// The talk with an agent about the hooks of Aiko: which of those given with its start the person has
/// let run. The agent answers itself (its app server, one JSON line each way), so Aiko does not read
/// its files, and the answer is there before the first message of a session.
public static class HooksReview
{
    private const int AskId = 2;

    /// What is written to the agent, line by line.
    public static IReadOnlyList<string> Lines(string folder) =>
    [
        Line(new JsonObject
        {
            ["id"] = 1,
            ["method"] = "initialize",
            ["params"] = new JsonObject { ["clientInfo"] = new JsonObject { ["name"] = "aiko", ["version"] = "1" } },
        }),
        Line(new JsonObject { ["method"] = "initialized" }),
        Line(new JsonObject { ["id"] = AskId, ["method"] = "hooks/list", ["params"] = new JsonObject { ["cwds"] = new JsonArray(folder) } }),
    ];

    /// True when every hook given with the start is trusted, false when one is not or the agent cannot
    /// say. Null for a line that is not the answer.
    public static bool? Trusted(string line)
    {
        try
        {
            if (JsonNode.Parse(line) is not JsonObject answer || answer["id"] is not JsonValue id || !id.TryGetValue<int>(out var number) || number != AskId)
            {
                return null;
            }

            var given = (answer["result"]?["data"] as JsonArray ?? [])
                .SelectMany(folder => folder?["hooks"] as JsonArray ?? [])
                .Where(hook => (string?)hook?["source"] == "sessionFlags")
                .ToList();
            return given.Count > 0 && given.All(hook => (string?)hook?["trustStatus"] == "trusted");
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static string Line(JsonObject message) => message.ToJsonString();
}
