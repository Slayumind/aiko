using System.Globalization;
using System.Text.Json;
using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// The spend journal by the rows of spec/cases/spend-journal (D-556).
[Collection(StringsCollection.Name)]
public class SpendJournalCaseTests
{
    private static JsonElement Cases => SpecCases.Json("spend-journal");

    [Fact]
    public void A_log_gives_counters_once_per_answer()
    {
        var office = Office(Cases.GetProperty("office"));
        foreach (var row in Cases.GetProperty("read").EnumerateArray())
        {
            var name = row.GetProperty("name").GetString();
            var from = row.GetProperty("from");
            var place = new SpendPlace { Offset = from.GetProperty("offset").GetInt64(), LastMessage = Text(from.GetProperty("lastMessage")) };
            var text = string.Join("\n", row.GetProperty("lines").EnumerateArray().Select(l => l.GetString())) + "\n";
            var bytes = System.Text.Encoding.UTF8.GetByteCount(text);
            var read = SpendReader.Read(new SpendChunk(text, bytes, place, Text(row.GetProperty("agent"))), "Personal", office);

            var want = row.GetProperty("counts").EnumerateArray().Select(c =>
                $"{c[0]}|{Text(c[1])}|{(c[2].ValueKind == JsonValueKind.Null ? "" : c[2].GetInt32().ToString(CultureInfo.InvariantCulture))}|{Text(c[3])}|{Text(c[4])}|{c[5]}|{c[6]}|{c[7]}|{c[8]}|{c[9]}");
            var got = read.Counts.Select(c => $"{c.Day}|{c.Deck}|{c.Release}|{c.Skill}|{c.Agent}|{c.Model}|{c.Input}|{c.CacheWrite}|{c.CacheRead}|{c.Output}");
            Assert.True(want.SequenceEqual(got), $"{name}: {string.Join("; ", got)}");
            Assert.True(row.GetProperty("lastMessage").GetString() == read.Next.LastMessage, name);
            Assert.True(place.Offset + bytes == read.Next.Offset, name);
            Assert.All(read.Counts, c => Assert.Equal(SpendReader.Claude, c.Provider));
        }
    }

    private static SpendPlace Place(JsonElement row, long offset)
    {
        string? Word(string key) => row.TryGetProperty(key, out var value) ? Text(value) : null;
        return new SpendPlace
        {
            Offset = offset,
            LastMessage = Word("lastMessage"),
            Folder = Word("folder"),
            Session = Word("session"),
            Model = Word("model"),
            Local = row.TryGetProperty("local", out var local) && local.GetBoolean(),
        };
    }

    [Fact]
    public void A_file_of_Codex_gives_the_same_counters()
    {
        var office = Office(Cases.GetProperty("office"));
        var codex = AgentCatalog.Find("codex")!;
        var wrong = new List<string>();
        foreach (var row in Cases.GetProperty("codex").EnumerateArray())
        {
            var from = Place(row.GetProperty("from"), row.GetProperty("from").TryGetProperty("offset", out var offset) ? offset.GetInt64() : 0);
            var text = string.Join("\n", row.GetProperty("lines").EnumerateArray().Select(l => l.GetString())) + "\n";
            var bytes = System.Text.Encoding.UTF8.GetByteCount(text);
            var read = SpendReader.ReadCodex(new SpendChunk(text, bytes, from), "Personal", office, codex, id => id == "c-rel" ? "s-rel" : null);

            var want = row.GetProperty("counts").EnumerateArray().Select(c => string.Join("|", c.EnumerateArray().Select(value => value.ToString())));
            var got = read.Counts.Select(c => $"{c.Day}|{c.Deck}|{c.Release}|{c.Skill}|{c.Agent}|{c.Model}|{c.Input}|{c.CacheWrite}|{c.CacheRead}|{c.Output}").ToList();
            var next = Place(row.GetProperty("next"), from.Offset + bytes);
            if (!want.SequenceEqual(got) || next != read.Next || read.Counts.Any(c => c.Provider != "codex"))
            {
                wrong.Add($"{row.GetProperty("name")}: {string.Join("; ", got)} {read.Next}");
            }

            Assert.Equal(next, SpendJournal.ReadPlaces(SpendJournal.WritePlaces(new Dictionary<string, SpendPlace> { ["f"] = next }))["f"]);
        }

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Fact]
    public void Every_agent_is_in_the_one_sum_and_has_its_own_number()
    {
        var row = Cases.GetProperty("providers");
        var counts = row.GetProperty("counts").EnumerateArray()
            .Select(c => new SpendCount { Day = "2026-12-09", Environment = "Personal", Provider = c[0].GetString()!, Input = c[1].GetInt64() }).ToList();
        var view = SpendBoard.View(counts, new DateOnly(2026, 12, 9), 7, null);

        Assert.Equal(row.GetProperty("want").EnumerateArray().Select(w => (w[0].GetString(), w[1].GetDouble())), view.Providers.Select(p => ((string?)p.Name, p.Weight)));
        Assert.Equal(row.GetProperty("total").GetDouble(), view.Total);
    }

