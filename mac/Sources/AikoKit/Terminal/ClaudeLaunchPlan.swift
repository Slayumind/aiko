import Foundation

/// What the terminal needs to know to start Claude Code for one session. hooksFile holds the
/// settings with the hook of the terminal (TerminalHooks); empty when it could not be written.
/// picturesFolder is where the editor keeps the pictures of this session; empty for none.
/// conversationId is the conversation to come back to when /clear replaced the first one; empty
/// for the id of the session. onDisk: the file of the conversation is there. Claude Code writes it only after the first message, so a
/// session that started and stopped before one has nothing to resume. firstPrompt is the first
/// message of a new conversation, such as "plan the day" from the Office; empty for none.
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

    public init(
        configDirectory: String, userProfile: String, environmentName: String, sessionId: String, started: Bool,
        hooksFile: String = "", onDisk: Bool = true, conversationId: String = "", picturesFolder: String = "",
        firstPrompt: String = "", planning: Bool = false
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
    }
}

/// How the terminal starts a program in a real terminal (D-349, D-360): the arguments of Claude
/// Code and what changes in the environment of the process. Claude Code chooses its own mode and
/// model, so only the id of the conversation is passed.
///
/// The twin of ClaudeLaunchPlan.cs.
public struct ClaudeLaunchPlan: Sendable, Equatable {
    public let arguments: [String]
    public let variables: [VariableChange]

    public init(arguments: [String], variables: [VariableChange]) {
        self.arguments = arguments
        self.variables = variables
    }

    /// inheritedVariables are the names in the environment of Aiko itself.
    public static func forRequest(
        _ platform: PlatformConventions, _ request: LaunchRequest, inheritedVariables: [String]
    ) -> ClaudeLaunchPlan {
        // A conversation gets its id from Aiko before the first turn, so the id is known even when
        // Claude Code never answers. After that the same id brings the conversation back, once
        // Claude Code has saved it.
        let conversation = request.conversationId.isEmpty ? request.sessionId : request.conversationId
        var arguments = [request.started && request.onDisk ? "--resume" : "--session-id", conversation]

        // The hook of the terminal tells the row what the session does, in every environment, with
        // the personality or without it.
        if !request.hooksFile.isEmpty {
            arguments += ["--settings", request.hooksFile]
        }

        // A picture pasted into the editor lies outside the project. The session may read its own
        // pictures without a question; an added folder would ask at every start (D-451).
        if !request.picturesFolder.isEmpty {
            arguments += ["--allowedTools", TerminalHooks.picturesRule(request.picturesFolder)]
        }

        // The first message goes last, as the prompt of Claude Code, after "--": --allowedTools takes
        // any number of rules, and without the end of the options the prompt would be read as one
        // more rule. A conversation that comes back has had its first message already.
        // Only a new conversation starts in the plan mode: one that comes back keeps the mode it had.
        if request.planning && arguments[0] == "--session-id" {
            arguments += ["--permission-mode", "plan"]
        }

        if !request.firstPrompt.isEmpty && arguments[0] == "--session-id" {
            arguments += ["--", request.firstPrompt]
        }

        var variables = environment(
            platform, configDirectory: request.configDirectory, userProfile: request.userProfile,
            inheritedVariables: inheritedVariables)

        // The session start hook reads these two. "terminal" keeps its reminder quiet: the session
        // was started in the folder and the environment the person chose.
        variables.append(VariableChange(SessionReminder.environmentVariable, request.environmentName))
        variables.append(VariableChange(SessionReminder.launchVariable, SessionReminder.launchedByTerminal))

        // The hook of the terminal writes to the file of this session, whatever id Claude Code uses.
        variables.append(VariableChange(TerminalEvent.sessionVariable, request.sessionId))

        return ClaudeLaunchPlan(arguments: arguments, variables: settled(variables))
    }

    /// A shell of a session (D-350): the environment of the session, so a claude typed in it runs
    /// in the same environment, without the variables of the session start hook.
    public static func forShell(
        _ platform: PlatformConventions, configDirectory: String, userProfile: String, inheritedVariables: [String]
    ) -> ClaudeLaunchPlan {
        ClaudeLaunchPlan(
            arguments: [],
            variables: settled(environment(
                platform, configDirectory: configDirectory, userProfile: userProfile,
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
        _ platform: PlatformConventions, configDirectory: String, userProfile: String, inheritedVariables: [String]
    ) -> [VariableChange] {
        var variables = inheritedVariables.filter(isLeftover).map { VariableChange($0, nil) }

        // Environment 1 runs without the variable, like a plain claude and the VS Code panel (D-156).
        if !ClaudeConfigFolder.isDefault(platform, configDirectory, userProfile) {
            variables.append(VariableChange(ClaudeConfigFolder.variableName, configDirectory))
        }

        return variables
    }

    /// What a session of Claude Code leaves for its children (seen in 2.1.312, RESEARCH). Aiko may
    /// itself be started from a session, and these would tie the new one to it. The person's own
    /// settings of Claude Code, such as CLAUDE_CODE_GIT_BASH_PATH, are not among them and stay.
    private static let sessionVariables: Set<String> = [
        "CLAUDECODE", "CLAUDE_PID", "CLAUDE_EFFORT", ClaudeConfigFolder.variableName,
        "CLAUDE_CODE_ENTRYPOINT", "CLAUDE_CODE_CHILD_SESSION", "CLAUDE_CODE_EXECPATH", "CLAUDE_CODE_SSE_PORT",
    ]

    private static let sessionPrefixes = ["CLAUDE_CODE_SESSION_", "CLAUDE_CODE_MESSAGING_", "AIKO_"]

    /// What another Claude Code or another Aiko left in the environment.
    private static func isLeftover(_ name: String) -> Bool {
        let upper = name.uppercased()
        return sessionVariables.contains(upper) || sessionPrefixes.contains { upper.hasPrefix($0) }
    }
}
