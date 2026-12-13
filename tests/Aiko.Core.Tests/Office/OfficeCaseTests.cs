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
                "reset" => Checklist.Reset(description),
                var other => throw new InvalidOperationException(other),
            };

            Assert.Equal(row.GetProperty("after").GetString(), after);
        }
    }

    [Fact]
    public void Edited_prose_keeps_the_checklist_in_its_place()
    {
        var cases = SpecCases.Json("office-checklist");
        foreach (var row in cases.GetProperty("prose").EnumerateArray())
        {
            Assert.Equal(row.GetProperty("prose").GetString(), Checklist.Prose(row.GetProperty("description").GetString()!));
        }

        foreach (var row in cases.GetProperty("withProse").EnumerateArray())
        {
            var description = row.GetProperty("description").GetString()!;
            var after = Checklist.WithProse(description, row.GetProperty("prose").GetString()!);

            Assert.Equal(row.GetProperty("after").GetString(), after);
            Assert.Equal(Checklist.Items(description), Checklist.Items(after));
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

        foreach (var row in cases.GetProperty("beforeRestore").EnumerateArray())
        {
            var copy = OfficeBackups.BeforeRestore(Strings(row.GetProperty("names")), Day(row.GetProperty("today")));

            Assert.Equal(
                (row.GetProperty("office").GetString(), row.GetProperty("archive").GetString(), row.GetProperty("number").GetInt32()),
                (copy.OfficeName, copy.ArchiveName, copy.BeforeRestore));
        }

        foreach (var row in cases.GetProperty("available").EnumerateArray())
        {
            var expected = row.GetProperty("days").EnumerateArray()
                .Select(d => new OfficeBackup(Day(d[0]), d[1].GetString()!, d[2].ValueKind == JsonValueKind.Null ? null : d[2].GetString(), d[3].GetInt32()))
                .ToList();

            Assert.Equal(expected, OfficeBackups.Available(Strings(row.GetProperty("names"))));
        }
    }

    [Fact]
    public void An_Office_file_reads_with_the_same_defaults()
    {
        foreach (var row in SpecCases.Json("office-read").GetProperty("cases").EnumerateArray())
        {
            var read = OfficeFile.ReadOffice(row.GetProperty("json").GetString());
            var office = read.Value;
            var deck = Assert.Single(office.Decks);
            var card = Assert.Single(office.Cards);

            Assert.False(read.Spoiled, row.GetProperty("name").GetString());
            Assert.Equal(row.GetProperty("dailyNorm").GetInt32(), office.DailyNorm);
            Assert.Equal(
                Strings(row, "icon", "color", "deckDescription", "cardDescription", "author", "goal"),
                [deck.Icon, deck.Color, deck.Description, card.Description, Assert.Single(card.Comments).Author, Assert.Single(office.Releases).Goal]);
        }
    }

    /// A file of schema 1 reads as schema 2, without a loss (D-588); spec/cases/office-read, migrate.
    [Fact]
    public void An_old_file_turns_into_horizons_without_a_loss()
    {
        foreach (var row in SpecCases.Json("office-read").GetProperty("migrate").EnumerateArray())
        {
            var name = row.GetProperty("name").GetString()!;
            var read = OfficeFile.ReadOffice(row.GetProperty("json").GetString());
            Assert.False(read.Spoiled, name);
            foreach (var expected in row.GetProperty("cards").EnumerateObject())
            {
                var card = read.Value.FindCard(int.Parse(expected.Name, System.Globalization.CultureInfo.InvariantCulture))!;
                Assert.True(
                    (expected.Value[0].GetString(), expected.Value[1].GetDouble()) == (card.When.ToString(), card.Order),
                    $"{name}: card {card.Number} is {card.When} {card.Order}");
            }

            var written = OfficeFile.Write(read.Value);
            Assert.DoesNotContain("\"status\"", written);
            Assert.DoesNotContain("\"focus\"", written);
            Assert.Contains($"\"schema\": {OfficeData.CurrentSchema}", written);
        }
    }

    [Fact]
    public void A_change_writes_the_same_files_the_same_way()
    {
        var cases = SpecCases.Json("office-save");
        foreach (var row in cases.GetProperty("writes").EnumerateArray())
        {
            var write = OfficeFile.NeedsWrite(
                row.GetProperty("before").GetString()!, row.GetProperty("rolled").GetString()!, row.GetProperty("after").GetString()!, row.GetProperty("spoiled").GetBoolean());

            Assert.Equal(row.GetProperty("write").GetBoolean(), write);
        }

        foreach (var row in cases.GetProperty("bad").EnumerateArray())
        {
            Assert.Equal(row.GetProperty("bad").GetString(), OfficeFile.BadName(row.GetProperty("fileName").GetString()!, Strings(row.GetProperty("names"))));
        }

        foreach (var row in cases.GetProperty("archiveFirst").EnumerateArray())
        {
            Assert.Equal(row.GetProperty("first").GetBoolean(), OfficeArchiving.ArchiveFirst(Archive(row.GetProperty("before")), Archive(row.GetProperty("after"))));
        }
    }

    private static OfficeArchive Archive(JsonElement numbers) => new()
    {
        Cards = numbers.EnumerateArray().Select(n => new OfficeCard { Number = n.GetInt32(), Title = "Card", Created = DateTimeOffset.UnixEpoch }).ToList(),
    };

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

    [Fact]
    public void Release_criteria_warn_the_same_way()
    {
        foreach (var row in SpecCases.Json("office-text").GetProperty("criteria").EnumerateArray())
        {
            var criteria = Strings(row.GetProperty("criteria"));
            var expected = Strings(row.GetProperty("warnings"));

            Assert.Equal(expected, OfficeText.Criteria(criteria).Select(w => w.ToString()).ToList());
        }
    }

    [Fact]
    public void A_release_ships_only_with_every_criterion_ticked()
    {
        var now = new DateTimeOffset(2026, 11, 24, 10, 0, 0, TimeSpan.FromHours(1));
        foreach (var row in SpecCases.Json("office-release").GetProperty("ship").EnumerateArray())
        {
            var criteria = row.GetProperty("criteria").EnumerateArray()
                .Select((tick, i) => new ReleaseCriterion { Id = i + 1, Text = "c" + i, Done = tick.GetBoolean() })
                .ToList();
            var office = OfficeData.Empty with
            {
                Decks = [new OfficeDeck { Code = "AIKO", Name = "Aiko" }],
                Releases = [new OfficeRelease { Number = 1, Deck = "AIKO", Name = "Cards & Decks", Criteria = criteria }],
            };

            var result = OfficeReleases.Ship(office, 1, now, OfficeActor.Owner);

            Assert.Equal(row.GetProperty("ships").GetBoolean(), result.Done);
            Assert.Equal(row.GetProperty("open").GetInt32(), result.Count);
            Assert.Equal(result.Done ? null : OfficeRefusal.OpenCriteria, result.Refusal);
        }
    }

    [Fact]
    public void A_deleted_release_leaves_its_cards_in_the_deck()
    {
        var now = new DateTimeOffset(2026, 11, 24, 10, 0, 0, TimeSpan.FromHours(1));
        var spec = SpecCases.Json("office-release").GetProperty("delete");
        var office = OfficeData.Empty with
        {
            Decks = [new OfficeDeck { Code = "AIKO", Name = "Aiko" }],
            Releases = [new OfficeRelease { Number = 7, Deck = "AIKO", Name = "Seven" }, new OfficeRelease { Number = 8, Deck = "AIKO", Name = "Eight" }],
        };
        foreach (var card in spec.GetProperty("cards").EnumerateArray())
        {
            office = OfficeCards.Add(office, "AIKO", "Card " + card.GetProperty("number").GetInt32(), now, OfficeActor.Owner, release: card.GetProperty("release").GetInt32()).Office;
        }

        office = office with
        {
            Sessions = spec.GetProperty("sessions").EnumerateArray().Select(s => new SessionLink
            {
                Session = s.GetProperty("session").GetString()!,
                Deck = "AIKO",
                Release = Number(s.GetProperty("release")),
                Card = Number(s.GetProperty("card")),
                Since = now,
            }).ToList(),
        };

        var result = OfficeReleases.Delete(office, spec.GetProperty("release").GetInt32(), OfficeActor.Owner);

        Assert.True(result.Done);
        Assert.DoesNotContain(result.Office.Releases, r => r.Number == 7);
        Assert.Equal(
            spec.GetProperty("cardsAfter").EnumerateArray().Select(c => (c.GetProperty("number").GetInt32(), Number(c.GetProperty("release")))),
            result.Office.Cards.Select(c => (c.Number, c.Release)));
        Assert.Equal(
            spec.GetProperty("sessionsAfter").EnumerateArray().Select(s => (s.GetProperty("session").GetString(), Number(s.GetProperty("release")), Number(s.GetProperty("card")))),
            result.Office.Sessions.Select(s => ((string?)s.Session, s.Release, s.Card)));
        Assert.Equal(OfficeRefusal.OwnerOnly, OfficeReleases.Delete(office, 7, OfficeActor.Agent).Refusal);
    }

    private static int? Number(JsonElement element) => element.ValueKind == JsonValueKind.Null ? null : element.GetInt32();

    private static List<string> Strings(JsonElement array) => array.EnumerateArray().Select(e => e.GetString()!).ToList();

    private static List<string> Strings(JsonElement row, params string[] keys) => keys.Select(k => row.GetProperty(k).GetString()!).ToList();

    private static DateOnly Day(JsonElement element) =>
        DateOnly.ParseExact(element.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