    [Fact]
    public void Counters_add_up_and_read_back()
    {
        var one = new SpendCount { Day = "2026-12-09", Environment = "Personal", Deck = "AIKO", Model = "m", Input = 1, Output = 2 };
        var merged = SpendJournal.Merge([one], [one with { Input = 10 }, one with { Deck = "SP" }]);
        Assert.Equal(2, merged.Count);
        Assert.Equal(11, merged[0].Input);
        Assert.Equal(4, merged[0].Output);
        Assert.Equal(merged, SpendJournal.Read(SpendJournal.Write(merged)));
        Assert.Empty(SpendJournal.Read("not json"));

        // The first files of the journal name no agent: only Claude Code was read then.
        Assert.Equal(SpendReader.Claude, SpendJournal.Read("""{"counts":[{"day":"2026-12-01","environment":"Personal","model":"m","input":1}]}""")[0].Provider);

        var places = new Dictionary<string, SpendPlace> { ["a.jsonl"] = new() { Offset = 5, LastMessage = "m" } };
        Assert.Equal(places["a.jsonl"], SpendJournal.ReadPlaces(SpendJournal.WritePlaces(places))["a.jsonl"]);
        Assert.Equal("general-purpose", SpendJournal.AgentType("""{"agentType":"general-purpose"}"""));
        Assert.Null(SpendJournal.AgentType("{"));
    }

    [Fact]
    public void A_weight_follows_the_price()
    {
        foreach (var row in Cases.GetProperty("weight").EnumerateArray())
        {
            var count = new SpendCount
            {
                Day = "2026-12-09",
                Environment = "E",
                Model = row.GetProperty("model").GetString()!,
                Input = row.GetProperty("input").GetInt64(),
                CacheWrite = row.GetProperty("cacheWrite").GetInt64(),
                CacheRead = row.GetProperty("cacheRead").GetInt64(),
                Output = row.GetProperty("output").GetInt64(),
            };
            Assert.Equal(row.GetProperty("weight").GetDouble(), SpendBoard.Weight(count), 6);
        }
    }

    [Fact]
    public void The_view_orders_decks_and_picks_an_environment()
    {
        foreach (var row in Cases.GetProperty("view").EnumerateArray())
        {
            // Each count is input tokens of Opus: its weight is its number.
            var counts = row.GetProperty("counts").EnumerateArray().Select(c => new SpendCount
            {
                Day = c[0].GetString()!,
                Environment = c[1].GetString()!,
                Deck = Text(c[2]),
                Model = "claude-opus-5-5",
                Input = c[3].GetInt64(),
            }).ToList();
            var today = DateOnly.Parse(row.GetProperty("today").GetString()!, CultureInfo.InvariantCulture);
            var days = row.GetProperty("days").GetInt32();

            var both = SpendBoard.View(counts, today, days, null);
            var want = row.GetProperty("both");
            Assert.Equal(want.GetProperty("decks").EnumerateArray().Select(Text), both.Decks.Select(d => d.Deck));
            Assert.Equal(want.GetProperty("total").GetDouble(), both.Total);
            Assert.Equal(days, both.Days.Count);
            Assert.Equal(want.GetProperty("environments").EnumerateArray().Select(e => (e[0].GetString(), e[1].GetDouble())), both.Environments.Select(e => ((string?)e.Name, e.Weight)));

            var personal = SpendBoard.View(counts, today, days, "Personal");
            Assert.Equal(row.GetProperty("personal").GetProperty("decks").EnumerateArray().Select(Text), personal.Decks.Select(d => d.Deck));
            Assert.Equal(row.GetProperty("personal").GetProperty("total").GetDouble(), personal.Total);
        }
    }

