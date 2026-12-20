using System.Text.Json;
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
}
