using System.Text.Json;
using System.Text.Json.Nodes;

namespace Aiko.Core.Office;

/// One piece of a file of Claude Code read from where the last reading stopped: its whole new lines
/// as text, how many bytes they took, the place it stopped before, and the subagent type when it is
/// the journal of a subagent.
public sealed record SpendChunk(string Text, long Bytes, SpendPlace From, string? Agent = null);

/// What the reading of a chunk gave: the counters and the place to start the next time.
public sealed record SpendRead(IReadOnlyList<SpendCount> Counts, SpendPlace Next);

/// The tokens of the answers in the journals of Claude Code (D-556). From each line it keeps only
/// the usage of an answer, its model, folder, session, skill and moment; a line it does not know,
/// or the text of a conversation, it leaves. One answer is written as several lines with the same
/// id: it counts once. The deck comes from the folder and the release from the link of the session
/// in the Office at the moment of reading. Rows: spec/cases/spend-journal.
public static class SpendReader
{
    /// The provider of the logs this reader reads.
    public const string Claude = "claude";

    /// Reads the whole lines of a chunk.
    public static SpendRead Read(SpendChunk chunk, string environment, OfficeData office)
    {
        var counts = new List<SpendCount>();
        var last = chunk.From.LastMessage;
        foreach (var line in chunk.Text.Split('\n'))
        {
            if (Answer(line) is not { } answer || answer.Id == last)
            {
                continue;
            }

            last = answer.Id;
            if (DateOnly.FromDateTime(answer.At.ToLocalTime().DateTime) < SpendJournal.Start)
            {
                continue;
            }

            var (deck, release) = Place(office, answer.Folder, answer.Session, answer.At);
            counts.Add(new SpendCount
            {
                Day = SpendJournal.DayOf(answer.At),
                Environment = environment,
                Folder = answer.Folder,
                Deck = deck,
                Release = release,
                Skill = answer.Skill,
                Agent = chunk.Agent,
                Model = answer.Model,
                Input = answer.Input,
                CacheWrite = answer.CacheWrite,
                CacheRead = answer.CacheRead,
                Output = answer.Output,
            });
        }

        var next = new SpendPlace
        {
            Offset = chunk.From.Offset + chunk.Bytes,
            LastMessage = last,
        };
        return new SpendRead(SpendJournal.Merge([], counts), next);
    }

    /// The tokens of the answers in a file of Codex (CodexJournal). The folder, the conversation and the
    /// provider stand in the head of the file, so the place keeps them for the next reading. sessionOf
    /// gives the session of Aiko by the conversation of Codex, for the release it works on.
    public static SpendRead ReadCodex(SpendChunk chunk, string environment, OfficeData office, AgentDescription agent, Func<string, string?> sessionOf)
    {
        var counts = new List<SpendCount>();
        var place = chunk.From;
        foreach (var line in chunk.Text.Split('\n'))
        {
            if (line.Contains("\"session_meta\"", StringComparison.Ordinal) && CodexJournal.Record(line, "session_meta") is { } head)
            {
                place = place with
                {
                    Folder = Text(head.Payload["cwd"]),
                    Session = Text(head.Payload["session_id"]),
                    Local = agent.Journal?.Local.Contains(Text(head.Payload["model_provider"]) ?? "") == true,
                };
            }
            else if (line.Contains("\"turn_context\"", StringComparison.Ordinal) && CodexJournal.Record(line, "turn_context") is { } turn)
            {
                place = place with { Model = Text(turn.Payload["model"]) ?? place.Model };
            }
            else if (line.Contains("\"token_usage_record\"", StringComparison.Ordinal) && CodexJournal.Record(line, "token_usage_record") is { } answer
                && answer.Payload["usage"] is JsonObject usage && Text(answer.Payload["response_id"]) is { } id && id != place.LastMessage)
            {
                place = place with { LastMessage = id };
                if (place.Local || DateOnly.FromDateTime(answer.At.ToLocalTime().DateTime) < SpendJournal.Start)
                {
                    continue;
                }

                var session = place.Session is { } conversation ? sessionOf(conversation) ?? conversation : null;
                var (deck, release) = Place(office, place.Folder, session, answer.At);
                var (read, write) = (Number(usage["cached_input_tokens"]), Number(usage["cache_write_input_tokens"]));
                counts.Add(new SpendCount
                {
                    Day = SpendJournal.DayOf(answer.At),
                    Environment = environment,
                    Folder = place.Folder,
                    Deck = deck,
                    Release = release,
                    Model = Text(answer.Payload["model"]) ?? place.Model ?? "",
                    Provider = agent.Id,

                    // Codex counts what came from the cache as input too.
                    Input = Math.Max(0, Number(usage["input_tokens"]) - read - write),
                    CacheWrite = write,
                    CacheRead = read,
                    Output = Number(usage["output_tokens"]),
                });
            }
        }

        return new SpendRead(SpendJournal.Merge([], counts), place with { Offset = chunk.From.Offset + chunk.Bytes });
    }

    /// How many of the new bytes are whole lines: up to the last line end, so a line Claude Code is
    /// still writing waits for the next reading.
    public static int WholeLines(ReadOnlySpan<byte> bytes) => bytes.LastIndexOf((byte)'\n') + 1;

    /// The deck of the folder and the release of the session at the time of the answer (D-611): the
    /// span of its link in the history, or the release of the card it worked on then; a session the
    /// history does not know yet keeps the link it has now.
    private static (string? Deck, int? Release) Place(OfficeData office, string? folder, string? session, DateTimeOffset at)
    {
        var span = session is null ? null : SessionHistory.Of(office, session, at);
        var known = office.SessionHistory?.Any(s => s.Session == session) == true;
        var link = span is null && session is not null && !known ? office.Sessions.FirstOrDefault(s => s.Session == session) : null;
        var deck = span?.Deck ?? link?.Deck ?? OfficeRefs.DeckOfFolder(office, folder)?.Code;
        var card = span?.Card ?? link?.Card;
        var release = span?.Release ?? link?.Release ?? (card is { } number ? office.FindCard(number)?.Release : null);
        return (deck, release);
    }

    private sealed record AnswerLine(string Id, DateTimeOffset At, string? Folder, string? Session, string? Skill, string Model, long Input, long CacheWrite, long CacheRead, long Output);

    private static AnswerLine? Answer(string line)
    {
        line = line.Trim();
        if (line.Length == 0 || !line.Contains("\"usage\"", StringComparison.Ordinal))
        {
            return null;
        }

        JsonObject? entry;
        try
        {
            entry = JsonNode.Parse(line) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }

        if (entry is null || Text(entry["type"]) != "assistant" || entry["message"] is not JsonObject message
            || message["usage"] is not JsonObject usage || Text(message["id"]) is not { } id
            || Text(entry["timestamp"]) is not { } stamp || !DateTimeOffset.TryParse(stamp, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var at))
        {
            return null;
        }

        return new AnswerLine(
            id,
            at,
            Text(entry["cwd"]),
            Text(entry["sessionId"]),
            Text(entry["attributionSkill"]),
            Text(message["model"]) ?? "",
            Number(usage["input_tokens"]),
            Number(usage["cache_creation_input_tokens"]),
            Number(usage["cache_read_input_tokens"]),
            Number(usage["output_tokens"]));
    }

    private static string? Text(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) && text.Length > 0 ? text : null;

    private static long Number(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<long>(out var number) ? number : 0;
}
