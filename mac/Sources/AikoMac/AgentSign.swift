import SwiftUI

/// The sign of an agent beside its limit, where the environment has two (AIKO-716): our own drawings, not
/// the logos (D-648). An agent with no drawing has no sign. The twin of AgentSign.cs.
struct AgentSign: View {
    let agent: String
    let tone: Color

    static func has(_ agent: String) -> Bool { !agent.isEmpty && Glyph.has("agent-" + agent) }

    var body: some View {
        if Self.has(agent) { Glyph("agent-" + agent, .small, tone) }
    }
}
