using System.Globalization;
using System.Text.Json;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests;

/// The limits of an agent beside Claude Code, by the rows of spec/cases/agent-limits.
[Collection(StringsCollection.Name)]
public class AgentLimitsTests
{
    private static readonly JsonElement Cases = SpecCases.Json("agent-limits");

    private static string Words(LimitSnapshot snapshot) => !snapshot.HasData
        ? "no data"
        : string.Join(" ", snapshot.Windows.OrderBy(window => window.Kind).Select(window => $"{window.Kind} {window.Percent} {window.ResetsAt.ToUnixTimeSeconds()}"))
            + $" at {snapshot.ReceivedAt.ToUnixTimeSeconds()}";

    private static LimitSnapshot Known(JsonElement row)
    {
        if (row.ValueKind == JsonValueKind.Null)
        {
            return LimitSnapshot.NoData("Work");
        }

        var windows = new List<LimitWindow>();
        foreach (var (key, kind) in new[] { ("fiveHour", LimitKind.FiveHour), ("sevenDay", LimitKind.SevenDay) })
        {
            if (row.GetProperty(key) is { ValueKind: JsonValueKind.Array } window)
            {
                windows.Add(new LimitWindow(kind, window[0].GetInt32(), DateTimeOffset.FromUnixTimeSeconds(window[1].GetInt64())));
            }
        }

        return new LimitSnapshot("Work", LimitSource.SessionFile, DateTimeOffset.Parse(row.GetProperty("at").GetString()!, CultureInfo.InvariantCulture), windows);
    }

