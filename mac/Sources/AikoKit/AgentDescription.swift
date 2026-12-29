import Foundation

/// When a part of the arguments is added. new and back are the two kinds of start; the rest are
/// there when the request has them, planning and prompt only in a new conversation. aiko is there
/// when the bridge is known: the hooks of an agent that takes them as arguments; office is there when
/// the environment has its Office, memory when it has the persona. sandbox is there when the trial of the sandbox ended well, which
/// only Windows has.
public enum ArgumentMoment: String, Sendable, Equatable {
    case new
    case back
    case sandbox
    case aiko
    case office
    case memory
    case hooks
    case pictures
    case planning
    case prompt
}

/// One part of the arguments. A name in braces, such as {conversation}, stands for a whole argument.
public struct ArgumentPart: Sendable, Equatable {
    public let when: ArgumentMoment
    public let add: [String]
}

/// How the detail of a tool is read from its input: the name of a file, the file of a patch, a first
/// line or a host.
public enum ToolDetail: String, Sendable, Equatable {
    case file
    case patch
    case line
    case host
}

/// What a tool does in the words of the row, and the fields of its input to read: the first one
/// that is there.
public struct ToolMeaning: Sendable, Equatable {
    public let does: TerminalEventKind
    public let detail: ToolDetail
    public let fields: [String]
}

/// How a person gets an account of the agent into a folder: the program, its usual places on each
/// platform, the arguments that sign in and that ask whether the folder is signed in, whose account
/// it is, and the page that says how to install the program.
public struct AgentAccount: Sendable, Equatable {
    public let program: String
    public let windowsPlaces: [String]
    public let macPlaces: [String]
    public let signIn: [String]
    public let status: [String]
    public let company: String
    public let installPage: String
}

/// The files an agent keeps of its sessions: their format (CodexJournal), the folder in the folder of
/// its account, and the providers that run on this computer. A model of this computer has no limit, and
/// its tokens cost nothing, so they are not in the spend.
public struct AgentJournal: Sendable, Equatable {
    public let format: String
    public let folder: String
    public let local: [String]
}

/// The commands that give an agent the skills of Aiko as plugins: the folder of the marketplace, then
/// one plugin of it. The same commands bring a new version.
public struct AgentPlugins: Sendable, Equatable {
    public let market: [String]
    public let add: [String]
    public let remove: [String]

    public func marketOf(_ folder: String) -> [String] {
        market.map { $0.replacingOccurrences(of: "{market}", with: folder) }
    }

    public func addOf(_ plugin: String) -> [String] { Self.named(add, plugin) }

    public func removeOf(_ plugin: String) -> [String] { Self.named(remove, plugin) }

    private static func named(_ command: [String], _ plugin: String) -> [String] {
        command.map { $0.replacingOccurrences(of: "{plugin}", with: plugin) }
    }
}

/// Everything Aiko knows of one agent program: which variable points at its folder, who gives a
/// conversation its id, its arguments in order, what its sessions leave in the environment and
/// what its tools do. It is data, a file in AgentDescriptions, a copy of the one Windows builds in:
/// a new agent is a new file, not a new branch in the code.
///
/// The twin of AgentDescription.cs.
public struct AgentDescription: Sendable, Equatable {
    public let id: String
    public let configVariable: String
    public let configFolder: String
    public let givenConversation: Bool
    public let arguments: [ArgumentPart]
    public let leftovers: [String]
    public let questions: Set<String>
    public let tools: [String: ToolMeaning]

    /// What people call it.
    public let name: String

    /// Nil for Claude Code, whose account is read and opened in its own way (ClaudeInstall).
    public let account: AgentAccount?

    /// Its program in a sentence, «Claude Code did not start»; the name when nothing else is given.
    public let program: String

    /// Where the agent keeps a conversation in its folder, with * for a folder or a part of a name
    /// Aiko does not know, and {conversation} for the id.
    public let saved: String

    /// Where the limits and the tokens of its sessions are read; nil for Claude Code, which reports them
    /// itself.
    public let journal: AgentJournal?

    /// Whether the title of its terminal names the conversation, as Claude Code's does. Otherwise
    /// only the turning sign at its start means something: a turn goes on.
    public let namesTitle: Bool

    /// How the title begins while the agent waits for the person, in every form it blinks in. It also
    /// tells of a question, for which Codex runs no hook. Empty for an agent whose title says nothing.
    public let titleAsks: [String]

    /// Whether the person has to review the hooks of Aiko inside the agent before they run.
    public let reviewsHooks: Bool

    /// The arguments that start the server of the agent, which says whether the hooks are reviewed
    /// (HooksReview). Empty for an agent with no such server.
    public let hooksServer: [String]

    /// Whether its tool Bash runs the shell of the system: PowerShell on Windows.
    public let systemShell: Bool

