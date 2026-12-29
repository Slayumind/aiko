import SwiftUI

/// The sign of an agent, at every place that names one in a list or a choice (AIKO-721): beside its
/// limit, in the second line of a session, at the plus, at its account and in the choice of the default
/// provider. Our own drawings, not the logos (D-648). An agent with no drawing has no sign. The twin of
/// AgentSign.cs.
struct AgentSign: View {
    let agent: String
    let tone: Color

    static func has(_ agent: String) -> Bool { !agent.isEmpty && Glyph.has("agent-" + agent) }

    var body: some View {
        if Self.has(agent) { Glyph("agent-" + agent, .small, tone) }
    }
}
