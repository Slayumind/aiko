import Foundation

public enum ConfigVariable: Sendable, Equatable {
    /// Leave CLAUDE_CONFIG_DIR as the terminal has it: Aiko knows nothing better.
    case keep

    /// Set it to the folder of the environment.
    case set

    /// Remove it, so Claude Code uses .claude the way it does with no variable at all. Setting it
    /// to .claude by hand is not the same: Claude Code then keeps .claude.json in another place.
    case clear
}

/// What the shim does with one start of Claude Code.
public struct ShimPlan: Sendable, Equatable {
    public let environment: AikoEnvironment?
    public let variable: ConfigVariable
    public let configDirectory: String?
    public let isExplicit: Bool

    public init(_ environment: AikoEnvironment?, _ variable: ConfigVariable, _ configDirectory: String?, _ isExplicit: Bool) {
        self.environment = environment
        self.variable = variable
        self.configDirectory = configDirectory
        self.isExplicit = isExplicit
    }

    public static let passThrough = ShimPlan(nil, .keep, nil, false)

    /// What the shim changes in the environment of the Claude Code it starts.
    ///
    /// CLAUDE_CONFIG_DIR points Claude Code at the folder of this environment. AIKO_ENVIRONMENT and
    /// AIKO_LAUNCH are read back by the session start hook, which says so when a command overrode a
    /// folder binding (D-163).
    public var variableChanges: [VariableChange] {
        var changes: [VariableChange] = []

        switch variable {
        case .set:
            if let configDirectory {
                changes.append(VariableChange(ClaudeConfigFolder.variableName, configDirectory))
            }
        case .clear:
            changes.append(VariableChange(ClaudeConfigFolder.variableName, nil))
        case .keep:
            break
        }

        if let environment {
            changes.append(VariableChange(SessionReminder.environmentVariable, environment.name))
            changes.append(
                VariableChange(
                    SessionReminder.launchVariable,
                    isExplicit ? SessionReminder.launchedByCommand : "binding"))
        }

        return changes
    }
}

/// One environment variable of the process the shim starts. A nil value means the variable is
/// removed rather than set to an empty string: Claude Code reads an empty CLAUDE_CONFIG_DIR as a
/// folder it should use.
public struct VariableChange: Sendable, Equatable {
    public let name: String
    public let value: String?

    public init(_ name: String, _ value: String?) {
        self.name = name
        self.value = value
    }
}

/// Decides which environment a start of Claude Code belongs to.
///
/// The shim is one program under several names. Started as "claude", it follows the project
/// folder bindings. Started as a command such as "aiko-work", it runs that environment whatever
/// the folder says: an explicit command wins over a binding (D-159).
///
/// configured is CLAUDE_CONFIG_DIR as the start has it. A folder that belongs to no environment was
/// chosen by hand, for example by a script that tries something in an empty folder: "claude" leaves
/// it alone, or the trial would change the real account.
public enum ShimLaunch {
    public static let claudeName = "claude"

    public static func decide(
        _ platform: PlatformConventions,
        invokedAs: String,
        workingDirectory: String,
        settings: EnvironmentSettings,
        userProfile: String,
        configured: String? = nil
    ) -> ShimPlan {
        let name = PathText.fileNameWithoutExtension(invokedAs)

        if name.caseInsensitiveCompare(claudeName) == .orderedSame {
            if isChosenByHand(platform, configured, settings, userProfile) {
                return .passThrough
            }

            let bound = ProjectBinding.environmentFor(
                platform, workingDirectory: workingDirectory, settings: settings, userProfile: userProfile)
            return planFor(platform, bound, userProfile, isExplicit: false)
        }

        let chosen = settings.environments.first { $0.command.caseInsensitiveCompare(name) == .orderedSame }

        // A command left over from a renamed or removed environment. Starting Claude Code as it
        // is beats refusing to start at all.
        return chosen == nil ? .passThrough : planFor(platform, chosen, userProfile, isExplicit: true)
    }

    /// A session of Aiko has the folder of its own environment in the variable: that is no choice of
    /// the person, and a binding of the project still wins over it.
    private static func isChosenByHand(
        _ platform: PlatformConventions, _ configured: String?, _ settings: EnvironmentSettings, _ userProfile: String
    ) -> Bool {
        guard let configured = configured?.trimmingCharacters(in: .whitespacesAndNewlines), !configured.isEmpty else {
            return false
        }

        return !ClaudeConfigFolder.isDefault(platform, configured, userProfile)
            && !settings.environments.contains { one in
                one.configDirectories.contains { FolderPaths.same($0, configured) }
            }
    }

    private static func planFor(
        _ platform: PlatformConventions,
        _ environment: AikoEnvironment?,
        _ userProfile: String,
        isExplicit: Bool
    ) -> ShimPlan {
        guard let environment, let folder = environment.configDirectories.first else {
            return .passThrough
        }

        return ClaudeConfigFolder.isDefault(platform, folder, userProfile)
            ? ShimPlan(environment, .clear, nil, isExplicit)
            : ShimPlan(environment, .set, folder, isExplicit)
    }
}
