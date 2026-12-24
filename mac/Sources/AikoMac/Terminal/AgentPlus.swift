import AikoKit
import SwiftUI

/// The plus of a folder (D-648). With one agent it starts that agent. With more it opens under the
/// mouse into their names, in words: the agent of the environment stands at the right, where the plus
/// was, and is lit, so a quick click starts it. The whole strip of names takes the mouse: a hole
/// between two names would close it on the way from one to the other.
///
/// The twin of AgentPlus.cs.
struct AgentPlus: View {
    /// The agent of the environment first, then the others.
    let agents: [AgentDescription]

    /// The names are open: they need the place of the buttons beside the plus.
    @Binding var open: Bool
    let pick: (String) -> Void

    var body: some View {
        HStack(spacing: 0) {
            if open, agents.count > 1 {
                ForEach(agents.reversed(), id: \.id) { name($0) }
            } else {
                Button { pick(agents.first?.id ?? AgentCatalog.claudeId) } label: {
                    Glyph("plus", .small)
                        .frame(width: Theme.actionRow, height: Theme.actionRow)
                        .modifier(HoverLight())
                        .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
                .tip(Strings.terminalGroupNewSession)
            }
        }
        .contentShape(Rectangle())
        .onHoverFading { open = $0 && agents.count > 1 }
    }

    private func name(_ agent: AgentDescription) -> some View {
        Button { pick(agent.id) } label: {
            Text(agent.name)
                .font(Theme.mono(Theme.textTiny))
                .foregroundStyle(Lit(agent.id == agents.first?.id ? Theme.ink : Theme.muted))
                .fixedSize()
                // The space around a name is part of its button, as around an icon.
                .padding(.horizontal, 6)
                .frame(height: Theme.actionRow)
                .modifier(HoverLight())
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .tip(Strings.format(Strings.terminalNewSessionWith, agent.name))
    }
}
