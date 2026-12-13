import Foundation

/// One property of the input schema of a tool.
public struct McpProperty: Sendable, Equatable {
    public var name: String
    public var type: String
    public var description: String
    public var enumValues: [String]?
    public var itemType: String?
    public var maxItems: Int?

    public init(
        _ name: String, _ type: String, _ description: String,
        enumValues: [String]? = nil, itemType: String? = nil, maxItems: Int? = nil
    ) {
        self.name = name
        self.type = type
        self.description = description
        self.enumValues = enumValues
        self.itemType = itemType
        self.maxItems = maxItems
    }

    /// The same property with other words, like `property with { Description = … }`.
    public func describing(_ description: String) -> McpProperty {
        var copy = self
        copy.description = description
        return copy
    }
}

/// A tool as tools/list shows it. alwaysLoad keeps Claude Code from deferring it: a deferred tool
/// costs the model a search before the first call.
public struct McpTool: Sendable, Equatable {
    public let name: String
    public let description: String
    public let properties: [McpProperty]
    public let required: [String]
    public let alwaysLoad: Bool
    /// The tool only reads: Claude Code runs it in plan mode by the rule that allows it (D-544).
    public let readOnly: Bool

    public init(
        _ name: String, _ description: String, _ properties: [McpProperty], _ required: [String],
        alwaysLoad: Bool = false, readOnly: Bool = false
    ) {
        self.name = name
        self.description = description
        self.properties = properties
        self.required = required
        self.alwaysLoad = alwaysLoad
        self.readOnly = readOnly
    }

    /// The same tool, marked as one that only reads.
    public func onlyReading() -> McpTool {
        McpTool(name, description, properties, required, alwaysLoad: alwaysLoad, readOnly: true)
    }
}

/// The JSON-RPC lines of an MCP server over stdio, one message per line. The memory server and
/// the Office server both write their answers here, so the shapes Claude Code reads are the same.
public enum McpWire {
    /// The protocol we answer with when the client names none.
    public static let defaultProtocol = "2025-06-18"

    public static let parseError = -32700
    public static let methodNotFound = -32601

    /// A parsed request: the id as the client wrote it, the method and the params. Id is nil for a
    /// notification, which gets no answer.
    public struct Request: Sendable {
        public let id: String?
        public let method: String?
        public let params: JsonObject?
    }

    /// Nil when the line is not a JSON object: the caller answers with parseErrorLine.
    public static func parse(_ line: String) -> Request? {
        guard let root = JsonNode.parse(line)?.objectValue else {
            return nil
        }

        return Request(id: idIn(line, root), method: root["method"]?.stringValue, params: root["params"]?.objectValue)
    }

    public static func parseErrorLine() -> String {
        error("null", parseError, "Parse error")
    }

    /// The arguments of a tools/call, or nil when there are none.
    public static func arguments(_ params: JsonObject?) -> JsonObject? {
        params?["arguments"]?.objectValue
    }

    public static func hello(_ params: JsonObject?, _ name: String, _ version: String) -> JsonObject {
        JsonObject([
            ("protocolVersion", .string(params?["protocolVersion"]?.stringValue ?? defaultProtocol)),
            ("capabilities", .object(JsonObject([("tools", .object(JsonObject()))]))),
            ("serverInfo", .object(JsonObject([("name", .string(name)), ("version", .string(version))]))),
        ])
    }

    public static func tools(_ tools: [McpTool]) -> JsonObject {
        JsonObject([("tools", .array(tools.map(tool)))])
    }

    public static func toolText(_ text: String, isError: Bool) -> JsonObject {
        JsonObject([
            ("content", .array([.object(JsonObject([("type", .string("text")), ("text", .string(text))]))])),
            ("isError", .bool(isError)),
        ])
    }

    public static func toolResult(_ id: String, _ text: String, isError: Bool) -> String {
        result(id, toolText(text, isError: isError))
    }

    /// A tool result that says the call failed, for the request in this line. Nil when the line
    /// is not a request, so there is nobody to answer.
    public static func toolFailure(_ line: String, _ text: String) -> String? {
        guard let id = parse(line)?.id else {
            return nil
        }

        return toolResult(id, text, isError: true)
    }

    public static func result(_ id: String, _ body: JsonObject) -> String {
        message(id, "result", body)
    }

    public static func error(_ id: String, _ code: Int, _ text: String) -> String {
        message(id, "error", JsonObject([("code", .number(String(code))), ("message", .string(text))]))
    }

    public static func text(_ object: JsonObject?, _ name: String) -> String? {
        object?[name]?.stringValue
    }

    public static func flag(_ object: JsonObject?, _ name: String) -> Bool? {
        object?[name]?.boolValue
    }

    public static func strings(_ object: JsonObject?, _ name: String) -> [String]? {
        object?[name]?.arrayValue.map { $0.compactMap(\.stringValue) }
    }

    /// The id as it was written: a number stays a number, a string stays a string, and both keep
    /// the exact text the client sent.
    private static func idIn(_ line: String, _ request: JsonObject) -> String? {
        guard request.contains("id") else {
            return nil
        }

        return JsonRawText.members(line)?.last { $0.key == "id" }?.value ?? "null"
    }

    private static func tool(_ tool: McpTool) -> JsonNode {
        var members: [(String, JsonNode)] = [
            ("name", .string(tool.name)),
            ("description", .string(tool.description)),
            ("inputSchema", .object(JsonObject([
                ("type", .string("object")),
                ("properties", .object(JsonObject(tool.properties.map(property)))),
                ("required", .array(tool.required.map(JsonNode.string))),
            ]))),
        ]
        // Claude Code runs a tool in plan mode only when it says it only reads (D-544).
        if tool.readOnly {
            members.append(("annotations", .object(JsonObject([("readOnlyHint", .bool(true))]))))
        }
        if tool.alwaysLoad {
            members.append(("_meta", .object(JsonObject([("anthropic/alwaysLoad", .bool(true))]))))
        }

        return .object(JsonObject(members))
    }

    private static func property(_ property: McpProperty) -> (String, JsonNode) {
        var members: [(String, JsonNode)] = [("type", .string(property.type)), ("description", .string(property.description))]
        if let values = property.enumValues {
            members.append(("enum", .array(values.map(JsonNode.string))))
        }

        if let itemType = property.itemType {
            members.append(("items", .object(JsonObject([("type", .string(itemType))]))))
        }

        if let maxItems = property.maxItems {
            members.append(("maxItems", .number(String(maxItems))))
        }

        return (property.name, .object(JsonObject(members)))
    }

    /// One line per message, and Cyrillic stays readable in the replies the model reads. The id
    /// is put in as text, because a JsonNode would write it again its own way.
    private static func message(_ id: String, _ name: String, _ body: JsonObject) -> String {
        "{\"jsonrpc\":\"2.0\",\"id\":\(id),\"\(name)\":" + JsonNode.object(body).toJsonString(escaping: .relaxed) + "}"
    }
}
