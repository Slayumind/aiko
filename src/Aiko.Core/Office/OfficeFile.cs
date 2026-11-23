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
        var read = Read(json, OfficeData.Empty, OfficeData.CurrentSchema, Info<OfficeData>(), data => data.Schema);
        return read with { Value = WithLists(read.Value) };
    }

    /// The source generator sets a list that the file does not have to null, not to its empty
    /// default: a release written without "moves" would break the roadmap. Every list is there.
    private static OfficeData WithLists(OfficeData office) => office with
    {
        Decks = (office.Decks ?? []).Select(d => d.Folders is null ? d with { Folders = [] } : d).ToList(),
        Cards = (office.Cards ?? []).Select(c => c.Blocks is null || c.Comments is null ? c with { Blocks = c.Blocks ?? [], Comments = c.Comments ?? [] } : c).ToList(),
        Releases = (office.Releases ?? []).Select(r => r.Moves is null || r.Criteria is null ? r with { Moves = r.Moves ?? [], Criteria = r.Criteria ?? [] } : r).ToList(),
        Sessions = office.Sessions ?? [],
    };

    public static OfficeRead<OfficeArchive> ReadArchive(string? json) =>
        Read(json, OfficeArchive.Empty, OfficeArchive.CurrentSchema, Info<OfficeArchive>(), archive => archive.Schema);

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
