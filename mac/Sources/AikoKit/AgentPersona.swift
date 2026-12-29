import Foundation

/// Aiko in an agent beside Claude Code (AIKO-714): its start hook "agreement" adds her persona to
/// the working agreement. Rows: spec/cases/agent-persona. The twin of AgentPersona.cs.
public enum AgentPersona {
    /// Whether the session the hook runs for gets the persona: its environment has her on, and its
    /// agent is not Claude Code, which gets her by its style of answers.
    public static func forSession(_ settings: EnvironmentSettings, _ sessions: TerminalSessions, _ sessionId: String?) -> Bool {
        guard let sessionId, let session = sessions.find(sessionId), session.kind == .agent, session.agent != AgentCatalog.claudeId else {
            return false
        }
        return settings.environments.first { $0.name == session.environment }?.persona == true
    }

    /// The text the start hook gives the model: the working agreement, and the persona when the
    /// session gets her. The memory of Aiko comes by hooks of its own (MemoryBridge.isForAgent).
    public static func hookText(_ persona: Bool, _ temperament: Temperament) -> String {
        persona ? WorkingAgreement.text + "\n\n" + PersonaPrompt.compose(temperament) : WorkingAgreement.text
    }

    /// The answer of the start hook: additionalContext goes to the model, the person does not see it.
    /// Nil when there is no text: an empty block would tell the model nothing and still take a hook.
    public static func hookOutput(_ persona: Bool, _ temperament: Temperament) -> String? {
        let text = hookText(persona, temperament)
        return text.isEmpty ? nil : MemoryBridge.hookOutput("SessionStart", text)
    }
}
