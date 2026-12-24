import Foundation

/// What the terminal needs to know to start an agent for one session. hooksFile holds the
/// settings with the hook of the terminal (TerminalHooks); empty when it could not be written.
/// picturesFolder is where the editor keeps the pictures of this session; empty for none.
/// conversationId is the conversation to come back to when /clear replaced the first one; empty
/// for the id of the session. onDisk: the file of the conversation is there. Claude Code writes it only after the first message, so a
/// session that started and stopped before one has nothing to resume. firstPrompt is the first
/// message of a new conversation, such as "plan the day" from the Office; empty for none.
/// bridgePath is the program the hooks run; empty when it was not found. account is the folder of
/// Claude Code of the environment, by which the bridge knows the environment for every agent. office:
/// the environment has its Office. sandbox is only for the cases of Windows.
public struct LaunchRequest: Sendable, Equatable {
    public let configDirectory: String
    public let userProfile: String
    public let environmentName: String
    public let sessionId: String
    public let started: Bool
    public let hooksFile: String
    public let onDisk: Bool
    public let conversationId: String
    public let picturesFolder: String
    public let firstPrompt: String
    /// A new conversation starts in the plan mode of Claude Code, as a session of a card or a
    /// release opened from the Office does.
    public let planning: Bool
    public let bridgePath: String
    public let account: String
    public let office: Bool
    public let sandbox: Bool
    /// The environment has Aiko on, and with her the memory.
    public let persona: Bool

    public init(
        configDirectory: String, userProfile: String, environmentName: String, sessionId: String, started: Bool,
        hooksFile: String = "", onDisk: Bool = true, conversationId: String = "", picturesFolder: String = "",
        firstPrompt: String = "", planning: Bool = false, bridgePath: String = "", account: String = "",
        office: Bool = false, sandbox: Bool = false, persona: Bool = false
    ) {
        self.configDirectory = configDirectory
        self.userProfile = userProfile
        self.environmentName = environmentName
        self.sessionId = sessionId
        self.started = started
        self.hooksFile = hooksFile
        self.onDisk = onDisk
        self.conversationId = conversationId
        self.picturesFolder = picturesFolder
        self.firstPrompt = firstPrompt
        self.planning = planning
        self.bridgePath = bridgePath
        self.account = account
        self.office = office
        self.sandbox = sandbox
        self.persona = persona
    }
}

/// How the terminal starts a program in a real terminal (D-349, D-360): the arguments of an agent
/// and what changes in the environment of the process. The agent chooses its own mode and model, so
/// little more than the conversation is passed. How the arguments are called is in the description
/// of the agent.
///
/// The twin of AgentLaunchPlan.cs.
public struct AgentLaunchPlan: Sendable, Equatable {
    /// Every variable of Aiko begins with this.
    private static let aikoPrefix = "AIKO_"

    public let arguments: [String]
    public let variables: [VariableChange]

    public init(arguments: [String], variables: [VariableChange]) {
        self.arguments = arguments
        self.variables = variables
    }

    /// inheritedVariables are the names in the environment of Aiko itself.
    public static func forRequest(
        _ platform: PlatformConventions, _ agent: AgentDescription, _ request: LaunchRequest, inheritedVariables: [String]
    ) -> AgentLaunchPlan {
        var variables = environment(
            platform, agent, configDirectory: request.configDirectory, userProfile: request.userProfile,
            inheritedVariables: inheritedVariables)

        // The session start hook reads these two. "terminal" keeps its reminder quiet: the session
        // was started in the folder and the environment the person chose.
        variables.append(VariableChange(SessionReminder.environmentVariable, request.environmentName))
        variables.append(VariableChange(SessionReminder.launchVariable, SessionReminder.launchedByTerminal))

        // The hook of the terminal writes to the file of this session, whatever id the agent uses.
        variables.append(VariableChange(TerminalEvent.sessionVariable, request.sessionId))

        return AgentLaunchPlan(arguments: argumentsOf(platform, agent, request), variables: settled(variables))
    }

