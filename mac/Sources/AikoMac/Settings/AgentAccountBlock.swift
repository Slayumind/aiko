import AikoKit
import SwiftUI

/// The account of one agent beside Claude Code as a frame: its state, the folder of its sign-in and a
/// quiet line: what to do at this stage, or where the sign-in stays. In the settings the pair of the
/// stage stands in the frame; on the first run it stands in the keys line, and the frame has none. The
/// twin of Settings/AgentAccountBlock.cs.
struct AgentAccountBlock: View {
    @ObservedObject var account: AgentConnection

    /// Given by the page: the folder is made by the name of the environment, so it follows a new name.
    let folder: String

    /// The page that takes the pair, or nil on the first run.
    let keys: PageKeys?

    var body: some View {
        let line = account.line
        AccountFrame(
            agent: account.agent,
            rows: [
                AccountRow(name: Strings.accountStateLabel, value: line.state, signedIn: account.stage == .connected),
                AccountRow(name: Strings.accountFolderLabel, value: PageText.shortPath(folder)),
            ],
            said: line.hint.isEmpty ? Strings.accountKept : line.hint
        ) {
            if keys != nil, let pair = line.pair {
                PagePair(pair) { account.act() }
            }
        }
        .padding(.top, Theme.space20)
        .onChange(of: account.stage, initial: true) { _, stage in escStops(stage == .waiting) }
        .onDisappear { if account.stage == .waiting { escStops(false) } }
    }

    /// Esc stops the sign-in before it closes the settings.
    private func escStops(_ waiting: Bool) {
        guard let keys else { return }
        if waiting {
            keys.stop = { account.cancel() }
        } else {
            keys.stop = nil
        }
    }
}

/// The account of an agent on the page of an environment, which keeps it while the page is open.
struct EnvironmentAgentBlock: View {
    @ObservedObject var state: SettingsState
    @StateObject private var account: AgentConnection

    /// directory: the folder of Claude Code in the environment. The name may change while the person is
    /// in the browser, so the environment is found by it each time.
    init(state: SettingsState, agent: AgentDescription, directory: String) {
        self.state = state
        _account = StateObject(wrappedValue: AgentConnection(
            agent,
            settings: { state.environments },
            environment: { state.environments.environments.first { $0.holds(directory) } },
            connected: { environment, folder in
                state.editor.commit(
                    EnvironmentEdits.connect(state.environments, environment.name, agent.id, folder),
                    "connected an account of \(agent.id)")
            }))
    }

    var body: some View {
        AgentAccountBlock(account: account, folder: account.folder, keys: state.keys)
            .onAppear { account.look() }
            .onDisappear { account.leave() }
    }
}
