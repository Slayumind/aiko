using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Aiko.Core.Office;

/// What a read of office.json or archive.json gave. Spoiled means the text was there and was not an
/// Office of a schema Aiko knows: the caller keeps that file aside as .bad before it writes, the
/// same rule as the memory (StoredFile).
public sealed record OfficeRead<T>(T Value, bool Spoiled);

/// office.json and archive.json. The text goes through the source generator, because the bridge
/// is published trimmed and cannot read JSON through reflection.
public static class OfficeFile
{
    public const string OfficeName = "office.json";

    public const string ArchiveName = "archive.json";

    public const string BackupsName = "backups";

    public static OfficeRead<OfficeData> ReadOffice(string? json)
    {
        var read = Read(OfficeMigration.ToHorizons(json), OfficeData.Empty, OfficeData.CurrentSchema, Info<OfficeData>(), data => data.Schema);
        return read with { Value = WithDefaults(read.Value) };
    }

    public static OfficeRead<OfficeArchive> ReadArchive(string? json)
    {
        var read = Read(OfficeMigration.ToHorizons(json), OfficeArchive.Empty, OfficeArchive.CurrentSchema, Info<OfficeArchive>(), archive => archive.Schema);
        return read with { Value = read.Value with { Cards = (read.Value.Cards ?? []).Select(WithDefaults).ToList() } };
    }

    /// The source generator sets a key that the file does not have to the empty value of its type,
    /// not to the default of the model: a release written without "moves" broke the roadmap, a file
    /// written before the daily norm read with a norm of 0, a card without a description lost the
    /// key on the next write. Every key gets the default of the model here.
    private static OfficeData WithDefaults(OfficeData office) => office with
    {
        Decks = (office.Decks ?? []).Select(d => d with
        {
            Icon = d.Icon ?? Deck.Icon,
            Color = OfficeDecks.StoredColor(d.Color ?? Deck.Color),
            Description = d.Description ?? "",
            Folders = d.Folders ?? [],
        }).ToList(),
        Cards = (office.Cards ?? []).Select(WithDefaults).ToList(),
        Releases = (office.Releases ?? []).Select(r => r with { Goal = r.Goal ?? "", Moves = r.Moves ?? [], Criteria = r.Criteria ?? [], Waves = r.Waves ?? [] }).ToList(),
        Sessions = office.Sessions ?? [],
        DailyNorm = office.DailyNorm > 0 ? office.DailyNorm : OfficeData.DefaultDailyNorm,
    };

    private static OfficeCard WithDefaults(OfficeCard card) => card with
    {
        Description = card.Description ?? "",
        Blocks = card.Blocks ?? [],
        Comments = (card.Comments ?? []).Select(c => c.Author is null ? c with { Author = Comment.Author } : c).ToList(),
    };

    /// Whether a change writes the file. Before is the text of what was read, Rolled the same after
    /// the day was brought to today, After the text the change gave. A file that reads well is
    /// written when anything differs. A spoiled file read as an empty Office: it is set aside and
    /// written over only when the change itself made something, never for a read or a refusal.
    public static bool NeedsWrite(string before, string rolled, string after, bool spoiled) =>
        spoiled ? after != rolled : after != before;

    /// The name a spoiled file is kept under: "office.json.bad", or "office.json.2.bad" and on when
    /// that is taken, so an older spoiled file is never written over.
    public static string BadName(string fileName, IEnumerable<string> namesInFolder)
    {
        var taken = namesInFolder.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var name = fileName + ".bad";
        for (var number = 2; taken.Contains(name); number++)
        {
            name = $"{fileName}.{number}.bad";
        }

        return name;
    }

    /// The defaults of the model, to read them from one place.
    private static readonly OfficeDeck Deck = new() { Code = "", Name = "" };

    private static readonly OfficeComment Comment = new() { Body = "", At = default };
    public static string Write(OfficeData data) =>
        JsonSerializer.Serialize(data with { Schema = OfficeData.CurrentSchema, NextCard = data.FirstFreeCard, NextRelease = data.FirstFreeRelease }, Info<OfficeData>())
        + Environment.NewLine;

    public static string Write(OfficeArchive archive) =>
        JsonSerializer.Serialize(archive with { Schema = OfficeArchive.CurrentSchema }, Info<OfficeArchive>())
        + Environment.NewLine;

    private static OfficeRead<T> Read<T>(string? json, T empty, int schema, JsonTypeInfo<T> info, Func<T, int> schemaOf)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new OfficeRead<T>(empty, Spoiled: false);
        }

        try
        {
            var value = JsonSerializer.Deserialize(json, info);
            return value is null || schemaOf(value) > schema
                ? new OfficeRead<T>(empty, Spoiled: true)
                : new OfficeRead<T>(value, Spoiled: false);
        }
        catch (JsonException)
        {
            return new OfficeRead<T>(empty, Spoiled: true);
        }
    }

    private static JsonTypeInfo<T> Info<T>() => (JsonTypeInfo<T>)Options.GetTypeInfo(typeof(T));

    /// The relaxed encoder keeps Cyrillic and quotes as they are: the person may read the file in
    /// a text editor, and it is never put into a web page.
    private static readonly JsonSerializerOptions Options = new()
    {
        TypeInfoResolver = OfficeJson.Default,
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(OfficeData))]
[JsonSerializable(typeof(OfficeArchive))]
internal sealed partial class OfficeJson : JsonSerializerContext;
