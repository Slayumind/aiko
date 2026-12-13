import Foundation

/// What the memory server does with one line: the line to print back, or nil when the message
/// needs no answer, and the memory after it. `changed` is true when the file must be written.
public struct MemoryServerReply: Sendable, Equatable {
    public let line: String?
    public let memory: MemoryFile
    public let changed: Bool

    public init(line: String?, memory: MemoryFile, changed: Bool) {
        self.line = line
        self.memory = memory
        self.changed = changed
    }
}

/// The memory tools as an MCP server, one JSON-RPC message per line.
///
/// Nothing here reads stdin, a file or a clock. The bridge reads a line, reads the memory file,
/// calls `answer`, writes the file when it changed and prints the line. So every rule of the
/// protocol can be tested as "this line in, that line out". The lines themselves are McpWire's.
public enum MemoryServer {
    public static let name = "aiko-memory"

    public static let rememberTool = "remember"

    public static let forgetTool = "forget"

    /// The protocol we answer with when the client names none.
    public static let defaultProtocol = McpWire.defaultProtocol

    public static func answer(
        _ line: String, _ memory: MemoryFile, _ today: DateOnly, _ version: String
    ) -> MemoryServerReply {
        guard let request = McpWire.parse(line) else {
            return unchanged(memory, McpWire.parseErrorLine())
        }

        // A message without an id is a notification: the protocol forbids an answer.
        guard let id = request.id else {
            return unchanged(memory, nil)
        }

        switch request.method {
        case "initialize":
            return unchanged(memory, McpWire.result(id, McpWire.hello(request.params, name, version)))
        case "ping":
            return unchanged(memory, McpWire.result(id, JsonObject()))
        case "tools/list":
            return unchanged(memory, McpWire.result(id, McpWire.tools(tools)))
        case "tools/call":
            return call(id, request.params, memory, today)
        default:
            return unchanged(memory, McpWire.error(id, McpWire.methodNotFound, "Method not found"))
        }
    }

    /// A tool result that says the call failed, for the request in this line. Nil when the line
    /// is not a request, so there is nobody to answer.
    public static func toolFailure(_ line: String, _ text: String) -> String? {
        McpWire.toolFailure(line, text)
    }

    private static func call(
        _ id: String, _ parameters: JsonObject?, _ memory: MemoryFile, _ today: DateOnly
    ) -> MemoryServerReply {
        let arguments = McpWire.arguments(parameters)
        let tool = McpWire.text(parameters, "name")

        let edit: MemoryEdit
        switch tool {
        case rememberTool:
            edit = MemoryEdits.remember(memory, requestFrom(arguments), today)
        case forgetTool:
            edit = MemoryEdits.forget(memory, McpWire.text(arguments, "id"))
        default:
            return unchanged(memory, McpWire.toolResult(id, "Unknown tool \(tool ?? "").", isError: true))
        }

        return MemoryServerReply(
            line: McpWire.toolResult(id, edit.reply, isError: false), memory: edit.memory, changed: edit.changed)
    }

    /// An argument of the wrong type is read as missing: the model gets an answer about the fact
    /// and not about JSON.
    private static func requestFrom(_ arguments: JsonObject?) -> MemoryRequest {
        MemoryRequest(
            id: McpWire.text(arguments, "id"),
            category: McpWire.text(arguments, "category"),
            text: McpWire.text(arguments, "fact"),
            meaning: McpWire.text(arguments, "meaning"),
            pin: McpWire.flag(arguments, "pin"),
            keys: McpWire.strings(arguments, "keys"),
            source: McpWire.text(arguments, "source"))
    }

    // Both always load. Without it Claude Code defers a tool, and the model must search for it
    // before the first call. A memory that costs a search is a memory the model skips.
    private static let tools = [
        McpTool(
            rememberTool,
            "Save a new fact about the user to Aiko memory, or say by its id that a fact was useful today.",
            [
                McpProperty("category", "string", categoryHelp, enumValues: MemoryRules.categories.map(MemoryRules.nameOf)),
                McpProperty("fact", "string", factHelp),
                McpProperty("meaning", "string", "Short note in English: what this changes in your answers."),
                McpProperty("id", "string", "Id of an existing fact (F12) that changed your answer, or to reword it."),
                McpProperty(
                    "source", "string", sourceHelp, enumValues: [MemoryEdits.rule, MemoryEdits.said, MemoryEdits.inferred]),
                McpProperty("pin", "boolean", "Pinned facts are never forgotten."),
                McpProperty("keys", "array", keysHelp, itemType: "string", maxItems: MemoryRules.maxKeys),
            ],
            ["category"],
            alwaysLoad: true),
        McpTool(
            forgetTool,
            "Remove a fact from Aiko memory by id.",
            [McpProperty("id", "string", "Id of the fact to forget.")],
            ["id"],
            alwaysLoad: true),
    ]

    private static func unchanged(_ memory: MemoryFile, _ line: String?) -> MemoryServerReply {
        MemoryServerReply(line: line, memory: memory, changed: false)
    }

    private static let categoryHelp =
        "you: who the user is, what they know and learn (\"learns Swift\"); "
        + "work: how they like to work with you (\"short answer first\"); "
        + "projects: what they work on, one line each (\"makes the Aiko tray app\"); "
        + "interests: taste and hobbies (\"loves the Souls series\")"

    private static let factHelp =
        "The fact in English, one short line. Quote the user's own words as they said them. "
        + "The fact, its meaning and keys together are at most 200 characters. Leave out when only refreshing."

    private static let sourceHelp =
        "Where a new fact comes from. rule: the user said it as a rule or asked to remember it, it goes into "
        + "long-term memory at once; said: their other words; inferred: your own conclusion."

    private static let keysHelp =
        "1-3 names or terms the user would say when this comes up again, in the user's own language "
        + "and spelling (\"Swift\", \"Ember\", \"C#\"). Not common words. A mention of a key refreshes "
        + "the fact by itself. Pinned facts and work habits take no keys."
}
