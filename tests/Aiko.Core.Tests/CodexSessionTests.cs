using System.Text.Json;
using Aiko.Core.Guard;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests;

/// A session of Codex in the terminal of Aiko, by the rows of spec/cases/codex-session.
public class CodexSessionTests
{
    private static readonly JsonElement Cases = SpecCases.Json("codex-session");
    private static readonly AgentDescription Codex = AgentCatalog.Find("codex")!;

    private static string[] Words(JsonElement list) => [.. list.EnumerateArray().Select(one => one.GetString()!)];

    private static LaunchRequest Request(JsonElement row)
    {
        string Word(string key) => row.GetProperty(key).GetString()!;
        return new LaunchRequest(
            @"C:\Users\me\.codex-work",
            @"C:\Users\me",
            "Work",
            "s-1",
            row.GetProperty("started").GetBoolean(),
            ConversationId: Word("conversation"),
            FirstPrompt: Word("prompt"),
            BridgePath: Word("bridge"),
            Account: Word("account"),
            Office: row.GetProperty("office").GetBoolean(),
            Sandbox: row.GetProperty("sandbox").GetBoolean(),
            Persona: row.TryGetProperty("persona", out var persona) && persona.GetBoolean());
    }

    [Fact]
    public void A_start_brings_the_rules_and_the_Office_as_settings_of_one_run()
    {
        foreach (var row in Cases.GetProperty("starts").EnumerateArray())
        {
            var name = row.GetProperty("name").GetString();
            var all = AgentLaunchPlan.For(Codex, Request(row), []).Arguments;
            Assert.True(row.GetProperty("noDaemon").GetBoolean() == all.Contains("--no-daemon"), name);
            var arguments = all.Where(word => word != "--no-daemon").ToList();
            var flags = row.GetProperty("flags").GetInt32();
            var settings = string.Join("\n", arguments.Take(flags * 2));

            Assert.True(flags == arguments.Count(one => one == "-c"), name);
            Assert.Equal(Words(row.GetProperty("last")), arguments.Skip(flags * 2));
            Assert.All(Words(row.GetProperty("has")), piece => Assert.Contains(piece, settings));
            Assert.All(Words(row.GetProperty("hasNot")).Where(piece => piece != "{"), piece => Assert.DoesNotContain(piece, settings));
            Assert.DoesNotContain("{bridge", settings);
            Assert.DoesNotContain("{account", settings);
        }
    }

    [Fact]
    public void The_row_says_what_Codex_does()
    {
        foreach (var row in Cases.GetProperty("events").EnumerateArray())
        {
            var found = TerminalEvent.FromHook(row.GetProperty("input").GetRawText(), 1, Codex);

            Assert.Equal(row.GetProperty("kind").GetString(), found?.Kind.ToString(), ignoreCase: true);
            Assert.Equal(row.GetProperty("detail").GetString(), found?.Detail);
        }
    }

    [Fact]
    public void The_title_says_only_whether_a_turn_goes_on()
    {
        foreach (var row in Cases.GetProperty("titles").EnumerateArray())
        {
            var title = ClaudeTitle.Parse(row.GetProperty("title").GetString(), Codex);

            Assert.Equal(row.GetProperty("working").GetBoolean(), title?.Working);
            Assert.Null(title?.SessionName);
        }

        Assert.Equal("the subject", ClaudeTitle.Parse("✳ the subject", AgentCatalog.Claude)?.SessionName);
    }

