using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests;

/// The persona of Aiko in an agent beside Claude Code, by the rows of spec/cases/agent-persona.
public class AgentPersonaTests
{
    private static readonly JsonElement Cases = SpecCases.Json("agent-persona");

    private static EnvironmentSettings Settings() => new(
        [.. Cases.GetProperty("environments").EnumerateArray().Select(environment =>
            new AikoEnvironment(environment.GetProperty("name").GetString()!, ["C:/x/" + environment.GetProperty("name").GetString()])
            {
                Persona = environment.GetProperty("persona").GetBoolean(),
            })]);

    private static TerminalSessions Sessions()
    {
        var sessions = TerminalSessions.Empty;
        foreach (var session in Cases.GetProperty("sessions").EnumerateArray())
        {
            var shell = session.TryGetProperty("kind", out var kind) && kind.GetString() == "shell";
            sessions = sessions.Add(
                session.GetProperty("id").GetString()!, session.GetProperty("environment").GetString()!, "C:/work", "", 1,
                shell ? SessionKind.Shell : SessionKind.Agent, session.GetProperty("agent").GetString()!);
        }

        return sessions;
    }

    [Fact]
    public void Only_an_agent_beside_Claude_Code_where_she_is_on_gets_her()
    {
        var wrong = Cases.GetProperty("rows").EnumerateArray()
            .Where(row => row.GetProperty("persona").GetBoolean() != AgentPersona.For(Settings(), Sessions(), row.GetProperty("session").GetString()))
            .Select(row => row.GetProperty("name").GetString())
            .ToList();

        Assert.Empty(wrong);
    }

    [Fact]
    public void The_hook_brings_the_agreement_and_then_the_persona()
    {
        Assert.Equal(WorkingAgreement.Text, AgentPersona.HookText(false, Temperament.Normal));
        var both = AgentPersona.HookText(true, Temperament.Musou);
        Assert.StartsWith(WorkingAgreement.Text, both);
        Assert.EndsWith(PersonaPrompt.Compose(Temperament.Musou), both);
    }

    /// Codex cuts the middle out of a hook's text that is over its limit, 2500 tokens when none is
    /// given. It counts four bytes as a token.
    [Fact]
    public void Codex_takes_the_whole_text_at_every_temperament()
    {
        var start = AgentLaunchPlan.For(
            AgentCatalog.Find("codex")!,
            new LaunchRequest(@"C:\x", @"C:\", "Work", "s-1", false, BridgePath: @"C:\b.exe", Account: @"C:\a"), [])
            .Arguments.Single(argument => argument.StartsWith("hooks.SessionStart=", StringComparison.Ordinal));
        var hooks = start.Split("{type=").Skip(1).ToList();
        var limits = hooks.Select(hook => Regex.Match(hook, @"additionalContextLimit=(\d+)")).ToList();

        Assert.Equal(5, hooks.Count);
        Assert.All(limits, limit => Assert.True(limit.Success));
        Assert.All(Enum.GetValues<Temperament>(), temperament =>
            Assert.InRange(Encoding.UTF8.GetByteCount(AgentPersona.HookText(true, temperament)) / 4, 1, int.Parse(limits[0].Groups[1].Value)));

        // A letter of any language is at most three bytes, and a hook of the memory keeps to its own cut.
        Assert.InRange(MemoryPrompt.Rules(new DateOnly(2026, 12, 23)).Length, 1, MemoryBridge.HookLimit);
        Assert.All(limits.Skip(2), limit => Assert.InRange(MemoryBridge.HookLimit * 3 / 4, 1, int.Parse(limit.Groups[1].Value)));
    }

    [Fact]
    public void Only_a_hook_that_names_an_agent_asks_whether_the_session_gets_the_memory()
    {
        Assert.True(MemoryBridge.IsForAgent(["memory", "facts", "codex"]));
        Assert.False(MemoryBridge.IsForAgent(["memory", "facts"]));
        Assert.False(MemoryBridge.IsForAgent(["guard", "facts", "codex"]));
        Assert.Equal(MemoryBridgeMode.Facts, MemoryBridge.ModeFor(["memory", "facts", "codex"]));
    }
}
