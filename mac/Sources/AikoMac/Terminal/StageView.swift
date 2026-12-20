import AikoKit
import SwiftUI

/// What stands in place of the terminal, the twin of ShowMain in TerminalPanel.Palette.cs: nothing
/// when the terminal shows, a message when there is no session or the session has no terminal
/// (D-421), and the question before every session stops.
enum StageMessage: Equatable {
    case none
    case noSessions(environment: String)
    case problem(StartProblem, shell: Bool, folder: String, program: String)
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
        case .problem(let problem, let shell, let folder, let program):
            notStarted(problem, shell: shell, folder: folder, program: program)
        case .ask(let question):
            ask(question)
        }
    }

    /// An environment with no open session: two lines in place of the terminal, what to do and
    /// where the closed ones are (D-557). No buttons and no pictures: the keys line has the keys.
    private func noSessions(_ environment: String) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            Text(Strings.format(Strings.terminalEmptyTitle, environment))
                .font(Theme.mono(Theme.textBody, weight: .medium))
                .foregroundStyle(Theme.ink)
            Text(Strings.terminalEmptyBody)
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Theme.quietText)
        }
        .fixedSize(horizontal: false, vertical: true)
        .padding(.horizontal, Theme.pageGutter)
        .padding(.vertical, 14)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
        .background(Theme.background)
    }

    /// A session without its terminal says why and what to do about it (D-421), with the pairs of
    /// MainKeys under the words (D-609).
    private func notStarted(_ problem: StartProblem, shell: Bool, folder: String, program: String) -> some View {
        let words: (title: String, body: String) = switch problem {
        case .folderGone:
            (Strings.format(Strings.terminalFolderGoneTitle, ShellAsk.folderName(folder)),
             shell ? Strings.terminalFolderGoneShell : Strings.terminalFolderGoneBody)
        case .failed:
            (shell ? Strings.terminalShellNotStartedTitle : Strings.format(Strings.terminalNotStartedTitle, program),
             Strings.format(Strings.terminalNotStartedBody, program))
        case .noClaude:
            (Strings.format(Strings.terminalNotStartedTitle, program), Strings.format(Strings.terminalNotStartedBody, program))
        }
        return VStack(alignment: .leading, spacing: 0) {
            Text(words.title)
                .font(Theme.mono(Theme.textTitle, weight: .medium))
                .foregroundStyle(Theme.ink)
                .fixedSize(horizontal: false, vertical: true)
                .padding(.bottom, 8)
            WrappedText(Text(words.body).foregroundColor(Theme.muted), size: Theme.textBody)
            MainPairs(actions: state.mainActions).padding(.top, 14)
        }
        .frame(maxWidth: 520, alignment: .leading)
        .padding(.horizontal, 40)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .leading)
        .background(Theme.background)
    }

    /// Before every session stops: the red strip of every step that ends work, with what stops in
    /// it, and «Space hold stop · Esc keep» under it (D-561, D-609), over a quieter page.
    private func ask(_ question: StopQuestion) -> some View {
        ZStack(alignment: .top) {
            Theme.scrim
            VStack(alignment: .trailing, spacing: 12) {
                HoldStrip(hold: state.stopHold, words: question.body, caption: question.title)
                MainPairs(actions: state.mainActions)
            }
            .frame(width: 420)
            .background(Theme.background)
            .padding(.top, 28)
            .padding(.horizontal, 20)
        }
    }
}

/// The pairs of the page in place of a terminal, in a row.
struct MainPairs: View {
    let actions: [KeyAction]

    var body: some View {
        HStack(spacing: Theme.keysPairGap) {
            ForEach(Array(actions.enumerated()), id: \.offset) { _, action in KeyPairButton(action: action) }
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
