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
        TitledFrame(
            padding: EdgeInsets(top: 4, leading: 0, bottom: 10, trailing: 0),
            line: strip.ask == .later ? Theme.hairline : Theme.caution
        ) {
            Text(HooksWords.title(strip.ask, strip.agent))
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Theme.ink)
        } aside: {
            EmptyView()
        } content: {
            Text(HooksWords.text(strip.ask, strip.agent))
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Theme.muted)
                .fixedSize(horizontal: false, vertical: true)
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(.horizontal, 14)
        }
    }
}

/// The one strip over the input: the question of the guard comes first, then the review of the hooks.
struct InputStripView: View {
    @ObservedObject var state: TerminalState

    var body: some View {
        if state.guardStrip != nil {
            GuardStripView(state: state)
        } else if let hooks = state.hooksStrip {
            HooksStripView(strip: hooks)
        }
    }
}
