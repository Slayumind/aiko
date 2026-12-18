import AikoKit
import AppKit
import SwiftUI

/// The account of one agent beside Claude Code on the page of an environment: its state, the pair
/// that connects it and a quiet line about where the sign-in stays. What it says at each stage is
/// in AccountLine. The twin of Settings/AgentAccountBlock.cs.
struct AgentAccountBlock: View {
    @ObservedObject var state: SettingsState
    let agent: AgentDescription
    let environment: AikoEnvironment

    @StateObject private var model = AgentAccountModel()

    var body: some View {
        let line = AccountLine.of(model.stage, agent)

        return VStack(alignment: .leading, spacing: 0) {
            Control.sectionLabel(Strings.format(Strings.sectionAccountOf, agent.name)).padding(.bottom, 6)

            VStack(alignment: .leading, spacing: 8) {
                HStack(spacing: 8) {
                    SignMark(sign: model.stage == .connected ? .done : .open, inColumn: false)
                    Control.rowHint(line.state)
                }
                if !line.hint.isEmpty { Control.rowHint(line.hint) }
            }
            .padding(.horizontal, 12)
            .padding(.vertical, 10)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(Theme.blockFill)
            .overlay(Rectangle().strokeBorder(Theme.hairline, lineWidth: Theme.iconLine))

            // The folder and the pair under the frame, as under the account of Claude.
            PageLine {
                Control.rowNote(PageText.shortPath(folder)).padding(.leading, 2)
            } pairs: {
                if let pair = line.pair {
                    PagePair(pair) { act(line.action) }
                }
            }
            .padding(.top, 6)

            Control.rowHint(Strings.format(Strings.accountKept, agent.name)).padding(.top, 6)
        }
        .padding(.top, 20)
        .onAppear { model.look(agent, kept: environment.agentFolders[agent.id], keys: state.keys) }
        .onDisappear { model.leave() }
    }

    private var folder: String {
        AgentAccounts.folderFor(.macOS, agent, state.environments, environment, userProfile: Store.home)
    }

    private func act(_ action: AccountAction) {
        switch action {
        case .install:
            if let page = agent.account.flatMap({ URL(string: $0.installPage) }) { NSWorkspace.shared.open(page) }
            model.waitForProgram(agent, kept: environment.agentFolders[agent.id], keys: state.keys)
        case .signIn:
            let directory = environment.configDirectories.first ?? ""
            let folder = folder
            let state = state
            let id = agent.id
            model.signIn(agent, folder) {
                // Asked again by the folder: the name may have changed while the person was in the browser.
                guard let now = state.environments.environments.first(where: { $0.holds(directory) }) else { return }
                state.editor.commit(
                    EnvironmentEdits.connect(state.environments, now.name, id, folder), "connected an account of \(id)")
            }
        case .cancel:
            model.cancel()
        case .none:
            break
        }
    }
}

/// Where the account of one agent stands while its page is open, and the sign-in that runs.
@MainActor
final class AgentAccountModel: ObservableObject {
    @Published private(set) var stage = AccountStage.checking

    private var running: Process?
    private var install: Waiter?
    private var left = false
    private weak var keys: PageKeys?

    /// How the account stands now. A folder that was connected is asked about again: the sign-in
    /// may be gone since.
    func look(_ agent: AgentDescription, kept: String?, keys: PageKeys) {
        left = false
        self.keys = keys
        guard AgentSignIn.find(agent) != nil else { return show(.notInstalled) }
        guard let kept else { return show(.notConnected) }
        show(.checking)
        Task {
            let signedIn = await AgentSignIn.isSignedIn(agent, kept)
            show(signedIn ? .connected : .signedOut)
        }
    }

    func waitForProgram(_ agent: AgentDescription, kept: String?, keys: PageKeys) {
        guard install == nil else { return }
        install = Waiter.forAgent(agent) { [weak self] in self?.look(agent, kept: kept, keys: keys) }
    }

    /// A folder that is signed in already is connected at once, with no page in the browser.
    func signIn(_ agent: AgentDescription, _ folder: String, connected: @escaping @MainActor () -> Void) {
        show(.checking)
        Task {
            var signedIn = await AgentSignIn.isSignedIn(agent, folder)
            if !signedIn && !left {
                show(.waiting)
                signedIn = await AgentSignIn.signIn(agent, folder) { self.running = $0 }
                running = nil
            }
            if signedIn && !left { connected() }
            show(signedIn ? .connected : .notFinished)
        }
    }

    /// Only the program itself: the browser it opened belongs to the person.
    func cancel() {
        running?.terminate()
    }

    /// The page is left: a sign-in that is not finished stops with it.
    func leave() {
        if stage == .waiting { keys?.stop = nil }
        left = true
        install?.stop()
        install = nil
        cancel()
    }

    private func show(_ next: AccountStage) {
        guard !left else { return }
        stage = next
        if next == .waiting {
            keys?.stop = { [weak self] in self?.cancel() }
        } else {
            keys?.stop = nil
        }
    }
}