    /// The keys of the window this agent needs itself, by their names in the input map: Codex opens
    /// its warnings with F2. In its terminal they go to it.
    public let ownKeys: Set<String>

    /// Nil for an agent that gets the plugins in another way, as Claude Code does (PluginSync).
    public let plugins: AgentPlugins?

    /// The conversation to come back to. An agent that takes the id from Aiko has the id of the
    /// session until it moves on; one that names its conversations has none until it tells it.
    public func conversationOf(_ sessionId: String, _ conversation: String) -> String {
        if !conversation.isEmpty {
            return conversation
        }
        return givenConversation ? sessionId : ""
    }

    /// Whether a variable is what a session of this agent left for its children. A name that ends
    /// in * is a prefix.
    public func leaves(_ variable: String) -> Bool {
        let upper = variable.uppercased()
        return upper == configVariable.uppercased()
            || leftovers.contains { name in
                name.hasSuffix("*") ? upper.hasPrefix(name.dropLast().uppercased()) : upper == name.uppercased()
            }
    }

    /// Nil for a text that is not a whole description: half of one would start an agent wrongly.
    public static func parse(_ json: String?) -> AgentDescription? {
        guard let root = JsonNode.parse(json), root.isObject,
              let id = root["id"]?.stringValue, !id.isEmpty,
              let config = root["config"],
              let variable = config["variable"]?.stringValue, !variable.isEmpty,
              let folder = config["folder"]?.stringValue, !folder.isEmpty,
              let conversation = root["conversation"]?.stringValue, ["given", "own"].contains(conversation),
              let parts = root["arguments"]?.arrayValue,
              let tools = root["tools"]?.objectValue
        else {
            return nil
        }

        let arguments = parts.compactMap(partIn)
        var meanings: [String: ToolMeaning] = [:]
        for tool in tools.members {
            meanings[tool.key] = meaningIn(tool.value)
        }

        guard arguments.count == parts.count, meanings.count == tools.count else {
            return nil
        }

        let account = root["account"].flatMap(accountIn)
        if root["account"] != nil && account == nil {
            return nil
        }
        let called = root["name"]?.stringValue ?? ""
        let plugins = root["plugins"].flatMap { $0.isObject ? $0 : nil }

        return AgentDescription(
            id: id, configVariable: variable, configFolder: folder, givenConversation: conversation == "given",
            arguments: arguments, leftovers: texts(root["leftovers"]), questions: Set(texts(root["questions"])),
            tools: meanings, name: called.isEmpty ? id : called, account: account,
            program: root["program"]?.stringValue ?? root["name"]?.stringValue ?? id,
            saved: root["saved"]?.stringValue ?? "",
            journal: root["journal"].flatMap { $0.isObject ? $0 : nil }.map {
                AgentJournal(
                    format: $0["format"]?.stringValue ?? "", folder: $0["folder"]?.stringValue ?? "", local: texts($0["local"]))
            },
            namesTitle: root["title"]?.stringValue == "named",
            titleAsks: texts(root["titleAsks"]),
            reviewsHooks: root["hooks"]?.stringValue == "reviewed",
            hooksServer: texts(root["hooksServer"]),
            systemShell: root["shell"]?.stringValue == "system",
            ownKeys: Set(texts(root["keys"])),
            plugins: plugins.map {
                AgentPlugins(market: texts($0["market"]), add: texts($0["add"]), remove: texts($0["remove"]))
            })
    }

    private static func accountIn(_ node: JsonNode) -> AgentAccount? {
        let signIn = texts(node["signIn"])
        let status = texts(node["status"])
        guard let program = node["program"]?.stringValue, !program.isEmpty, !signIn.isEmpty, !status.isEmpty,
              let company = node["company"]?.stringValue, !company.isEmpty,
              let install = node["install"]?.stringValue, !install.isEmpty
        else {
            return nil
        }
        return AgentAccount(
            program: program, windowsPlaces: texts(node["windows"]), macPlaces: texts(node["macos"]),
            signIn: signIn, status: status, company: company, installPage: install)
    }

    private static func partIn(_ node: JsonNode) -> ArgumentPart? {
        guard let when = node["when"]?.stringValue.flatMap(ArgumentMoment.init(rawValue:)) else {
            return nil
        }
        return ArgumentPart(when: when, add: texts(node["add"]))
    }

    /// ["running", "line", "command"]: what it does, how the detail is read, the fields to read.
    private static func meaningIn(_ node: JsonNode) -> ToolMeaning? {
        let words = texts(node)
        guard words.count >= 2, let does = TerminalEventKind(rawValue: words[0]), let detail = ToolDetail(rawValue: words[1]) else {
            return nil
        }
        return ToolMeaning(does: does, detail: detail, fields: Array(words.dropFirst(2)))
    }

    private static func texts(_ node: JsonNode?) -> [String] {
        (node?.arrayValue ?? []).compactMap(\.stringValue)
    }
}
