using System.Globalization;
using System.Text.Json.Nodes;

namespace Aiko.Core.Office;

/// Turns an Office file of schema 1 into schema 2 (D-588), on the JSON before it is read, so the
/// model knows only horizons. Schema 1 had a status (Backlog, Todo, Done), a focus (Today,
/// Tomorrow, Week with an order and a must mark) and a place in the status column. Nothing is
/// lost: a card in focus keeps its day and its order there; Backlog and To do without a day go to
/// Later, the cards of To do first, each kind in its old place; a done card stays done and keeps
/// its order in Today, so a card done today still stands there with its tick. The must mark is gone
/// (D-484 is replaced): Today is a promise by itself.
public static class OfficeMigration
{
    public const int HorizonSchema = 2;

    /// The JSON of an Office or an archive in schema 2, or the same text when it already is, or
    /// when it is not an object Aiko can read: the reader then calls it spoiled as before.
    public static string? ToHorizons(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return json;
        }

        JsonObject? root;
        try
        {
            root = JsonNode.Parse(json) as JsonObject;
        }
        catch (System.Text.Json.JsonException)
        {
            return json;
        }

        if (root is null || SchemaOf(root) >= HorizonSchema || root["cards"] is not JsonArray cards)
        {
            return json;
        }

        // A card that already has its horizon is of schema 2: a file without the schema key may
        // be either, and only what is old is turned.
        var old = cards.OfType<JsonObject>().Where(card => card["when"] is null).ToList();
        var later = old
            .Where(card => Text(card, "status") != "Done" && FocusOf(card) is null)
            .OrderBy(card => Text(card, "status") == "Todo" ? 0 : 1)
            .ThenBy(card => Number(card, "position"))
            .ThenBy(card => Number(card, "number"))
            .Select((card, index) => (card, index))
            .ToDictionary(pair => pair.card, pair => pair.index);

        foreach (var card in old)
        {
            var focus = FocusOf(card);
            var done = Text(card, "status") == "Done";
            var when = done ? "Done" : focus?.List ?? "Later";
            double order = later.TryGetValue(card, out var place) ? place : focus?.Order ?? Number(card, "position");
            card.Remove("status");
            card.Remove("focus");
            card.Remove("position");
            card["when"] = when;
            card["order"] = order;
        }

        root["schema"] = HorizonSchema;
        return root.ToJsonString();
    }

    private static int SchemaOf(JsonObject root) =>
        root["schema"] is JsonValue value && value.TryGetValue<int>(out var schema) ? schema : 1;

    private static (string List, double Order)? FocusOf(JsonObject card) =>
        card["focus"] is JsonObject focus && Text(focus, "list") is { } list && list is "Today" or "Tomorrow" or "Week"
            ? (list, Number(focus, "order"))
            : null;

    private static string? Text(JsonObject node, string key) =>
        node[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static double Number(JsonObject node, string key) =>
        node[key] is JsonValue value && double.TryParse(value.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : 0;
}
