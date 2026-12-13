import Foundation

/// The two jobs the bridge does for the Office.
public enum OfficeBridgeMode: Sendable, Equatable {
    /// The MCP server with the Office tools. It runs as long as the session.
    case serve

    /// SessionStart hook: the few lines that tell the model about the Office (D-468).
    case sessionStart
}

/// The environment of a session and the other environments with an Office, for the shared norm.
public struct OfficeEnvironments: Sendable, Equatable {
    public let here: AikoEnvironment
    public let others: [AikoEnvironment]

    public init(_ here: AikoEnvironment, _ others: [AikoEnvironment]) {
        self.here = here
        self.others = others
    }
}

/// Every decision the bridge makes for the Office. The bridge itself reads stdin, the environment
/// variables and the files, calls one function here and does what comes back.
public enum OfficeBridge {
    public static let serveArgument = "--office-serve"

    public static let startArgument = "--office-start"

    /// Points the bridge at another environments file, for a manual run against a copy of an
    /// Office. Aiko never sets it, and its terminal takes every AIKO_ variable out of a session.
    public static let environmentsFileVariable = "AIKO_TRY_ENVIRONMENTS"

    /// How many cards of the deck's Today the start of a session names.
    public static let startCards = 5

    public static func modeFor(_ args: [String]) -> OfficeBridgeMode? {
        switch args.first {
        case serveArgument: return .serve
        case startArgument: return .sessionStart
        default: return nil
        }
    }

    public static func argumentFor(_ mode: OfficeBridgeMode) -> String {
        mode == .serve ? serveArgument : startArgument
    }

    /// The Claude Code folder the plugin was built for, written after the mode. The plugin is built
    /// for each environment, so the folder in its arguments is sure; whether Claude Code passes
    /// CLAUDE_CONFIG_DIR on to a server of a plugin is not. Nil for an older plugin without it.
    public static func configDirectoryFrom(_ args: [String]) -> String? {
        guard args.count >= 2, modeFor(args) != nil, !args[1].isBlankText else {
            return nil
        }

        return args[1]
    }

    /// The environment whose Claude Code folder this is, if it has an Office, and the other
    /// environments with an Office beside it (OfficeFolders.others).
    public static func locate(_ settings: EnvironmentSettings, _ configDirectory: String) -> OfficeEnvironments? {
        guard let here = settings.environments.first(where: { $0.holds(configDirectory) }), here.officeFolder != nil else {
            return nil
        }

        return OfficeEnvironments(here, OfficeFolders.others(settings, here))
    }

    /// The id Aiko's terminal gave the session, or nil outside it. Only an id of the form Aiko
    /// gives is taken, the same check as for the file of its events.
    public static func sessionId(_ variable: String?) -> String? {
        TerminalEvent.fileName(variable) == nil ? nil : variable
    }

    /// The folder a hook runs for, from the "cwd" of its input.
    public static func folderIn(_ hookInput: String?) -> String? {
        JsonNode.parse(hookInput)?["cwd"]?.stringValue
    }

    /// Why a session started, from the "source" of the input of its start hook: "startup",
    /// "resume", "clear" or "compact".
    public static func sourceIn(_ hookInput: String?) -> String? {
        JsonNode.parse(hookInput)?["source"]?.stringValue
    }

    /// What the start hook knows: its input and the variable Aiko's terminal sets for the session.
    public static func startFrom(_ environment: String, _ hookInput: String?, _ sessionVariable: String?, officeFolder: String? = nil) -> OfficeStart {
        OfficeStart(environment, folder: folderIn(hookInput), source: sourceIn(hookInput), session: sessionId(sessionVariable),
            officeFolder: officeFolder)
    }

    public static func startOutput(_ office: OfficeData, _ start: OfficeStart) -> String {
        MemoryBridge.hookOutput("SessionStart", startText(office, start))
    }

    /// The start of a session while office.json or archive.json is spoiled: the agent learns that,
    /// and not an empty Office.
    public static func spoiledStartOutput(_ file: String) -> String {
        MemoryBridge.hookOutput("SessionStart", OfficeServer.spoiledText(file))
    }

    /// What the model learns at the start of a session: the tools are there, the first question to
    /// the owner, the focus of the deck of this folder, the work of a linked session and the rules
    /// in a few lines (OfficeStartText).
    public static func startText(_ office: OfficeData, _ start: OfficeStart) -> String {
        OfficeStartText.write(office, start)
    }
}
