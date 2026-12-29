import Foundation

/// How the account of an agent other than Claude Code stands in one environment.
public enum AccountStage: String, Sendable, Equatable, CaseIterable {
    /// The program is not on this computer.
    case notInstalled
    /// The environment has no folder for this agent yet.
    case notConnected
    /// The program is being asked whether its folder is signed in.
    case checking
    /// The sign-in page is open in the browser.
    case waiting
    /// The person closed the page or cancelled.
    case notFinished
    /// The folder is there, and its sign-in is gone.
    case signedOut
    case connected
}

/// What the pair of the account line does.
public enum AccountAction: String, Sendable, Equatable {
    case none
    case install
    case signIn
    case cancel
}

/// The line of one account: its state in words, a quiet line under it and its pair. pair stands in the
/// frame of the account in the settings; named stands in the keys line of the first run, where no frame
/// around it says whose account it is.
public struct AccountLine: Sendable, Equatable {
    public let state: String
    public let hint: String
    public let action: AccountAction
    public let pair: KeyPair?
    public let named: KeyPair?

    public static func of(_ stage: AccountStage, _ agent: AgentDescription) -> AccountLine {
        func with(
            _ state: String, _ action: AccountAction, _ pair: KeyPair, _ named: String, hint: String = ""
        ) -> AccountLine {
            AccountLine(
                state: state, hint: hint, action: action, pair: pair,
                named: KeyPair(pair.key, Strings.format(named, agent.name), tone: pair.tone))
        }

        switch stage {
        case .notInstalled:
            return with(
                Strings.accountNotInstalled, .install, SettingsKeys.howToInstall, Strings.checklistInstallAgent,
                hint: Strings.format(Strings.accountNotInstalledHint, agent.name))
        case .notConnected:
            return with(
                Strings.accountNotConnected, .signIn, SettingsKeys.agentAccount(Strings.settingsKeyConnect),
                Strings.checklistConnectAgent)
        case .checking:
            return AccountLine(state: Strings.accountChecking, hint: "", action: .none, pair: nil, named: nil)
        case .waiting:
            return AccountLine(
                state: Strings.accountWaiting,
                hint: Strings.format(Strings.accountWaitingHint, agent.account?.company ?? agent.name),
                action: .cancel, pair: KeyPairs.cancel, named: KeyPairs.cancel)
        case .notFinished:
            return with(
                Strings.accountNotFinished, .signIn, SettingsKeys.agentAccount(Strings.settingsKeySignInAgain),
                Strings.checklistSignInAgentAgain)
        case .signedOut:
            return with(
                Strings.stateSignInNeeded, .signIn, SettingsKeys.agentAccount(Strings.settingsKeySignIn),
                Strings.checklistSignInAgent)
        case .connected:
            return AccountLine(state: Strings.stateConnected, hint: "", action: .none, pair: nil, named: nil)
        }
    }
}

/// The accounts of the agents beside Claude Code: where the program is and which folder keeps the
/// sign-in of an environment. Aiko never reads what is in that folder: the program itself says
/// whether it is signed in. The twin of AgentAccounts.cs.
public enum AgentAccounts {
    /// The program on PATH, or in the first of its usual places. A place that ends in * is a folder
    /// of versions, and the newest one with the program counts: the desktop app of Codex keeps each
    /// version in a folder of its own, so the path is looked up again at every start.
    public static func findProgram(
        _ platform: PlatformConventions,
        _ account: AgentAccount,
        freshPath: String,
        userProfile: String,
        localData: String,
        exists: (String) -> Bool,
        newestFirst: (String) -> [String]
    ) -> String? {
        let file = platform.executableName(account.program)
        let places = platform.directorySeparator == "\\" ? account.windowsPlaces : account.macPlaces
        let onPath = freshPath
            .split(separator: platform.pathListSeparator, omittingEmptySubsequences: true)
            .map { $0.trimmingCharacters(in: .whitespaces).trimmingCharacters(in: CharacterSet(charactersIn: "\"")) }
            .filter { !$0.isEmpty }

        var usual: [String] = []
        for written in places {
            let place = written
                .replacingOccurrences(of: "{home}", with: userProfile)
                .replacingOccurrences(of: "{local}", with: localData)
            usual += place.hasSuffix("*") ? newestFirst(String(place.dropLast(2))) : [place]
        }

        return (onPath + usual).map { platform.join($0, file) }.first(where: exists)
    }

    /// The folder of an agent in an environment: the one it has, or the one it would get. Beside
    /// .claude-work it is .codex-work. The first environment never gets the folder the agent uses
    /// by itself: that one belongs to its own app, with whatever account is there; it gets one by
    /// the name of the environment, with a number when another environment has it.
    public static func folderFor(
        _ platform: PlatformConventions,
        _ agent: AgentDescription,
        _ settings: EnvironmentSettings,
        _ environment: AikoEnvironment,
        userProfile: String
    ) -> String {
        if let kept = environment.agentFolders[agent.id] {
            return kept
        }
        if let named = beside(platform, agent, environment, userProfile) {
            return named
        }

        let taken = settings.environments
            .filter { $0.name != environment.name }
            .compactMap { $0.agentFolders[agent.id] ?? beside(platform, agent, $0, userProfile) }
        let slug = LaunchCommand.slug(environment.name)
        let stem = platform.join(userProfile, agent.configFolder + "-" + (slug.isEmpty ? "env" : slug))
        var folder = stem
        var n = 2
        while taken.contains(where: { RealClaude.sameFolder($0, folder) }) {
            folder = stem + "-" + String(n)
            n += 1
        }
        return folder
    }

    /// .codex-work for .claude-work; nil for .claude and for a folder with a name of its own.
    private static func beside(
        _ platform: PlatformConventions, _ agent: AgentDescription, _ environment: AikoEnvironment, _ userProfile: String
    ) -> String? {
        let prefix = platform.join(userProfile, ClaudeConfigFolder.defaultFolderName)
        guard var folder = environment.configDirectories.first else {
            return nil
        }
        while folder.hasSuffix("/") || folder.hasSuffix("\\") {
            folder.removeLast()
        }
        guard folder.count > prefix.count, folder.lowercased().hasPrefix(prefix.lowercased()) else {
            return nil
        }
        return platform.join(userProfile, agent.configFolder + String(folder.dropFirst(prefix.count)))
    }
}
