using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// The rules of the day, of the place of a card, of sessions, of the day plan and of ticks, from
/// spec/cases/office-day, office-place, office-sessions, office-day-plan, office-deck and the ticks
/// of office-release. A case is an Office as office.json writes it, one change and what must follow;
/// OfficeRuleCaseTests on the Mac reads the same files the same way.
public class OfficeRuleCaseTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 24, 10, 0, 0, TimeSpan.FromHours(1));

    [Theory]
    [InlineData("office-day", "cases")]
    [InlineData("office-place", "cases")]
    [InlineData("office-sessions", "cases")]
    [InlineData("office-day-plan", "cases")]
    [InlineData("office-release", "tick")]
    [InlineData("office-deck", "cases")]
    public void A_change_gives_the_same_Office_on_both_platforms(string folder, string key)
    {
        var rows = SpecCases.Json(folder).GetProperty(key).EnumerateArray().ToList();

        Assert.NotEmpty(rows);
        foreach (var row in rows)
        {
            Check(row, row.GetProperty("name").GetString()!);
        }
    }

    private static void Check(JsonElement row, string name)
    {
        var change = row.GetProperty("do");
        var op = change.GetProperty("op").GetString()!;
        if (op == "propose")
        {
            CheckPlan(row, change, name);
            return;
        }

        var before = new OfficeBook(
            ReadOffice(row.GetProperty("office")),
            row.TryGetProperty("archive", out var archived) ? ReadArchive(archived) : OfficeArchive.Empty);
        if (op == "nextCard")
        {
            var next = OfficeSessions.NextCard(before.Office, Int(change, "release"), Text(change, "session"), Maybe(change, "skip"));
            Assert.True(Maybe(row, "next") == next?.Number, name);
            return;
        }

        if (op == "holder")
        {
            var open = change.GetProperty("open").EnumerateArray().Select(s => s.GetString()!).ToHashSet();
            var holder = OfficeSessions.Holder(before.Office, Enum.Parse<WorkKind>(Text(change, "kind")), Int(change, "number"), open.Contains);
            var held = row.GetProperty("holder");
            Assert.True((held.ValueKind == JsonValueKind.Null ? null : held.GetString()) == holder?.Session, $"{name}: {holder?.Session}");
            return;
        }

        if (op == "panelStays")
        {
            Assert.True(row.GetProperty("stays").GetBoolean() == OfficeSessions.PanelStays(before.Office, change.GetProperty("worked").GetString(), change.GetProperty("open").GetString()), name);
            return;
        }

        var (after, refusal, count) = Apply(op, change, before);
        var expected = row.TryGetProperty("refusal", out var wanted) && wanted.ValueKind == JsonValueKind.String ? wanted.GetString() : null;
        Assert.True(string.Equals(expected, refusal?.ToString(), StringComparison.OrdinalIgnoreCase), $"{name}: {refusal}");
        if (row.TryGetProperty("count", out var number))
        {
            Assert.True(number.GetInt32() == count, name);
        }

        if (refusal is not null)
        {
            Assert.True(OfficeFile.Write(before.Office) == OfficeFile.Write(after.Office), name + ": a refusal changes nothing");
        }

        var office = JsonDocument.Parse(OfficeFile.Write(after.Office)).RootElement;
        CheckNumbered(row, "cards", office.GetProperty("cards"), name);
        CheckNumbered(row, "releases", office.GetProperty("releases"), name);
        if (row.TryGetProperty("after", out var root))
        {
            Assert.True(Matches(root, office), name + ": the Office");
        }

        if (row.TryGetProperty("sessions", out var sessions))
        {
            Assert.True(Matches(sessions, office.GetProperty("sessions")), name + ": sessions");
        }

        if (row.TryGetProperty("archived", out var left))
        {
            Assert.True(left.EnumerateArray().Select(n => n.GetInt32()).SequenceEqual(after.Archive.Cards.Select(c => c.Number)), name + ": archive");
        }
    }

    private static (OfficeBook Book, OfficeRefusal? Refusal, int Count) Apply(string op, JsonElement change, OfficeBook book)
    {
        var office = book.Office;
        var actor = change.TryGetProperty("actor", out var who) ? Enum.Parse<OfficeActor>(who.GetString()!) : OfficeActor.Owner;
        var now = change.TryGetProperty("now", out var at) ? at.GetDateTimeOffset() : Now;
        OfficeResult result;
        switch (op)
        {
            case "steps":
                (OfficeBook Book, OfficeRefusal? Refusal, int Count) stepped = (book, null, 0);
                foreach (var step in change.GetProperty("steps").EnumerateArray())
                {
                    stepped = Apply(Text(step, "op"), step, stepped.Book);
                    if (stepped.Refusal is not null)
                    {
                        break;
                    }
                }

                return stepped;
            case "roll":
                return (book with { Office = OfficeDay.Roll(office, Day(change, "today")) }, null, 0);
            case "keepOnly":
                return (book with { Office = OfficeSessions.KeepOnly(office, change.GetProperty("sessions").EnumerateArray().Select(s => s.GetString()!).ToHashSet()) }, null, 0);
            case "restore":
                var restored = OfficeArchiving.Restore(book, Int(change, "card"));
                return (restored.Book, restored.Refusal, 0);
            case "skip":
                result = OfficeDay.Skip(office, Int(change, "card"), Day(change, "today"));
                break;
            case "setRepeat":
                result = OfficeDay.SetRepeat(office, Int(change, "card"), Enum.Parse<CardRepeat>(Text(change, "repeat")), Day(change, "today"));
                break;
            case "move":
                result = OfficeCards.Move(office, Int(change, "card"), Enum.Parse<Horizon>(Text(change, "when")), now, Maybe(change, "before"));
                break;
            case "step":
                result = OfficeDay.Step(office, Int(change, "card"), Int(change, "direction"), now);
                break;
            case "drop":
                result = OfficeBoard.Drop(office, Int(change, "card"), Enum.Parse<Horizon>(Text(change, "when")), Maybe(change, "before"), now);
                break;
            case "tick":
                result = OfficeReleases.Tick(office, Int(change, "release"), Int(change, "criterion"), change.GetProperty("done").GetBoolean(), actor);
                break;
            case "addDeck":
                result = OfficeCards.AddDeck(office, ReadDeck(change.GetProperty("deck")), actor, change.TryGetProperty("elsewhere", out var elsewhere) ? elsewhere.EnumerateArray().Select(e => e.GetString()!).ToList() : null);
                break;
            case "editDeck":
                var edit = ReadDeck(change.GetProperty("change"), "X");
                result = OfficeCards.EditDeck(office, Text(change, "code"), d => d with { Code = edit.Code, Name = edit.Name, Kind = edit.Kind, Icon = edit.Icon, Color = edit.Color, Description = edit.Description }, actor);
                break;
            case "linkToCard":
                result = OfficeSessions.LinkToCard(office, Text(change, "session"), Int(change, "card"), now);
                break;
            case "take":
                result = OfficeSessions.Take(office, Text(change, "session"), Int(change, "card"), now);
                break;
            case "follow":
                result = new OfficeResult(OfficeSessions.Follow(office, Text(change, "session"), Int(change, "card")));
                break;
            default:
                throw new InvalidOperationException("Unknown change " + op);
        }

        return (book with { Office = result.Office }, result.Refusal, result.Count);
    }

    private static void CheckPlan(JsonElement row, JsonElement change, string name)
    {
        var offices = row.GetProperty("offices").EnumerateArray()
            .Select(o => new DayPlanOffice(Text(o, "environment"), ReadOffice(o.GetProperty("office")), o.GetProperty("here").GetBoolean()))
            .ToList();

        var plan = OfficeDayPlan.Propose(offices, Day(change, "today"));

        var expected = row.GetProperty("plan");
        Assert.True(Int(expected, "norm") == plan.Norm && Int(expected, "taken") == plan.Taken, name);
        Assert.Equal(
            expected.GetProperty("picks").EnumerateArray().Select(p => $"{p[0].GetString()} {p[1].GetInt32()} {p[2].GetString()}"),
            plan.Picks.Select(p => $"{p.Environment} {p.Card.Number} {p.Reason}"));
    }

    /// The cards (or releases) named by number in the case have the keys it gives.
    private static void CheckNumbered(JsonElement row, string key, JsonElement written, string name)
    {
        if (!row.TryGetProperty(key, out var expected))
        {
            return;
        }

        foreach (var item in expected.EnumerateObject())
        {
            var number = int.Parse(item.Name, CultureInfo.InvariantCulture);
            var found = written.EnumerateArray().FirstOrDefault(c => c.GetProperty("number").GetInt32() == number);
            Assert.True(found.ValueKind == JsonValueKind.Object && Matches(item.Value, found), $"{name}: {key} {number} is {found}");
        }
    }

    /// The expected keys are in the written JSON with the same values; null means the key is not there.
    private static bool Matches(JsonElement expected, JsonElement? actual) => expected.ValueKind switch
    {
        JsonValueKind.Null => actual is null || actual.Value.ValueKind == JsonValueKind.Null,
        JsonValueKind.Object => actual is { ValueKind: JsonValueKind.Object } found
            && expected.EnumerateObject().All(p => Matches(p.Value, found.TryGetProperty(p.Name, out var value) ? value : null)),
        JsonValueKind.Array => actual is { ValueKind: JsonValueKind.Array } list && list.GetArrayLength() == expected.GetArrayLength()
            && expected.EnumerateArray().Zip(list.EnumerateArray()).All(p => Matches(p.First, p.Second)),
        JsonValueKind.Number => actual is { ValueKind: JsonValueKind.Number } value && value.GetDouble() == expected.GetDouble(),
        _ => actual is { } same && same.ValueKind == expected.ValueKind && same.ToString() == expected.ToString(),
    };

    internal static OfficeData ReadOffice(JsonElement office)
    {
        var read = OfficeFile.ReadOffice(WithCardDefaults(office).ToJsonString());
        Assert.False(read.Spoiled);
        return read.Value;
    }

    internal static OfficeArchive ReadArchive(JsonElement cards)
    {
        var read = OfficeFile.ReadArchive(WithCardDefaults(new JsonObject { ["cards"] = JsonNode.Parse(cards.GetRawText()) }).ToJsonString());
        Assert.False(read.Spoiled);
        return read.Value;
    }

    /// A deck as office.json writes it; an edit may leave out its code.
    private static OfficeDeck ReadDeck(JsonElement deck, string code = "")
    {
        var node = JsonNode.Parse(deck.GetRawText())!.AsObject();
        node["code"] ??= code;
        var office = new JsonObject { ["decks"] = new JsonArray(node), ["cards"] = new JsonArray(), ["releases"] = new JsonArray() };
        return ReadOffice(JsonDocument.Parse(office.ToJsonString()).RootElement).Decks[0];
    }

    /// A card of a case may leave out its title and the moment it was made.
    private static JsonNode WithCardDefaults(object source)
    {
        var root = source is JsonElement element ? JsonNode.Parse(element.GetRawText())! : (JsonNode)source;
        foreach (var card in root["cards"]?.AsArray() ?? [])
        {
            card!["title"] ??= "Card " + card["number"];
            card["created"] ??= "2026-11-01T09:00:00+01:00";
        }

        return root;
    }

    private static int Int(JsonElement element, string key) => element.GetProperty(key).GetInt32();

    private static int? Maybe(JsonElement element, string key) =>
        element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : null;

    private static string Text(JsonElement element, string key) => element.GetProperty(key).GetString()!;

    private static DateOnly Day(JsonElement element, string key) =>
        DateOnly.ParseExact(Text(element, key), "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
