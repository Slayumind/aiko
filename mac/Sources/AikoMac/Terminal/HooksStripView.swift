import AikoKit
import SwiftUI

/// The review of the hooks as the strip shows it.
struct HooksStrip: Equatable {
    let session: String
    let ask: HooksAsk
    let agent: String
}

/// The first talk with an agent that asks the person to review the hooks of Aiko (D-649): a yellow
/// strip over the input says why and where to go on. Put off, a quiet line says what is missing.
///
/// The twin of TerminalPanel.Hooks.cs.
struct HooksStripView: View {
    let strip: HooksStrip

    var body: some View {
        WordStripView(
            title: HooksWords.title(strip.ask, strip.agent), text: HooksWords.text(strip.ask, strip.agent),
            line: strip.ask == .later ? Theme.hairline : Theme.caution)
    }
}

/// The one strip over the input: a session with no program has nothing else to say; then the question of
/// the guard comes first, then the review of the hooks.
struct InputStripView: View {
    @ObservedObject var state: TerminalState

    var body: some View {
        if let words = state.problemStrip {
            WordStripView(title: words.title, text: words.text, line: Theme.destructive)
        } else if state.guardStrip != nil {
            GuardStripView(state: state)
        } else if let hooks = state.hooksStrip {
            HooksStripView(strip: hooks)
        }
    }
}
