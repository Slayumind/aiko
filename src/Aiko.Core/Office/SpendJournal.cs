using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Aiko.Core.Office;

/// The tokens of one day for one place of the work (D-556): the environment, the folder the session
/// ran in, its deck and release, the skill and the subagent that worked, and the model. Four kinds of
/// tokens; no text of a conversation.
public sealed record SpendCount
{
    public required string Day { get; init; }

    public required string Environment { get; init; }

    public string? Folder { get; init; }

    public string? Deck { get; init; }

    public int? Release { get; init; }

    public string? Skill { get; init; }

    public string? Agent { get; init; }

    public string Model { get; init; } = "";

    /// Whose agent spent it (D-556, Harness for many): «claude» for the logs of Claude Code; another
    /// CLI writes its own name.
    public string Provider { get; init; } = SpendReader.Claude;

    public long Input { get; init; }

    public long CacheWrite { get; init; }

    public long CacheRead { get; init; }

    public long Output { get; init; }

    /// The same place of the work: the counters of two such records add up.
    public bool SamePlace(SpendCount other) =>
        Day == other.Day && Environment == other.Environment && Folder == other.Folder && Deck == other.Deck
        && Release == other.Release && Skill == other.Skill && Agent == other.Agent && Model == other.Model
        && Provider == other.Provider;
}

/// Where the reading of one conversation file stopped: the byte after the last whole line, and the
/// id of the last answer counted, because one answer is written as several lines.
public sealed record SpendPlace
{
    public long Offset { get; init; }

    public string? LastMessage { get; init; }

    /// What the head of a file of Codex said, for the answers after this place: the folder and the
    /// conversation of the session, the last model, and whether the model runs on this computer.
    public string? Folder { get; init; }

    public string? Session { get; init; }

    public string? Model { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Local { get; init; }

    /// A file shorter than where the reading stopped was written anew: it is read from the start.
    public SpendPlace In(long length) => length < Offset ? new SpendPlace() : this;
}

/// The journal of spend of one environment for one month, `spend-2026-12.json` beside its Office,
/// and the places where the reading stopped, `spend-read.json`. Rows: spec/cases/spend-journal.
public static class SpendJournal
{
    /// The month of the file a day goes to.
    public static string FileName(string day) => $"spend-{day[..7]}.json";

    public const string ReadFileName = "spend-read.json";

    /// The journal starts on this day: what Claude Code still keeps from before is not read (owner, 09.12).
    public static readonly DateOnly Start = new(2026, 12, 1);

    /// The counters of a file, or none for a missing or spoiled one.
    public static IReadOnlyList<SpendCount> Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            // The first files name no agent: only Claude Code was read then.
            return [.. (JsonSerializer.Deserialize(json, SpendJson.Default.SpendFile)?.Counts ?? [])
                .Select(count => string.IsNullOrEmpty(count.Provider) ? count with { Provider = SpendReader.Claude } : count)];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static string Write(IReadOnlyList<SpendCount> counts) =>
        JsonSerializer.Serialize(new SpendFile { Counts = [.. counts.OrderBy(c => c.Day, StringComparer.Ordinal)] }, SpendJson.Default.SpendFile) + "\n";

    /// New counters added to those of the file: the same place adds up, a new one is appended.
    public static IReadOnlyList<SpendCount> Merge(IReadOnlyList<SpendCount> counts, IEnumerable<SpendCount> added)
    {
        var all = counts.ToList();
        foreach (var count in added)
        {
            var at = all.FindIndex(c => c.SamePlace(count));
            if (at < 0)
            {
                all.Add(count);
                continue;
            }

            all[at] = all[at] with
            {
                Input = all[at].Input + count.Input,
                CacheWrite = all[at].CacheWrite + count.CacheWrite,
                CacheRead = all[at].CacheRead + count.CacheRead,
                Output = all[at].Output + count.Output,
            };
        }

        return all;
    }

    public static IReadOnlyDictionary<string, SpendPlace> ReadPlaces(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Dictionary<string, SpendPlace>();
        }

        try
        {
            return JsonSerializer.Deserialize(json, SpendJson.Default.DictionaryStringSpendPlace) ?? [];
        }
        catch (JsonException)
        {
            return new Dictionary<string, SpendPlace>();
        }
    }

    public static string WritePlaces(IReadOnlyDictionary<string, SpendPlace> places) =>
        JsonSerializer.Serialize(places.ToDictionary(p => p.Key, p => p.Value), SpendJson.Default.DictionaryStringSpendPlace) + "\n";

    /// The type of a subagent in the file Claude Code keeps beside its journal, «general-purpose».
    public static string? AgentType(string? meta)
    {
        try
        {
            return meta is not null && JsonNode.Parse(meta) is JsonObject root && root["agentType"] is JsonValue value
                && value.TryGetValue<string>(out var type) && type.Length > 0 ? type : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// The day of a moment of the transcript, in the time of this computer.
    public static string DayOf(DateTimeOffset at) => DateOnly.FromDateTime(at.ToLocalTime().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    internal sealed class SpendFile
    {
        public int Schema { get; set; } = 1;

        public IReadOnlyList<SpendCount> Counts { get; set; } = [];
    }
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(SpendJournal.SpendFile))]
[JsonSerializable(typeof(Dictionary<string, SpendPlace>))]
internal sealed partial class SpendJson : JsonSerializerContext;
