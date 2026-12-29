using System.Text.Json;

namespace Aiko.Core.Tests;

/// The long-term memory by the rows of spec/cases/memory-long: what moves a fact there, how it
/// stands in the context and when a message brings it. The twin of MemoryLongCaseTests.swift.
public class MemoryLongCaseTests
{
    private static readonly DateOnly Start = new(2026, 11, 1);
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private static JsonElement Cases => SpecCases.Json("memory-long");

    [Fact]
    public void The_long_shelf_has_its_places()
    {
        foreach (var quota in Cases.GetProperty("quotas").EnumerateObject())
        {
            Assert.Equal(quota.Value.GetInt32(), MemoryRules.LongQuota(MemoryRules.CategoryOf(quota.Name)!.Value));
        }

        Assert.Equal(67, MemoryRules.Categories.Sum(MemoryRules.LongQuota));
    }

    public static TheoryData<string> Changes => [.. Cases.GetProperty("changes").EnumerateArray().Select(row => row.GetProperty("name").GetString()!)];

    [Theory]
    [MemberData(nameof(Changes))]
    public void A_fact_moves_by_the_rules(string name)
    {
        var row = Cases.GetProperty("changes").EnumerateArray().Single(found => found.GetProperty("name").GetString() == name);
        var memory = Filled(row);
        var reply = "";
        var outcome = "";
        foreach (var step in row.GetProperty("do").EnumerateArray())
        {
            var day = DateOnly.Parse(step.GetProperty("day").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
            if (step.TryGetProperty("remember", out var asked))
            {
                var edit = MemoryEdits.Remember(memory, Request(asked), day);
                (memory, reply) = (edit.Memory, edit.Reply);
            }
            else if (step.TryGetProperty("prompt", out var prompt))
            {
                memory = MemoryEdits.TouchByPrompt(memory, prompt.GetString()!, day).Memory;
            }
            else
            {
                var edit = ByHand(memory, step, day);
                (memory, outcome) = (edit.Memory, edit.Outcome.ToString());
            }

            // Every state goes through the file and comes back the same.
            Assert.Equal(memory.Facts.Select(Shown), MemoryFile.FromJson(memory.ToJson()).Memory.Facts.Select(Shown));
        }

        Check(row, "reply", expected => Assert.Equal(expected.GetString(), reply));
        Check(row, "replyStarts", expected => Assert.StartsWith(expected.GetString()!, reply, StringComparison.Ordinal));
        Check(row, "outcome", expected => Assert.Equal(expected.GetString(), outcome));
        Check(row, "after", expected => Assert.Equal(expected.EnumerateArray().Select(text => text.GetString()), memory.Facts.Select(Shown)));
        Check(row, "left", expected => Assert.Equal(expected.GetInt32(), memory.Facts.Count));
        Check(row, "last", expected => Assert.Equal(expected.GetString(), Shown(memory.Facts[^1])));
    }

    [Fact]
    public void A_long_term_fact_stands_whole_or_as_a_title()
    {
        foreach (var row in Cases.GetProperty("index").EnumerateArray())
        {
            var fact = new MemoryFact("F1", MemoryRules.CategoryOf(row.GetProperty("category").GetString())!.Value, row.GetProperty("text").GetString()!)
            {
                Meaning = row.GetProperty("meaning").GetString()!,
                Keys = [.. row.GetProperty("keys").EnumerateArray().Select(key => key.GetString()!)],
                Pinned = row.TryGetProperty("pinned", out var pinned) && pinned.GetBoolean(),
                LongTerm = true,
            };
            Assert.Equal(row.GetProperty("line").GetString(), MemoryPrompt.LongTermLine(fact));
        }
    }

    public static TheoryData<string> Prompts => [.. Cases.GetProperty("prompts").EnumerateArray().Select(row => row.GetProperty("name").GetString()!)];

    [Theory]
    [MemberData(nameof(Prompts))]
    public void A_message_brings_the_facts_it_names(string name)
    {
        var row = Cases.GetProperty("prompts").EnumerateArray().Single(found => found.GetProperty("name").GetString() == name);
        var facts = row.GetProperty("facts").EnumerateArray()
            .Select(fact => new MemoryFact(fact[0].GetString()!, MemoryCategory.Projects, "Makes " + fact[0].GetString())
            {
                LongTerm = fact[1].GetBoolean(),
                Keys = [.. fact[2].EnumerateArray().Select(key => key.GetString()!)],
                Seen = Start,
                Created = Start,
            }).ToList();
        var json = new MemoryFile(facts.Count + 1, facts, []).ToJson();
        string? given = null;
        foreach (var step in row.GetProperty("steps").EnumerateArray())
        {
            var session = step.GetProperty("session").GetString();
            if (step.TryGetProperty("start", out var source))
            {
                var started = MemoryBridge.OnLongTermStart($$"""{ "session_id": "{{session}}", "source": "{{source.GetString()}}" }""", json, given, Now);
                given = started.Given ?? given;
                continue;
            }

            var answer = MemoryBridge.OnPrompt($$"""{ "session_id": "{{session}}", "prompt": "{{step.GetProperty("prompt").GetString()}}" }""", json, new(2026, 12, 1), given, Now);
            given = answer.Given ?? given;
            var brought = facts.Where(fact => answer.Output?.Contains($"[{fact.Id}] {fact.Text}", StringComparison.Ordinal) == true).Select(fact => fact.Id);
            Assert.Equal(step.GetProperty("brings").EnumerateArray().Select(id => id.GetString()!), brought);
        }
    }

    /// Every place taken by a fact of the full length and the longest title: the block still fits
    /// one hook output, and no fact is left out of it.
    [Fact]
    public void A_full_long_shelf_fits_one_hook_output()
    {
        var number = 0;
        var facts = MemoryRules.Categories.SelectMany(category => Enumerable.Range(0, MemoryRules.LongQuota(category)).Select(_ => new MemoryFact(MemoryFact.IdFor(++number), category, string.Join(' ', Enumerable.Repeat("lantern", 23)))
        {
            LongTerm = true,
            Keys = category == MemoryCategory.Work ? [] : ["Lantern", "Ember"],
        })).ToList();

        var text = MemoryBridge.LongTermThatFits(new MemoryFile(number + 1, facts, []))!;

        Assert.True(text.Length <= MemoryBridge.HookLimit, $"{text.Length}");
        Assert.All(facts, fact => Assert.Contains($"[{fact.Id}]", text, StringComparison.Ordinal));
    }

    [Fact]
    public void Nothing_long_term_gives_no_block() =>
        Assert.Null(MemoryBridge.OnLongTermStart("{}", null, null, Now).Output);

    [Fact]
    public void The_page_has_the_long_shelf_first_and_marks_what_stands_out()
    {
        var memory = new MemoryFile(4,
        [
            new("F1", MemoryCategory.Work, "a") { LongTerm = true },
            new("F2", MemoryCategory.Work, "b") { Inferred = true, UsefulDays = [Start, Start.AddDays(1)] },
            new("F3", MemoryCategory.You, "c"),
            new("F4", MemoryCategory.You, "d") { LongTerm = true, Pinned = true },
        ], []);

        var page = MemoryPage.From(memory);

        Assert.Equal([true, false], page.Shelves.Select(shelf => shelf.LongTerm));
        Assert.Equal((2, 67, 2, 42), (page.LongTerm.Count, page.LongTerm.Capacity, page.Recent.Count, page.Recent.Capacity));
        var marked = page.Recent.Sections.Single(section => section.Category == MemoryCategory.Work).Facts.Single();
        Assert.Equal($"{Strings.MemoryInferred} · {string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.MemoryUseful, 2, 3)}", marked.Marks);
        Assert.Equal("", page.LongTerm.Sections.Single(section => section.Category == MemoryCategory.Work).Facts.Single().Marks);
        Assert.Equal(Strings.MemoryPinned, page.LongTerm.Sections.Single(section => section.Category == MemoryCategory.You).Facts.Single().Marks);
    }

    private static MemoryFile Filled(JsonElement row)
    {
        if (!row.TryGetProperty("fill", out var fill))
        {
            return MemoryFile.Empty;
        }

        var category = MemoryRules.CategoryOf(fill.GetProperty("category").GetString())!.Value;
        var facts = Enumerable.Range(1, fill.GetProperty("count").GetInt32())
            .Select(number => new MemoryFact(MemoryFact.IdFor(number), category, $"fact {number}") { LongTerm = fill.GetProperty("long").GetBoolean(), Seen = Start, Created = Start })
            .ToList();
        return new MemoryFile(facts.Count + 1, facts, []);
    }

    private static MemoryRequest Request(JsonElement asked) => new()
    {
        Id = Text(asked, "id"),
        Category = Text(asked, "category"),
        Text = Text(asked, "fact"),
        Source = Text(asked, "source"),
        Pin = asked.TryGetProperty("pin", out var pin) ? pin.GetBoolean() : null,
        Keys = asked.TryGetProperty("keys", out var keys) ? [.. keys.EnumerateArray().Select(key => key.GetString()!)] : null,
    };

    private static MemoryHandEdit ByHand(MemoryFile memory, JsonElement step, DateOnly day) =>
        step.TryGetProperty("save", out var saved) ? MemoryHand.Save(memory, saved.GetString())
        : step.TryGetProperty("pin", out var pinned) ? MemoryHand.Pin(memory, pinned.GetString(), step.GetProperty("on").GetBoolean())
        : MemoryHand.Add(memory, MemoryRules.CategoryOf(Text(step.GetProperty("add"), "category"))!.Value, Text(step.GetProperty("add"), "text"), "", day);

    private static string Shown(MemoryFact fact) =>
        fact.Id + (fact.LongTerm ? " long" : $" recent {fact.UsefulDays.Count}") + (fact.Pinned ? " pinned" : "") + (fact.Inferred ? " inferred" : "");

    private static string? Text(JsonElement row, string name) => row.TryGetProperty(name, out var value) ? value.GetString() : null;

    private static void Check(JsonElement row, string name, Action<JsonElement> check)
    {
        if (row.TryGetProperty(name, out var expected))
        {
            check(expected);
        }
    }
}