    /// From the hook and the title to the sign the tab of the environment and the island draw.
    [Fact]
    public void The_tab_and_the_island_show_what_Codex_does()
    {
        var wrong = new List<string>();
        foreach (var row in Cases.GetProperty("signs").EnumerateArray())
        {
            ClaudeTitle? title = null;
            TerminalEvent? last = null;
            long now = 0, seenAt = 0, answeredAt = 0;
            foreach (var step in row.GetProperty("steps").EnumerateArray())
            {
                now += 1000;
                if (step.TryGetProperty("title", out var text))
                {
                    title = ClaudeTitle.Parse(text.GetString(), Codex);
                }
                else if (step.TryGetProperty("hook", out var hook))
                {
                    var came = TerminalEvent.FromHook(hook.GetRawText(), now, Codex)!;
                    last = came.Replaces(last) ? TerminalEvent.FromJson(came.ToJson()) : last;
                }
                else if (step.TryGetProperty("typed", out _))
                {
                    answeredAt = now;
                }
                else
                {
                    seenAt = now;
                }
            }

            var name = row.GetProperty("name").GetString();
            var activity = TerminalPulse.Of(title, last, seenAt, answeredAt);
            var signs = string.Concat(SessionCounts.Of([("s", activity)]).Marks.Where(mark => mark.Count > 0).Select(mark => StateSigns.Text(mark.Sign)));
            var says = TerminalPulse.Says(activity, last);

            if ((row.GetProperty("sign").GetString() ?? "") != signs
                || !string.Equals(row.GetProperty("says").GetString(), says?.Kind.ToString(), StringComparison.OrdinalIgnoreCase)
                || row.GetProperty("detail").GetString() != says?.Detail)
            {
                wrong.Add($"{name}: sign '{signs}', says {says?.Kind} '{says?.Detail}'");
            }
        }

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Fact]
    public void The_guard_reads_the_shell_behind_Bash_and_answers_as_Codex_understands()
    {
        foreach (var row in Cases.GetProperty("guard").GetProperty("shells").EnumerateArray())
        {
            var platform = row.GetProperty("platform").GetString() == "windows" ? PlatformConventions.Windows : PlatformConventions.MacOS;

            Assert.Equal(row.GetProperty("shell").GetString(), GuardHook.BashOf(AgentCatalog.Find(row.GetProperty("agent").GetString())!, platform).ToString());
        }

        var risk = new GuardRisk(GuardKind.Push, "git push");
        foreach (var row in Cases.GetProperty("guard").GetProperty("outputs").EnumerateArray())
        {
            var output = GuardHook.Output(Enum.Parse<GuardVerdict>(row.GetProperty("verdict").GetString()!), risk, Codex);
            if (row.GetProperty("says").GetString() is { } decision)
            {
                Assert.Contains($"\"permissionDecision\":\"{decision}\"", output);
            }
            else
            {
                Assert.Null(output);
            }
        }

        Assert.Contains("\"ask\"", GuardHook.Output(GuardVerdict.AskClaude, risk, AgentCatalog.Claude));
    }

    [Fact]
    public void An_argument_reaches_the_program_of_Windows_whole()
    {
        foreach (var row in Cases.GetProperty("lines").EnumerateArray())
        {
            Assert.Equal($"\"p.exe\" {row.GetProperty("word").GetString()}", AgentLaunchPlan.WindowsLine("p.exe", [row.GetProperty("argument").GetString()!]));
        }
    }

    [Fact]
    public void The_person_is_asked_about_the_hooks_until_they_run_and_again_when_they_change()
    {
        var reviews = Cases.GetProperty("reviews");
        string Word(string key) => reviews.GetProperty(key).GetString()!;

        var ran = TerminalSessions.Empty.HooksRan(Word("folder"), Word("hooks"));
        var read = TerminalSessions.FromJson(ran.ToJson());

        Assert.True(TerminalSessions.Empty.AsksHooks(Word("folder"), Word("hooks")));
        Assert.False(TerminalSessions.Empty.AsksHooks(Word("folder"), ""));
        Assert.False(read.AsksHooks(Word("folder"), Word("hooks")));
        Assert.True(read.AsksHooks(Word("folder"), Word("other")));
        Assert.Same(read, read.HooksRan(Word("folder"), Word("hooks")));
        Assert.DoesNotContain("hooks", TerminalSessions.Empty.ToJson());
    }

