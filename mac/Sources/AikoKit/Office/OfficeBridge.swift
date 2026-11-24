import Foundation

/// The two jobs the bridge does for the Office.
public enum OfficeBridgeMode: Sendable, Equatable {
    /// The MCP server with the Office tools. It runs as long as the session.
    case serve

    /// SessionStart hook: the few lines that tell the model about the Office (D-468).
    case sessionStart
}

/// The environment of a session and the other environment with an Office, for the shared norm.
public struct OfficeEnvironments: Sendable, Equatable {
    public let here: AikoEnvironment
    public let other: AikoEnvironment?

    public init(_ here: AikoEnvironment, _ other: AikoEnvironment?) {
        self.here = here
        self.other = other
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
    /// environment with an Office beside it.
    public static func locate(_ settings: EnvironmentSettings, _ configDirectory: String) -> OfficeEnvironments? {
        guard let here = settings.environments.first(where: { $0.holds(configDirectory) }), here.officeFolder != nil else {
            return nil
        }

        return OfficeEnvironments(here, settings.environments.first { $0 != here && $0.officeFolder != nil })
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

    public static func startOutput(_ office: OfficeData, _ environment: String, _ folder: String?) -> String {
        MemoryBridge.hookOutput("SessionStart", startText(office, environment, folder))
    }

    /// What the model learns at the start of a session: the tools are there, the first question to
    /// the owner, the focus of the deck of this folder, and the rules of D-469 in a few lines.
    public static func startText(_ office: OfficeData, _ environment: String, _ folder: String?) -> String {
        let text = OfficeLines()
        text.line("Aiko Office: the environment \"\(environment)\" has an Office of decks, cards and releases. The office_* tools read and change it: office_focus, office_list, office_show, office_add, office_status, office_check, office_comment and others.")
        text.line("Before the work starts, ask the owner one short question: do we work from the Office or on something new?")
        text.line(deckLine(office, folder))
        text.line("Rules (D-469): without asking you may tick checklist items, mark cards done, add cards, edit their text, write comments, and tick a release criterion after your own check. A card is done only when its checklist is closed.")
        text.line("The goal, criteria and cards of a release, the roadmap, archive and delete change only when the owner asked for it in so many words; then pass ownerAsked: true. Only the owner ships a release. Plan the day (office_plan_day) only when he asks.")
        text.line("The Office is the plan of the work: keep plans and task lists in cards and their checklists, not in PLAN.md, TODO files or notes of your own. Read only the cards you need (office_list, then office_show).")
        text.append("Keep texts short: a title is an action up to 50 characters, a description one or two sentences and a checklist of results with a yes or no answer. The office skill says how to write goals, criteria and cards. Do not leave an unfinished card silently: write a comment where you stopped.")
        return text.text
    }

    private static func deckLine(_ office: OfficeData, _ folder: String?) -> String {
        guard let deck = OfficeRefs.deckOfFolder(office, folder) else {
            return "This folder belongs to no deck. If the owner works from the Office, ask which deck or card; office_decks lists them."
        }

        let today = OfficeDay.list(office, .today).filter { $0.deck == deck.code && $0.status != .done }
        if today.isEmpty {
            return "This folder is the deck \(deck.code) · \(deck.name). Its focus for today is empty: if the owner works from the Office, ask what to take into it."
        }

        let cards = today.prefix(startCards)
            .map { "\(OfficeRefs.of($0)) \($0.title)\($0.focus!.must ? " (must)" : "")" }
            .joined(separator: "; ")
        let more = today.count > startCards ? " and \(today.count - startCards) more" : ""
        return "This folder is the deck \(deck.code) · \(deck.name). Its focus for today: \(cards)\(more). Offer these as the work from the Office."
    }
}