    [Fact]
    public void The_file_of_a_session_gives_the_windows_and_nothing_else()
    {
        var wrong = new List<string>();
        foreach (var row in Cases.GetProperty("reads").EnumerateArray())
        {
            var text = string.Join("\n", row.GetProperty("lines").EnumerateArray().Select(line => line.GetString()));
            var read = CodexJournal.Limits(text, Known(row.GetProperty("before")));
            if (Words(Known(row.GetProperty("after"))) != Words(read))
            {
                wrong.Add($"{row.GetProperty("name")}: {Words(read)}");
            }
        }

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private static AgentLimit Agent(JsonElement agent, DateTimeOffset now)
    {
        var windows = new List<LimitWindow>();
        foreach (var (key, kind) in new[] { ("fiveHour", LimitKind.FiveHour), ("sevenDay", LimitKind.SevenDay) })
        {
            if (agent.GetProperty(key) is { ValueKind: JsonValueKind.Array } window)
            {
                windows.Add(new LimitWindow(kind, window[0].GetInt32(), now.AddSeconds(window[1].GetInt32())));
            }
        }

        return new AgentLimit(agent.GetProperty("agent").GetString()!, new LimitSnapshot("Work", LimitSource.SessionFile, now.AddSeconds(-agent.GetProperty("ageSeconds").GetInt32()), windows))
        {
            InUse = !agent.TryGetProperty("inUse", out var use) || use.GetBoolean(),
        };
    }

    [Fact]
    public void The_window_speaks_for_the_agent_of_the_open_talk()
    {
        var wrong = new List<string>();
        foreach (var row in Cases.GetProperty("open").EnumerateArray())
        {
            var agents = row.GetProperty("agents").EnumerateArray().Select(agent => Agent(agent, Now)).ToList();
            var limit = LimitBadge.Open(agents, row.GetProperty("open").GetString(), Now);
            var got = limit is { } one ? $"{one.Percent} {BranchChips.Tone(one.Percent)}" : "none";
            var want = row.GetProperty("limit") is { ValueKind: JsonValueKind.Object } expected
                ? $"{expected.GetProperty("percent").GetInt32()} {expected.GetProperty("step").GetString()}"
                : "none";
            if (!string.Equals(want, got, StringComparison.OrdinalIgnoreCase))
            {
                wrong.Add($"{row.GetProperty("name")}: {got}");
            }
        }

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Fact]
    public void Aiko_is_tired_only_when_no_environment_has_an_agent_with_room()
    {
        var wrong = new List<string>();
        foreach (var row in Cases.GetProperty("room").EnumerateArray())
        {
            var rooms = row.GetProperty("environments").EnumerateArray()
                .Select(environment => LimitBadge.Room([.. environment.EnumerateArray().Select(agent => Agent(agent, Now))], Now)).ToList();
            var got = $"{TrayMood.Room(rooms)?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "none"} {BranchChips.Face(SessionCounts.None with { Working = 1 }, rooms, rooms, persona: true)}";
            var want = $"{(row.GetProperty("room").ValueKind == JsonValueKind.Number ? row.GetProperty("room").GetInt32().ToString(System.Globalization.CultureInfo.InvariantCulture) : "none")} {row.GetProperty("face").GetString()}";
            if (want != got)
            {
                wrong.Add($"{row.GetProperty("name")}: {got}");
            }
        }

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Fact]
    public void An_agent_is_in_use_while_a_session_of_it_is_open()
    {
        foreach (var row in Cases.GetProperty("use").EnumerateArray())
        {
            bool? outside = row.GetProperty("outside").ValueKind == JsonValueKind.Null ? null : row.GetProperty("outside").GetBoolean();
            var got = AgentLimit.Works(row.GetProperty("agent").GetString()!, row.GetProperty("runsHere").GetBoolean(), outside);
            Assert.True(got == row.GetProperty("inUse").GetBoolean(), row.ToString());
        }
    }

    [Fact]
    public void The_tooltip_names_the_agent_in_use_or_the_one_with_room()
    {
        foreach (var row in Cases.GetProperty("told").EnumerateArray())
        {
            var agents = row.GetProperty("agents").EnumerateArray().Select(agent => Agent(agent, Now)).ToList();
            var got = LimitBadge.Told(agents, Now) is { } told ? $"{told.Agent} {LimitBadge.For(told.Snapshot, Now)!.Value.Percent}" : "none";
            var want = row.GetProperty("told") is { ValueKind: JsonValueKind.Object } expected
                ? $"{expected.GetProperty("agent").GetString()} {expected.GetProperty("percent").GetInt32()}"
                : "none";
            Assert.True(want == got, $"{row.GetProperty("name")}: {got}");
        }
    }

    [Fact]
    public void A_turn_that_ended_on_the_limit_is_known_by_its_time()
    {
        foreach (var row in Cases.GetProperty("ends").EnumerateArray())
        {
            var text = string.Join("\n", row.GetProperty("lines").EnumerateArray().Select(line => line.GetString()));
            var end = row.GetProperty("end").GetString() is { } at ? DateTimeOffset.Parse(at, System.Globalization.CultureInfo.InvariantCulture) : (DateTimeOffset?)null;
            Assert.True(end == CodexJournal.LimitEnd(text), row.GetProperty("name").GetString());
        }
    }

    [Fact]
    public void The_panel_of_the_spend_has_both_windows_of_an_agent()
    {
        foreach (var language in new[] { StringLanguage.English, StringLanguage.Russian })
        {
            using var speaking = TestLanguage.Speak(language);
            var (name, resets) = language == StringLanguage.English ? (0, 3) : (4, 5);
            foreach (var row in Cases.GetProperty("accounts").EnumerateArray())
            {
                var view = Aiko.Core.Office.AccountView.For(Agent(row.GetProperty("agent"), Now), Now, TimeZoneInfo.Utc);
                var want = row.GetProperty("windows").EnumerateArray().Select(w => $"{w[name]} {w[1]} {w[2]} {w[resets]}").ToList();

                Assert.Equal(want, view.Windows.Select(w => $"{w.Name} {w.Percent} {w.Step.ToString().ToLowerInvariant()} {w.Resets}"));
                Assert.Equal(row.GetProperty("note").GetBoolean(), view.Note.Length > 0);
            }
        }
    }

    [Fact]
    public void An_environment_shows_the_agent_closer_to_its_end()
    {
        var wrong = new List<string>();
        foreach (var row in Cases.GetProperty("nearest").EnumerateArray())
        {
            var agents = row.GetProperty("agents").EnumerateArray().Select(agent => Agent(agent, Now)).ToList();

            var badge = LimitBadge.Nearest(agents, Now);
            var got = badge is { } one ? $"{one.Agent} {one.Kind} {one.Percent} {BranchChips.Tone(one.Percent)}" : "none";
            var want = row.GetProperty("badge") is { ValueKind: JsonValueKind.Object } expected
                ? $"{expected.GetProperty("agent").GetString()} {expected.GetProperty("kind").GetString()} {expected.GetProperty("percent").GetInt32()} {expected.GetProperty("step").GetString()}"
                : "none";
            if (!string.Equals(want, got, StringComparison.OrdinalIgnoreCase))
            {
                wrong.Add($"{row.GetProperty("name")}: {got}");
            }
        }

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }
}