    [Fact]
    public void A_release_is_one_row_of_its_environment()
    {
        var cut = Cases.GetProperty("releases");
        var today = DateOnly.Parse(cut.GetProperty("today").GetString()!, CultureInfo.InvariantCulture);
        foreach (var row in cut.GetProperty("rows").EnumerateArray())
        {
            var counts = row.GetProperty("counts").EnumerateArray().Select(c => new SpendCount
            {
                Day = c[0].GetString()!,
                Environment = c[1].GetString()!,
                Deck = Text(c[2]),
                Release = c[3].GetInt32(),
                Model = "claude-opus-5-5",
                Input = c[4].GetInt64(),
            }).ToList();

            var view = SpendBoard.View(counts, today, cut.GetProperty("days").GetInt32(), null);

            Assert.Equal(
                row.GetProperty("releases").EnumerateArray().Select(r => (r[0].GetString(), r[1].GetString()!, Text(r[2]), r[3].GetDouble())),
                view.Releases.Select(r => (r.Environment, r.Name, r.Deck, r.Weight)));
        }
    }

    [Fact]
    public void A_name_under_a_narrow_column_leaves_room_for_the_next_one()
    {
        foreach (var row in Cases.GetProperty("named").EnumerateArray())
        {
            DateOnly Day(string name) => DateOnly.Parse(row.GetProperty(name).GetString()!, CultureInfo.InvariantCulture);

            Assert.True(row.GetProperty("named").GetBoolean() == SpendBoard.Named(Day("day"), Day("today"), row.GetProperty("days").GetInt32()), row.GetRawText());
        }
    }

    [Fact]
    public void A_weight_reads_in_millions_or_as_a_share()
    {
        foreach (var language in new[] { StringLanguage.Russian, StringLanguage.English })
        {
            using var speaking = TestLanguage.Speak(language);
            var culture = CultureInfo.CurrentCulture;
            // Windows speaks the other language: the number goes with the words.
            CultureInfo.CurrentCulture = new CultureInfo(language == StringLanguage.Russian ? "en-US" : "ru-RU");
            try
            {
                foreach (var row in Cases.GetProperty("words").EnumerateArray())
                {
                    var view = new SpendView(
                        [new SpendDay(new DateOnly(2026, 12, 9), [new SpendPart("AIKO", 100)])], [], [], [], [], [],
                        row.GetProperty("share").GetBoolean() ? "Personal" : null);
                    var want = row.GetProperty(language == StringLanguage.Russian ? "ru" : "en").GetString();
                    Assert.Equal(want, SpendBoard.Words(row.GetProperty("weight").GetDouble(), view));
                }
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        }
    }

    private static OfficeData Office(JsonElement office) => OfficeData.Empty with
    {
        Decks = [.. office.GetProperty("decks").EnumerateArray().Select(d => new OfficeDeck { Code = d[0].GetString()!, Name = d[0].GetString()!, Folders = [d[1].GetString()!] })],
        Sessions = [.. office.GetProperty("sessions").EnumerateArray().Select(s => new SessionLink { Session = s[0].GetString()!, Deck = s[1].GetString()!, Release = s[2].GetInt32(), Since = DateTimeOffset.UnixEpoch })],
        Cards = [.. office.GetProperty("cards").EnumerateArray().Select(c => new OfficeCard { Number = c[0].GetInt32(), Title = "card", Release = c[1].GetInt32(), Created = DateTimeOffset.UnixEpoch })],
        SessionHistory = [.. office.GetProperty("history").EnumerateArray().Select(h => new SessionSpan
        {
            Session = h[0].GetString()!,
            Deck = h[1].GetString()!,
            Release = h[2].ValueKind == JsonValueKind.Null ? null : h[2].GetInt32(),
            Card = h[3].ValueKind == JsonValueKind.Null ? null : h[3].GetInt32(),
            From = DateTimeOffset.Parse(h[4].GetString()!, System.Globalization.CultureInfo.InvariantCulture),
            To = h[5].ValueKind == JsonValueKind.Null ? null : DateTimeOffset.Parse(h[5].GetString()!, System.Globalization.CultureInfo.InvariantCulture),
        })],
    };

    private static string? Text(JsonElement element) => element.ValueKind == JsonValueKind.Null ? null : element.GetString();
}
