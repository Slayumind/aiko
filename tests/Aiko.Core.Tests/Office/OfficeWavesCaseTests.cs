using System.Text.Json;
using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// spec/cases/office-waves: the waves of a release (D-592).
public class OfficeWavesCaseTests
{
    private static readonly JsonElement Cases = SpecCases.Json("office-waves");
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    public static TheoryData<string> Names() => [.. Cases.GetProperty("cases").EnumerateArray().Select(c => c.GetProperty("name").GetString()!)];

    [Theory]
    [MemberData(nameof(Names))]
    public void The_waves_follow_the_case(string name)
    {
        var row = Cases.GetProperty("cases").EnumerateArray().First(c => c.GetProperty("name").GetString() == name);
        var office = Start();
        foreach (var step in row.GetProperty("steps").EnumerateArray())
        {
            var result = Apply(office, step);
            var refusal = step[step.GetArrayLength() - 1];
            Assert.True(
                refusal.ValueKind == JsonValueKind.Null ? result.Done : result.Refusal?.ToString() == Pascal(refusal.GetString()!),
                $"{step.GetRawText()}: {result.Refusal}");
            office = result.Office;
        }

        var waves = office.FindRelease(1)!.Waves.Select(w => $"{w.Id}:{w.Name}:{w.Live}");
        Assert.Equal(row.GetProperty("waves").EnumerateArray().Select(w => $"{w[0].GetInt32()}:{w[1].GetString()}:{w[2].GetBoolean()}"), waves);

        var cards = office.Cards.OrderBy(c => c.Number).Select(c => $"{c.Number}:{c.Wave}");
        Assert.Equal(row.GetProperty("cards").EnumerateArray().Select(c => $"{c[0].GetInt32()}:{Id(c[1])}"), cards);

        var groups = OfficeWaves.Groups(office, 1).Select(g => $"{g.Wave?.Id}:{string.Join(",", g.Cards.Select(c => c.Number).Order())}");
        Assert.Equal(row.GetProperty("groups").EnumerateArray().Select(g => $"{Id(g[0])}:{string.Join(",", g[1].EnumerateArray().Select(c => c.GetInt32()))}"), groups);
    }

    private static OfficeResult Apply(OfficeData office, JsonElement step)
    {
        var actor = step[step.GetArrayLength() - 2].GetString() switch
        {
            "owner" => OfficeActor.Owner,
            "asked" => OfficeActor.AgentOnRequest,
            _ => OfficeActor.Agent,
        };
        return step[0].GetString() switch
        {
            "add" => OfficeWaves.Add(office, 1, step[1].GetString()!, actor),
            "addTo" => OfficeWaves.Add(office, step[1].GetInt32(), step[2].GetString()!, actor),
            "rename" => OfficeWaves.Rename(office, 1, step[1].GetInt32(), step[2].GetString()!, actor),
            "delete" => OfficeWaves.Delete(office, 1, step[1].GetInt32(), actor),
            "live" => OfficeWaves.SetLive(office, 1, step[1].GetInt32(), step[2].GetBoolean(), Now, actor),
            "put" => OfficeWaves.Put(office, step[1].GetInt32(), Id(step[2])),
            "release" => OfficeCards.SetRelease(office, step[1].GetInt32(), Id(step[2]), actor),
            var other => throw new InvalidOperationException("Unknown step " + other),
        };
    }

    private static int? Id(JsonElement value) => value.ValueKind == JsonValueKind.Null ? null : value.GetInt32();

    private static string Pascal(string name) => char.ToUpperInvariant(name[0]) + name[1..];

    private static OfficeData Start() => new()
    {
        Decks = [new OfficeDeck { Code = "AIKO", Name = "Aiko" }],
        Releases =
        [
            new OfficeRelease { Number = 1, Deck = "AIKO", Name = "Studios" },
            new OfficeRelease { Number = 2, Deck = "AIKO", Name = "Old", ShippedAt = Now.AddDays(-30) },
        ],
        Cards = [.. Enumerable.Range(1, 4).Select(n => new OfficeCard
        {
            Number = n,
            Deck = "AIKO",
            Title = "Card " + n,
            Created = Now,
            Release = n <= 3 ? 1 : null,
        })],
    };
}
