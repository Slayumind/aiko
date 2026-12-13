using System.Globalization;
using System.Text.Json.Nodes;

namespace Aiko.Core;

/// Which long-term facts each session has got whole, so a name said ten times brings its fact once.
/// The record is a file of its own beside the caches: losing it costs a line said twice.
public static class MemoryGiven
{
    /// How long a session is remembered after a fact last came to it.
    public static readonly TimeSpan Kept = TimeSpan.FromDays(8);

    /// Facts that come with one message. The rest come with the next one that names them.
    public const int MostAtOnce = 5;

    /// The long-term facts the message names and the session has not got, the ones that came up last
    /// first, and the new record. Record is null when nothing is given.
    public static (IReadOnlyList<MemoryFact> Facts, string? Record) OnPrompt(
        MemoryFile memory, string prompt, string? session, string? record, DateTimeOffset now)
    {
        var sessions = Read(record, now);
        var had = sessions.FirstOrDefault(entry => entry.Session == session)?.Ids ?? [];
        var facts = memory.Facts
            .Where(fact => fact.LongTerm && !MemoryRules.AlwaysWhole(fact) && !had.Contains(fact.Id))
            .Where(fact => fact.Keys.Any(key => MemoryRules.KeyMatches(key, prompt)))
            .OrderByDescending(fact => fact.Seen)
            .ThenBy(fact => fact.Number)
            .Take(MostAtOnce)
            .ToList();
        if (facts.Count == 0 || session is null)
        {
            return (facts, null);
        }

        var entry = new Entry(session, now, [.. had, .. facts.Select(fact => fact.Id)]);
        return (facts, Write([.. sessions.Where(other => other.Session != session), entry]));
    }

    /// A context that was cut has lost the facts, so they may come again. Null when the record stays
    /// as it is: a session that only goes on still has them.
    public static string? OnStart(string? session, string? source, string? record, DateTimeOffset now)
    {
        var sessions = Read(record, now);
        return source == "compact" && sessions.Any(entry => entry.Session == session)
            ? Write([.. sessions.Where(entry => entry.Session != session)])
            : null;
    }

    private sealed record Entry(string Session, DateTimeOffset At, IReadOnlyList<string> Ids);

    private static List<Entry> Read(string? record, DateTimeOffset now)
    {
        try
        {
            return record is null ? [] : [.. (JsonNode.Parse(record) as JsonArray ?? []).Select(EntryIn).OfType<Entry>().Where(entry => now - entry.At < Kept)];
        }
        catch (System.Text.Json.JsonException)
        {
            return [];
        }
    }

    private static Entry? EntryIn(JsonNode? node) =>
        node is JsonObject entry
        && Text(entry["session"]) is { } session
        && DateTimeOffset.TryParse(Text(entry["at"]), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)
        && entry["ids"] is JsonArray ids
            ? new Entry(session, at, [.. ids.Select(Text).OfType<string>()])
            : null;

    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static string Write(IReadOnlyList<Entry> entries)
    {
        var list = new JsonArray();
        foreach (var entry in entries)
        {
            var ids = new JsonArray();
            foreach (var id in entry.Ids)
            {
                ids.Add(JsonValue.Create(id));
            }

            list.Add((JsonNode)new JsonObject
            {
                ["session"] = entry.Session,
                ["at"] = entry.At.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                ["ids"] = ids,
            });
        }

        return list.ToJsonString();
    }
}
