using System.Text.Json;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.Core.Tests.Office;

/// The judge of done by the rows of spec/cases/office-judge (D-603). The words are English, so the
/// class runs with the others that set the language.
[Collection(StringsCollection.Name)]
public class OfficeJudgeCaseTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 16, 0, 0, TimeSpan.Zero);

    private static JsonElement Cases => SpecCases.Json("office-judge");

    public OfficeJudgeCaseTests() => Strings.Language = StringLanguage.English;

    [Fact]
    public void An_agents_done_waits_for_the_judge()
    {
        foreach (var row in Cases.GetProperty("ask").EnumerateArray())
        {
            var office = Office(Card(row.GetProperty("items")));
            var result = OfficeJudge.Ask(office, 1, "session-1", "a line", Now);
            var card = result.Office.FindCard(1)!;
            var got = !result.Done ? "refused" : card.Done ? "done" : card.Judging is { Who: "session-1" } ? "judging" : "other";
            Assert.True(row.GetProperty("result").GetString() == got, row.GetProperty("name").GetString());
        }
    }

    [Fact]
    public void The_output_of_the_model_gives_a_verdict_on_every_item()
    {
        foreach (var row in Cases.GetProperty("parse").EnumerateArray())
        {
            var name = row.GetProperty("name").GetString();
            var card = Card(row.GetProperty("items"));
            var output = row.GetProperty("output").GetString()!;
            var verdicts = OfficeJudge.Parse(output, card);
            if (row.GetProperty("verdicts").ValueKind == JsonValueKind.Null)
            {
                Assert.True(verdicts is null, name);
            }
            else
            {
                var want = row.GetProperty("verdicts").EnumerateArray().Select(v => (v[0].GetBoolean(), v[1].GetString())).ToList();
                Assert.True(want.SequenceEqual(verdicts!.Select(v => (v.Proven, (string?)v.Why))), name);
            }

            var cost = row.GetProperty("cost");
            Assert.True((cost.ValueKind == JsonValueKind.Null ? null : cost.GetDouble()) == OfficeJudge.Cost(output), name);
        }
    }

    [Fact]
    public void A_verdict_closes_the_card_or_counts_the_round()
    {
        foreach (var row in Cases.GetProperty("apply").EnumerateArray())
        {
            var name = row.GetProperty("name").GetString();
            var proven = row.GetProperty("proven").EnumerateArray().Select(p => p.GetBoolean()).ToList();
            var card = Card([.. proven.Select((_, i) => ($"Item {i + 1}", true))]) with
            {
                JudgeRounds = row.GetProperty("rounds").GetInt32(),
                Judging = new JudgeRequest { Who = "s", Changed = "The judge checks done cards", Asked = Now },
            };
            var verdicts = proven.Select((p, i) => new ItemVerdict { Item = $"Item {i + 1}", Proven = p, Why = "why" }).ToList();
            var (office, outcome) = OfficeJudge.Apply(Office(card), 1, verdicts, Now);
            var after = office.FindCard(1)!;
            Assert.True(row.GetProperty("done").GetBoolean() == after.Done, name);
            Assert.True(row.GetProperty("changed").GetString() == after.Changed, name);
            Assert.True(row.GetProperty("roundsAfter").GetInt32() == after.JudgeRounds, name);
            Assert.True(after.Judging is null, name);
            Assert.True(outcome.Proven == after.Done, name);
        }
    }

    [Fact]
    public void The_hook_blocks_until_the_rounds_run_out()
    {
        foreach (var row in Cases.GetProperty("hook").EnumerateArray())
        {
            var outcome = new JudgeOutcome(1, row.GetProperty("proven").GetBoolean(), [(0, "Item", "why")], row.GetProperty("rounds").GetInt32());
            var name = row.GetProperty("name").GetString();
            var output = OfficeJudge.HookOutput([outcome], _ => "AIKO-1");
            var root = output is null ? (JsonElement?)null : JsonDocument.Parse(output).RootElement;
            var blocks = root is { } r && r.TryGetProperty("decision", out var decision) && decision.GetString() == "block";
            Assert.True(row.GetProperty("blocks").GetBoolean() == blocks, name);
            var message = root is { } m && m.TryGetProperty("systemMessage", out var said) ? said.GetString() : null;
            Assert.True(row.GetProperty("message").GetString() == message, name);
            Assert.True(outcome.Proven == (output is null), name + ": an unproven card is never silent");
        }
    }

    [Fact]
    public void The_agent_reads_the_verdicts_the_window_shows()
    {
        foreach (var row in Cases.GetProperty("words").EnumerateArray())
        {
            var card = Card(row.GetProperty("items")) with
            {
                Deck = "AIKO",
                Verdicts = row.GetProperty("verdicts").GetArrayLength() == 0 ? null
                    : [.. row.GetProperty("verdicts").EnumerateArray().Select(v => new ItemVerdict { Item = v[0].GetString()!, Proven = v[1].GetBoolean(), Why = v[2].GetString()! })],
                JudgeRounds = row.GetProperty("rounds").GetInt32(),
                Judging = row.GetProperty("judging").GetBoolean() ? new JudgeRequest { Who = "s", Asked = Now } : null,
            };
            Assert.True(row.GetProperty("text").GetString() == OfficeWords.ChecklistText(card), row.GetProperty("name").GetString() + "\n" + OfficeWords.ChecklistText(card));
        }
    }

    [Fact]
    public void The_excerpt_keeps_words_tools_and_results()
    {
        foreach (var row in Cases.GetProperty("excerpt").EnumerateArray())
        {
            var transcript = string.Join("\n", row.GetProperty("transcript").EnumerateArray().Select(l => l.GetString()));
            Assert.Equal(row.GetProperty("text").GetString(), SessionExcerpt.Of(transcript));
        }
    }

    [Fact]
    public void The_card_shows_the_word_of_the_judge_under_each_item()
    {
        foreach (var row in Cases.GetProperty("lines").EnumerateArray())
        {
            var name = row.GetProperty("name").GetString();
            var card = Card(row.GetProperty("items")) with
            {
                Verdicts = [.. row.GetProperty("verdicts").EnumerateArray().Select(v => new ItemVerdict { Item = v[0].GetString()!, Proven = v[1].GetBoolean(), Why = v[2].GetString()! })],
            };
            var lines = OfficeJudge.Lines(card);
            Assert.True(row.GetProperty("signs").EnumerateArray().Select(s => Enum.Parse<StateSign>(s.GetString()!)).SequenceEqual(lines.Select(l => l.Sign)), name);
            Assert.True(row.GetProperty("under").EnumerateArray().Select(u => u.ValueKind == JsonValueKind.Null ? null : u.GetString()).SequenceEqual(lines.Select(l => l.Under)), name);
            Assert.Equal(row.GetProperty("count").GetString(), OfficeJudge.Count(card));
            Assert.Equal(row.GetProperty("notAccepted").GetBoolean(), OfficeJudge.NotAccepted(card));
        }
    }

    [Fact]
    public void The_log_gives_the_average_cost()
    {
        foreach (var row in Cases.GetProperty("cost").EnumerateArray())
        {
            var log = string.Join("\n", row.GetProperty("log").EnumerateArray().Select(l => l.GetString()));
            var cost = OfficeJudge.AverageCost(log);
            var average = row.GetProperty("average");
            if (average.ValueKind == JsonValueKind.Null)
            {
                Assert.Null(cost);
                continue;
            }

            Assert.Equal(average.GetDouble(), cost!.Value.Average, 6);
            Assert.Equal(row.GetProperty("runs").GetInt32(), cost.Value.Runs);
        }
    }

    [Fact]
    public void The_owners_tick_takes_the_verdict_away_and_a_move_ends_the_wait()
    {
        var card = Card([("Tests green", true), ("Docs updated", true)]) with
        {
            Verdicts = [new ItemVerdict { Item = "Docs updated", Proven = false, Why = "no change" }],
            Judging = new JudgeRequest { Who = "s", Asked = Now },
        };
        var ticked = OfficeJudge.OwnerTick(Office(card), 1, 1, done: true).Office.FindCard(1)!;
        Assert.False(OfficeJudge.NotAccepted(ticked));

        var moved = OfficeCards.Move(Office(card), 1, Horizon.Tomorrow, Now).Office.FindCard(1)!;
        Assert.Null(moved.Judging);
    }

    [Fact]
    public void The_agent_tool_defers_done_only_with_the_judge_on()
    {
        var card = Card([("Tests green", true)]);
        var book = new OfficeBook(Office(card), OfficeArchive.Empty);
        var line = """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"office_move","arguments":{"refs":["#1"],"when":"done","changed":"A line"}}}""";
        var on = OfficeServer.Answer(line, new OfficeServerInput(book, Now, "1.0", "Personal", Session: "s1", Judge: true));
        Assert.True(on.Book.Office.FindCard(1)!.Judging?.Who == "s1", on.Line);
        Assert.False(on.Book.Office.FindCard(1)!.Done);

        var off = OfficeServer.Answer(line, new OfficeServerInput(book, Now, "1.0", "Personal", Session: "s1"));
        Assert.True(off.Book.Office.FindCard(1)!.Done);
    }

    private static OfficeCard Card(JsonElement items) =>
        Card([.. items.EnumerateArray().Select(i => (i[0].GetString()!, i[1].GetBoolean()))]);

    private static OfficeCard Card(IReadOnlyList<(string Text, bool Done)> items) => new()
    {
        Number = 1,
        Title = "Judge the card",
        When = Horizon.Today,
        Created = Now,
        Description = string.Join("\n", items.Select(i => $"- [{(i.Done ? "x" : " ")}] {i.Text}")),
    };

    private static OfficeData Office(OfficeCard card) => OfficeData.Empty with { Cards = [card] };
}
