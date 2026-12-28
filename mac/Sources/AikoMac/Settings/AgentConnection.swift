import AikoKit
import AppKit

/// Where the account of one agent beside Claude Code stands in one environment, and the sign-in that
/// runs. The page of an environment and the first run share it: each says which environment it is and
/// writes down the folder of a finished sign-in, and draws what AccountLine says of the stage.
///
/// The twin of Settings/AgentConnection.cs.
@MainActor
final class AgentConnection: ObservableObject {
    let agent: AgentDescription

    @Published private(set) var stage: AccountStage

    private let settings: () -> EnvironmentSettings
    private let environment: () -> AikoEnvironment?
    private let connected: (AikoEnvironment, String) -> Void

    /// The folder of the sign-in that runs now. The name of the environment may change meanwhile, and
    /// the folder made by the name with it.
    private var signing: String?
    private var running: Process?
    private var install: Waiter?
    private var installAsked = false
    private var left = false

    /// connected: the person signed in; the page keeps the folder for this environment.
    init(
        _ agent: AgentDescription,
        settings: @escaping () -> EnvironmentSettings,
        environment: @escaping () -> AikoEnvironment?,
        connected: @escaping (AikoEnvironment, String) -> Void
    ) {
        self.agent = agent
        self.settings = settings
        self.environment = environment
        self.connected = connected

        // What the file says, until the program itself is asked.
        stage = environment()?.agentFolders[agent.id] == nil ? .notConnected : .connected
    }

    /// The words and the pairs of the stage.
    var line: AccountLine { AccountLine.of(stage, agent) }

    /// Connected, or connected before and being asked about again.
    var isConnected: Bool { stage == .connected || (stage == .checking && signing == nil && kept != nil) }

    /// The folder that keeps the sign-in, or would.
    var folder: String {
        if let signing { return signing }
        guard let environment = environment() else { return "" }
        return AgentAccounts.folderFor(.macOS, agent, settings(), environment, userProfile: Store.home)
    }

    private var kept: String? { environment()?.agentFolders[agent.id] }

    /// How the account stands now. A folder that was connected is asked about again: the sign-in may
    /// be gone since. A sign-in that runs is left alone.
    func look() {
        left = false
        guard signing == nil, stage != .checking else { return }
        guard AgentSignIn.find(agent) != nil else {
            stage = .notInstalled
            waitForProgram()
            return
        }
        guard let kept else {
            stage = .notConnected
            return
        }

        stage = .checking
        Task {
            stage = await AgentSignIn.isSignedIn(agent, kept) ? .connected : .signedOut
        }
    }

    /// The account is out of sight: nothing asks the disk for its program. look starts it again.
    func stopLooking() {
        install?.stop()
        install = nil
    }

    /// What the pair of the stage does.
    func act() {
        switch line.action {
        case .install:
            if let page = agent.account.flatMap({ URL(string: $0.installPage) }) { NSWorkspace.shared.open(page) }
            installAsked = true
            waitForProgram()
        case .signIn:
            signIn()
        case .cancel:
            cancel()
        case .none:
            break
        }
    }

    /// Only the program itself: the browser it opened belongs to the person.
    func cancel() { running?.terminate() }

    /// The page is left: a sign-in that is not finished stops with it.
    func leave() {
        left = true
        stopLooking()
        cancel()
    }

    private func waitForProgram() {
        guard installAsked, !left, install == nil else { return }
        install = Waiter.forAgent(agent) { [weak self] in
            self?.install = nil
            self?.look()
        }
    }

    /// A folder that is signed in already is connected at once, with no page in the browser.
    private func signIn() {
        guard environment() != nil else { return }
        let folder = folder
        signing = folder
        stage = .checking
        Task {
            var signedIn = await AgentSignIn.isSignedIn(agent, folder)
            if !signedIn && !left {
                stage = .waiting
                signedIn = await AgentSignIn.signIn(agent, folder) { running = $0 }
                running = nil
            }

            // Asked for again: the environment may have a new name since.
            if signedIn, !left, let now = environment() { connected(now, folder) }
            signing = nil
            stage = signedIn ? .connected : .notFinished
        }
    }
}
