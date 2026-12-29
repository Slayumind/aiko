using Aiko.Core.Terminal;

namespace Aiko.Core;

/// Aiko in an agent beside Claude Code (AIKO-714): its start hook "agreement" adds her persona to
/// the working agreement. Rows: spec/cases/agent-persona.
public static class AgentPersona
{
    /// Whether the session the hook runs for gets the persona: its environment has her on, and its
    /// agent is not Claude Code, which gets her by its style of answers.
    public static bool For(EnvironmentSettings settings, TerminalSessions sessions, string? sessionId)
    {
        if (sessionId is null || sessions.Find(sessionId) is not { Kind: SessionKind.Agent } session || session.Agent == AgentCatalog.ClaudeId)
        {
            return false;
        }

        return settings.Environments.FirstOrDefault(environment => environment.Name == session.Environment)?.Persona == true;
    }

    /// The text the start hook gives the model: the working agreement, and the persona when the
    /// session gets her. The memory of Aiko comes by hooks of its own (MemoryBridge.IsForAgent).
    public static string HookText(bool persona, Temperament temperament) =>
        persona ? WorkingAgreement.Text + "\n\n" + PersonaPrompt.Compose(temperament) : WorkingAgreement.Text;

    /// The answer of the start hook: additionalContext goes to the model, the person does not see it.
    public static string HookOutput(bool persona, Temperament temperament) =>
        MemoryBridge.HookOutput("SessionStart", HookText(persona, temperament));
}
