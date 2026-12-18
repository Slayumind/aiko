import Foundation

/// When a part of the arguments is added. new and back are the two kinds of start; the rest are
/// there when the request has them, planning and prompt only in a new conversation.
public enum ArgumentMoment: String, Sendable, Equatable {
    case new
    case back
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

/// How the detail of a tool is read from its input: the name of a file, a first line or a host.
public enum ToolDetail: String, Sendable, Equatable {
    case file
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

        return AgentDescription(
            id: id, configVariable: variable, configFolder: folder, givenConversation: conversation == "given",
            arguments: arguments, leftovers: texts(root["leftovers"]), questions: Set(texts(root["questions"])),
            tools: meanings, name: called.isEmpty ? id : called, account: account)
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
