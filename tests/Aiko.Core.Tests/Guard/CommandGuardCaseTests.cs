using System.Text.Json;
using Aiko.Core.Guard;

namespace Aiko.Core.Tests.Guard;

/// spec/cases/command-guard: the commands the hook stops before they run (D-594).
public class CommandGuardCaseTests
{
    private static readonly JsonElement Cases = SpecCases.Json("command-guard");

    public static TheoryData<string> Names() => [.. Cases.GetProperty("cases").EnumerateArray().Select(c => c.GetProperty("name").GetString()!)];

    [Theory]
    [MemberData(nameof(Names))]
    public void The_guard_finds_what_cannot_be_undone(string name)
    {
        var row = Cases.GetProperty("cases").EnumerateArray().First(c => c.GetProperty("name").GetString() == name);
        var risk = CommandGuard.Check(
            row.GetProperty("command").GetString(),
            row.TryGetProperty("shell", out var shell) && shell.GetString() == "powershell" ? GuardShell.PowerShell : GuardShell.Bash,
            Cases.GetProperty("folder").GetString()!,
            Cases.GetProperty("home").GetString()!,
            Cases.GetProperty("temp").GetString()!);
        var kind = row.GetProperty("kind");
        Assert.Equal(kind.ValueKind == JsonValueKind.Null ? null : kind.GetString(), risk is null ? null : char.ToLowerInvariant(risk.Kind.ToString()[0]) + risk.Kind.ToString()[1..]);
    }

    [Fact]
    public void The_risk_names_the_part_that_cannot_be_undone()
    {
        var risk = CommandGuard.Check("dotnet test && git push origin main", GuardShell.Bash, "C:/work/app", "C:/Users/me", "C:/Temp");
        Assert.Equal("git push origin main", risk!.Command);
    }

    [Fact]
    public void Only_a_call_of_Bash_or_PowerShell_is_read()
    {
        Assert.Equal(("git push", "C:/work", GuardShell.Bash), GuardHook.Read("""{"tool_name":"Bash","tool_input":{"command":"git push"},"cwd":"C:/work"}"""));
        Assert.Equal(("rm x", "", GuardShell.PowerShell), GuardHook.Read("""{"tool_name":"PowerShell","tool_input":{"command":"rm x"}}"""));
        Assert.Null(GuardHook.Read("""{"tool_name":"Edit","tool_input":{"file_path":"a"}}"""));
        Assert.Null(GuardHook.Read("not json"));
    }

    [Fact]
    public void Each_verdict_says_allow_deny_or_ask_and_a_pass_says_nothing()
    {
        var risk = new GuardRisk(GuardKind.Push, "git push");
        Assert.Contains("\"permissionDecision\":\"allow\"", GuardHook.Output(GuardVerdict.Allowed, risk));
        Assert.Contains("\"permissionDecision\":\"allow\"", GuardHook.Output(GuardVerdict.AllowedForSession, risk));
        Assert.Contains("\"permissionDecision\":\"deny\"", GuardHook.Output(GuardVerdict.Refused, risk));
        Assert.Contains("\"permissionDecision\":\"deny\"", GuardHook.Output(GuardVerdict.Expired, risk));
        Assert.Contains("\"permissionDecision\":\"ask\"", GuardHook.Output(GuardVerdict.AskClaude, risk));
        Assert.Null(GuardHook.Output(GuardVerdict.Pass, risk));
    }

    [Fact]
    public void Only_the_answer_to_this_question_counts_and_without_one_it_expires_in_30_minutes()
    {
        var ask = new GuardAsk("a1", GuardKind.Push, "git push", "C:/work", 1_000);
        Assert.Null(GuardHook.Answered(ask, null, 1_000 + 60_000));
        Assert.Null(GuardHook.Answered(ask, new GuardAnswer("old", true, 2_000), 2_000));
        Assert.Equal(GuardVerdict.Allowed, GuardHook.Answered(ask, new GuardAnswer("a1", true, 2_000), 2_000));
        Assert.Equal(GuardVerdict.Refused, GuardHook.Answered(ask, new GuardAnswer("a1", false, 2_000), 2_000));
        Assert.Equal(GuardVerdict.Expired, GuardHook.Answered(ask, null, 1_000 + (long)TimeSpan.FromMinutes(30).TotalMilliseconds));
    }