    [Fact]
    public void Codex_says_itself_whether_the_hooks_are_reviewed()
    {
        foreach (var row in Cases.GetProperty("trust").EnumerateArray())
        {
            var expected = row.GetProperty("trusted");

            Assert.Equal(expected.ValueKind == JsonValueKind.Null ? null : expected.GetBoolean(), HooksReview.Trusted(row.GetProperty("line").GetRawText()));
        }

        Assert.Null(HooksReview.Trusted("not json"));
        Assert.All(HooksReview.Lines("C:\\a b"), line => Assert.DoesNotContain('\n', line));
        Assert.NotEmpty(Codex.HooksServer);
    }

    /// The text of the review is the text of the hooks: the Office of an environment is not in it,
    /// so turning it on does not ask again.
    [Fact]
    public void Only_an_agent_that_reviews_hooks_has_something_to_ask()
    {
        var row = Cases.GetProperty("starts")[0];

        Assert.NotEmpty(AgentLaunchPlan.HooksText(Codex, Request(row)));
        Assert.Equal(AgentLaunchPlan.HooksText(Codex, Request(row)), AgentLaunchPlan.HooksText(Codex, Request(row) with { Office = false, Started = true }));
        Assert.Empty(AgentLaunchPlan.HooksText(Codex, Request(row) with { BridgePath = "" }));
        Assert.Empty(AgentLaunchPlan.HooksText(AgentCatalog.Claude, Request(row)));
    }

    /// The skills come and go with the same switches as for Claude Code, and nothing runs twice.
    [Fact]
    public void The_plugins_follow_the_environment_and_run_only_for_what_changed()
    {
        var plugins = Codex.Plugins!;
        var full = new AikoEnvironment("Work", ["c"]) { Persona = true, OfficeFolder = "o" };
        var wanted = AgentShelf.Wanted(full, "1.3.0+a");
        var office = AgentShelf.Wanted(full with { Persona = false }, "1.3.0+a");
        string[] Lines(IReadOnlyDictionary<string, string> taken, IReadOnlyDictionary<string, string> now) =>
            [.. AgentShelf.Commands(plugins, "m", taken, now).Select(command => string.Join(' ', command))];

        Assert.Equal(["plugin marketplace add m", "plugin add aiko@aiko", "plugin add aiko-office@aiko"], Lines(AgentShelf.ReadNote(null), wanted));
        Assert.Empty(Lines(AgentShelf.ReadNote(AgentShelf.Note(wanted)), wanted));
        Assert.Equal(["plugin remove aiko@aiko"], Lines(wanted, office));
        Assert.Equal(["plugin marketplace add m", "plugin add aiko@aiko"], Lines(wanted, AgentShelf.Wanted(full, "1.4.0+b")));
        Assert.Contains("skills/office/SKILL.md", AgentShelf.OfficeFiles().Keys);
    }

    [Fact]
    public void A_row_names_the_agent_only_when_it_is_not_the_one_of_the_environment()
    {
        var sessions = TerminalSessions.Empty.Add("a", "Work", "/w", "", 1).Add("b", "Work", "/w", "", 1, agent: "codex").Add("c", "Work", "/w", "", 1, SessionKind.Shell);
        string[] Agents(string usual) => [.. SessionRows.For(sessions, "Work", _ => null, usual: usual)[0].Rows.Select(row => row.Agent)];

        Assert.Equal(["", "Codex", ""], Agents("claude"));
        Assert.Equal(["Claude", "", ""], Agents("codex"));
    }

    [Fact]
    public void The_hook_names_its_agent()
    {
        Assert.Equal("codex", TerminalEvent.AgentFrom(["terminal-event", "codex"]).Id);
        Assert.Equal("claude", TerminalEvent.AgentFrom(["terminal-event"]).Id);
        Assert.Equal("claude", TerminalEvent.AgentFrom(["guard", "somebody"]).Id);
    }
}