    /// The parts of the description that hold for this start, in its order.
    private static func argumentsOf(
        _ platform: PlatformConventions, _ agent: AgentDescription, _ request: LaunchRequest, only: ArgumentMoment? = nil
    ) -> [String] {
        // Claude Code gets the id from Aiko before the first turn, so it is known even when the
        // agent never answers. After that the same id brings the conversation back, once it is saved.
        let conversation = agent.conversationOf(request.sessionId, request.conversationId)
        let back = request.started && request.onDisk && !conversation.isEmpty

        func holds(_ when: ArgumentMoment) -> Bool {
            switch when {
            case .new:
                return !back
            case .back:
                return back
            case .sandbox:
                return request.sandbox
            case .aiko:
                return !request.bridgePath.isEmpty
            case .office:
                return !request.bridgePath.isEmpty && request.office
            case .memory:
                return !request.bridgePath.isEmpty && request.persona
            case .hooks:
                // The hook of the terminal tells the row what the session does, in every
                // environment, with the personality or without it.
                return !request.hooksFile.isEmpty
            case .pictures:
                // A picture pasted into the editor lies outside the project. The session may read
                // its own pictures without a question; an added folder would ask at every start (D-451).
                return !request.picturesFolder.isEmpty
            case .planning:
                // Only a new conversation starts in the plan mode: one that comes back keeps the
                // mode it had, and it has had its first message already.
                return !back && request.planning
            case .prompt:
                return !back && !request.firstPrompt.isEmpty
            }
        }

        // A path inside the text of a setting; in the text of a command it may need quotes.
        func told(_ argument: String) -> String {
            argument
                .replacingOccurrences(of: "{bridge}", with: program(platform, request.bridgePath))
                .replacingOccurrences(of: "{account}", with: quoted(platform, request.account))
                .replacingOccurrences(of: "{bridgePath}", with: request.bridgePath)
                .replacingOccurrences(of: "{accountPath}", with: request.account)
        }

        // Only a whole argument is replaced, so a message of the person is never read as a name.
        func filled(_ argument: String) -> String {
            switch argument {
            case "{conversation}":
                return conversation
            case "{hooks}":
                return request.hooksFile
            case "{picturesRule}":
                return TerminalHooks.picturesRule(request.picturesFolder)
            case "{prompt}":
                return request.firstPrompt
            default:
                return argument
            }
        }

        return agent.arguments.filter { holds($0.when) && (only == nil || $0.when == only) }.flatMap { part in
            part.add.map { [.aiko, .office, .memory].contains(part.when) ? told($0) : filled($0) }
        }
    }

    /// A program in the text of a command. On Windows Codex runs it in PowerShell, where a path in
    /// quotes is only a text until & calls it: without & no hook ran, the guard too, when a folder had
    /// a space.
    private static func program(_ platform: PlatformConventions, _ path: String) -> String {
        let word = quoted(platform, path)
        return word == path || platform != .windows ? word : "& " + word
    }

    /// A path in the text of a command for the shell of the platform. A plain path keeps its text:
    /// another text asks the person to review the hooks again.
    private static func quoted(_ platform: PlatformConventions, _ path: String) -> String {
        if path.allSatisfy({ $0.isLetter || $0.isNumber || "\\/:._-~".contains($0) }) { return path }
        let sign: Character = platform == .windows ? "`" : "\\"
        let special = platform == .windows ? "`$" : "\\`$\""
        return "\"" + path.reduce(into: "") { text, c in text += special.contains(c) ? "\(sign)\(c)" : "\(c)" } + "\""
    }

    /// What the person reviews when the agent asks about the hooks of Aiko: the same text is the same
    /// review. Empty for an agent that asks nothing, and without the bridge.
    public static func hooksText(
        _ platform: PlatformConventions, _ agent: AgentDescription, _ request: LaunchRequest
    ) -> String {
        hooksArguments(platform, agent, request).joined(separator: "\n")
    }

    /// The arguments that bring the hooks alone, to ask the agent about them.
    public static func hooksArguments(
        _ platform: PlatformConventions, _ agent: AgentDescription, _ request: LaunchRequest
    ) -> [String] {
        agent.reviewsHooks && !request.bridgePath.isEmpty ? argumentsOf(platform, agent, request, only: .aiko) : []
    }

    /// A shell of a session (D-350): the environment of the session, so a claude typed in it runs
    /// in the same environment, without the variables of the session start hook.
    public static func forShell(
        _ platform: PlatformConventions, configDirectory: String, userProfile: String, inheritedVariables: [String]
    ) -> AgentLaunchPlan {
        AgentLaunchPlan(
            arguments: [],
            variables: settled(environment(
                platform, AgentCatalog.claude, configDirectory: configDirectory, userProfile: userProfile,
                inheritedVariables: inheritedVariables)))
    }

    /// One change per name: a leftover that the plan sets again is not removed first, so the list
    /// can go straight into a dictionary of the environment (names do not care for case on Windows).
    private static func settled(_ variables: [VariableChange]) -> [VariableChange] {
        variables.enumerated().filter { at, change in
            !variables[(at + 1)...].contains { $0.name.lowercased() == change.name.lowercased() }
        }.map(\.element)
    }

    private static func environment(
        _ platform: PlatformConventions, _ agent: AgentDescription, configDirectory: String, userProfile: String,
        inheritedVariables: [String]
    ) -> [VariableChange] {
        // Aiko may itself be started from a session of any agent, and what that session left would
        // tie the new one to it. The person's own settings, such as CLAUDE_CODE_GIT_BASH_PATH, are
        // not in the descriptions and stay.
        var variables = inheritedVariables.filter { name in
            name.uppercased().hasPrefix(aikoPrefix) || agent.leaves(name) || AgentCatalog.all.contains { $0.leaves(name) }
        }.map { VariableChange($0, nil) }

        // Environment 1 runs without the variable, like a plain claude and the VS Code panel (D-156).
        if !ClaudeConfigFolder.isDefault(platform, configDirectory, userProfile, name: agent.configFolder) {
            variables.append(VariableChange(agent.configVariable, configDirectory))
        }

        return variables
    }
}
