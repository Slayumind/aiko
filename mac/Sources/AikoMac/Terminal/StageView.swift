import AikoKit
import SwiftUI

/// What stands in place of the terminal, the twin of ShowMain in TerminalPanel.Palette.cs: nothing
/// when the terminal shows or its session did not start (the red strip says why), a message when there
/// is no session, and the question before every session stops.
enum StageMessage: Equatable {
    case none
    case noSessions(environment: String)
    case ask(StopQuestion)
}

struct StageView: View {
    @ObservedObject var state: TerminalState

    var body: some View {
        switch state.stage {
        case .none:
            Color.clear.allowsHitTesting(false)
        case .noSessions(let environment):
            noSessions(environment)
        case .ask(let question):
            ask(question)
        }
    }

    /// An environment with no open session (D-557, D-665): nothing is wrong, so the frame of the terminal
    /// is quiet, with one line of what to do and where the closed ones are. No buttons: the keys line
    /// has the keys.
    private func noSessions(_ environment: String) -> some View {
        WordStripView(title: Strings.format(Strings.terminalEmptyTitle, environment), text: Strings.terminalEmptyBody, line: Theme.hairline)
            .padding(EdgeInsets(top: 8, leading: 20, bottom: 14, trailing: 20))
            .frame(maxWidth: .infinity, maxHeight: .infinity)
            .background(Theme.background)
    }

    /// Before every session stops: the red strip of every step that ends work, with what stops in
    /// it (D-561, D-609), over a quieter page. Its answers are in the keys line, as those of every
    /// question.
    private func ask(_ question: StopQuestion) -> some View {
        ZStack(alignment: .top) {
            Theme.scrim
            HoldStrip(hold: state.stopHold, words: question.body, caption: question.title)
                .frame(maxWidth: 420)
                .background(Theme.background)
                .padding(.top, 24)
                .padding(.horizontal, 20)
        }
    }
}

/// The bar in place of the editor when Claude Code ended by itself (D-351): the conversation is
/// saved, and Enter or the pair starts it again with --resume.
struct StoppedView: View {
    @ObservedObject var state: TerminalState

    var body: some View {
        HStack(spacing: Theme.keysPairGap) {
            Text(Strings.format(Strings.terminalStoppedLine, state.program))
                .font(Theme.mono(Theme.textBody))
                .foregroundStyle(Theme.muted)
                .fixedSize(horizontal: false, vertical: true)
                .frame(maxWidth: .infinity, alignment: .leading)
            KeyPairButton(action: KeyAction(MainKeys.resume) { state.onResume?() })
        }
        .padding(EdgeInsets(top: 10, leading: Theme.panelSide, bottom: 12, trailing: Theme.panelSide))
    }
}
