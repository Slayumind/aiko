using System.Globalization;
using System.Text.Json;
using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// The Office rules shared with the Mac, from spec/cases/office-*.
public class OfficeCaseTests
{
    [Fact]
    public void Checklist_items_are_read_the_same_way()
    {
        foreach (var row in SpecCases.Json("office-checklist").GetProperty("items").EnumerateArray())
        {
            var description = row.GetProperty("description").GetString()!;
            var expected = row.GetProperty("items").EnumerateArray()
                .Select(item => (item[0].GetString()!, item[1].GetBoolean()))
                .ToList();

            Assert.Equal(expected, Checklist.Items(description).Select(i => (i.Text, i.Done)).ToList());
            Assert.Equal(row.GetProperty("open").GetInt32(), Checklist.Open(description));
        }
    }

    [Fact]
    public void Checklist_changes_give_the_same_text()
    {
        foreach (var row in SpecCases.Json("office-checklist").GetProperty("changes").EnumerateArray())
        {
            var description = row.GetProperty("description").GetString()!;
            var after = row.GetProperty("change").GetString() switch
            {
                "set" => Checklist.Set(description, row.GetProperty("index").GetInt32(), row.GetProperty("done").GetBoolean()),
                "remove" => Checklist.Remove(description, row.GetProperty("index").GetInt32()),
                "add" => Checklist.Add(description, row.GetProperty("text").GetString()!),
                var other => throw new InvalidOperationException(other),
            };

            Assert.Equal(row.GetProperty("after").GetString(), after);
        }
    }

    [Fact]
    public void Backups_are_planned_the_same_way()
    {
        var cases = SpecCases.Json("office-backups");
        foreach (var row in cases.GetProperty("plans").EnumerateArray())
        {
            var plan = OfficeBackups.Plan(Strings(row.GetProperty("names")), Day(row.GetProperty("today")));

            Assert.Equal(row.GetProperty("make").GetBoolean(), plan.MakeToday);
            Assert.Equal(Strings(row.GetProperty("remove")), plan.Remove);
        }

        foreach (var row in cases.GetProperty("available").EnumerateArray())
        {
            var expected = row.GetProperty("days").EnumerateArray()
                .Select(d => new OfficeBackup(Day(d[0]), d[1].GetString()!, d[2].ValueKind == JsonValueKind.Null ? null : d[2].GetString()))
                .ToList();

            Assert.Equal(expected, OfficeBackups.Available(Strings(row.GetProperty("names"))));
        }
    }

    [Fact]
    public void Roadmap_columns_are_the_same()
    {
        foreach (var row in SpecCases.Json("office-roadmap").GetProperty("cases").EnumerateArray())
        {
            var month = row.GetProperty("month");
            var release = new OfficeRelease
            {
                Number = 1,
                Deck = "AIKO",
                Name = "Release",
                Month = month.ValueKind == JsonValueKind.Null ? null : month.GetString(),
            };
            var today = Day(row.GetProperty("today"));

            Assert.Equal(row.GetProperty("column").GetString(), OfficeReleases.ColumnOf(release, today).ToString());
            Assert.Equal(row.GetProperty("overdue").GetBoolean(), OfficeReleases.IsOverdue(release, today));
        }
    }

    [Fact]
    public void Text_warnings_are_the_same()
    {
        var cases = SpecCases.Json("office-text");
        foreach (var row in cases.GetProperty("titles").EnumerateArray())
        {
            Assert.Equal(row.GetProperty("warn").GetBoolean(), OfficeText.Title(row.GetProperty("title").GetString()).Count > 0);
        }

        foreach (var row in cases.GetProperty("sentences").EnumerateArray())
        {
            Assert.Equal(row.GetProperty("count").GetInt32(), OfficeText.Sentences(row.GetProperty("prose").GetString()!));
        }

        foreach (var row in cases.GetProperty("descriptions").EnumerateArray())
        {
            var type = Enum.Parse<CardType>(row.GetProperty("type").GetString()!);
            var warnings = OfficeText.Description(row.GetProperty("description").GetString(), type).Select(w => w.ToString());
            Assert.Equal(Strings(row.GetProperty("warnings")), warnings);
        }

        foreach (var row in cases.GetProperty("comments").EnumerateArray())
        {
            Assert.Equal(row.GetProperty("warn").GetBoolean(), OfficeText.Comment(row.GetProperty("body").GetString()).Count > 0);
        }
    }

    [Fact]
    public void Card_references_are_read_the_same_way()
    {
        foreach (var row in SpecCases.Json("office-text").GetProperty("refs").EnumerateArray())
        {
            var number = row.GetProperty("number");
            var deck = row.GetProperty("deck");
            var expected = number.ValueKind == JsonValueKind.Null
                ? null
                : new CardRef(deck.ValueKind == JsonValueKind.Null ? null : deck.GetString(), number.GetInt32());

            Assert.Equal(expected, OfficeRefs.Parse(row.GetProperty("text").GetString()));
        }
    }

    private static List<string> Strings(JsonElement array) => array.EnumerateArray().Select(e => e.GetString()!).ToList();

    private static DateOnly Day(JsonElement element) =>
        DateOnly.ParseExact(element.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