    [Fact]
    public void Ctrl_Y_allows_the_kind_for_the_session_and_only_that_kind()
    {
        var ask = new GuardAsk("a1", GuardKind.Push, "git push", "C:/work", 1_000);
        Assert.Equal(GuardVerdict.AllowedForSession, GuardHook.Answered(ask, new GuardAnswer("a1", true, 2_000, ForSession: true), 2_000));
        Assert.Equal(GuardVerdict.Refused, GuardHook.Answered(ask, new GuardAnswer("a1", false, 2_000, ForSession: true), 2_000));

        var allowed = GuardAllowance.None.With(GuardKind.Push);
        Assert.Equal(GuardVerdict.AllowedForSession, GuardHook.Allowed(new GuardRisk(GuardKind.Push, "git push origin main"), allowed));
        Assert.Null(GuardHook.Allowed(new GuardRisk(GuardKind.RemoveOutside, "rm -f C:/x"), allowed));
        Assert.Null(GuardHook.Allowed(new GuardRisk(GuardKind.Push, "git push"), GuardAllowance.None));
    }

    [Fact]
    public void An_allowance_survives_its_file_and_a_broken_one_allows_nothing()
    {
        var allowed = GuardAllowance.None.With(GuardKind.Push).With(GuardKind.RemoveTree);
        Assert.True(GuardAllowance.FromJson(allowed.ToJson()).Kinds.SetEquals(allowed.Kinds));
        Assert.Empty(GuardAllowance.FromJson("not json").Kinds);
        Assert.Empty(GuardAllowance.FromJson(null).Kinds);
        Assert.Equal([GuardKind.Push], GuardAllowance.FromJson("{\"kinds\":[\"Push\",\"Nonsense\"]}").Kinds);
        var answer = new GuardAnswer("a1", true, 43, ForSession: true);
        Assert.Equal(answer, GuardAnswer.FromJson(answer.ToJson()));
    }

    [Fact]
    public void A_question_and_an_answer_survive_their_files()
    {
        var ask = new GuardAsk("a1", GuardKind.RemoveTree, "rm -rf \"C:/x y\"", "C:/work", 42);
        Assert.Equal(ask, GuardAsk.FromJson(ask.ToJson()));
        var answer = new GuardAnswer("a1", false, 43);
        Assert.Equal(answer, GuardAnswer.FromJson(answer.ToJson()));
        Assert.Null(GuardAsk.FromJson("{broken"));
        Assert.Null(GuardAsk.AskFile("../evil", "a1"));
        Assert.Null(GuardAsk.AskFile("s-1", "../a1"));
    }

    /// Two subagents of one session ask at once: each question has its own file and its own answer.
    [Fact]
    public void Each_question_of_a_session_has_its_own_files()
    {
        Assert.Equal("s-1.a1.ask.json", GuardAsk.AskFile("s-1", "a1"));
        Assert.Equal("s-1.a1.answer.json", GuardAsk.AnswerFile("s-1", "a1"));
        Assert.NotEqual(GuardAsk.AskFile("s-1", "a1"), GuardAsk.AskFile("s-1", "b2"));
        Assert.Equal(("s-1", "a1"), GuardAsk.OfAskFile("s-1.a1.ask.json"));
        Assert.Null(GuardAsk.OfAskFile("s-1.ask.json"));
        Assert.Null(GuardAsk.OfAskFile("s-1.allow.json"));
    }

    [Fact]
    public void A_window_that_starts_takes_away_allowances_and_expired_questions_only()
    {
        var ask = new GuardAsk("a1", GuardKind.Push, "git push", "C:/work", 1_000).ToJson();
        Assert.True(GuardAsk.IsLeftover("s-1.allow.json", "{}", 0));
        Assert.False(GuardAsk.IsLeftover("s-1.a1.ask.json", ask, 2_000));
        Assert.True(GuardAsk.IsLeftover("s-1.a1.ask.json", ask, 1_000 + (long)GuardAsk.Wait.TotalMilliseconds));
        Assert.True(GuardAsk.IsLeftover("s-1.a1.ask.json", "{broken", 2_000));
        Assert.False(GuardAsk.IsLeftover("s-1.a1.answer.json", "{}", 2_000));
    }

    [Fact]
    public void The_rules_plugin_waits_for_the_guard_and_blocks_on_its_failure()
    {
        var hooks = JsonDocument.Parse(RulesPlugin.Files("C:/aiko/bridge.exe")["hooks/hooks.json"]).RootElement;
        var guard = hooks.GetProperty("hooks").GetProperty("PreToolUse")[0];
        Assert.Equal("Bash|PowerShell", guard.GetProperty("matcher").GetString());
        var hook = guard.GetProperty("hooks")[0];
        Assert.Equal("guard", hook.GetProperty("args")[0].GetString());
        Assert.Equal("block", hook.GetProperty("onFailure").GetString());
        Assert.True(hook.GetProperty("timeout").GetInt32() > 30 * 60);
        Assert.False(hook.TryGetProperty("async", out _));
    }
}
