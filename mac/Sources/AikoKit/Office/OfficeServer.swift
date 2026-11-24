import Foundation

/// What the Office server needs for one line. Book is the Office of the environment of the session
/// as the disk holds it now. Other reads the Office of the other environment, only when a tool
/// needs it (the day plan and the shared norm). Session is the id Aiko's terminal gave the session,
/// nil outside it. Folder is where the session runs.
public struct OfficeServerInput {
    public var book: OfficeBook
    public var now: OfficeMoment
    public var version: String
    public var environment: String
    public var session: String?
    public var folder: String?
    public var other: (() -> DayPlanOffice?)?

    public init(
        _ book: OfficeBook, _ now: OfficeMoment, _ version: String, _ environment: String,
        session: String? = nil, folder: String? = nil, other: (() -> DayPlanOffice?)? = nil
    ) {
        self.book = book
        self.now = now
        self.version = version
        self.environment = environment
        self.session = session
        self.folder = folder
        self.other = other
    }

    /// The day on the clock of the session.
    public var today: DateOnly { now.day }
}

/// The line to print back, or nil for a notification, and the Office after it. Changed is true
/// when the files must be written.
public struct OfficeServerReply: Sendable, Equatable {
    public let line: String?
    public let book: OfficeBook
    public let changed: Bool

    public init(line: String?, book: OfficeBook, changed: Bool) {
        self.line = line
        self.book = book
        self.changed = changed
    }
}

/// The Office tools as an MCP server "aiko-office", one JSON-RPC message per line (D-469).
///
/// Nothing here reads stdin, a file or a clock: the bridge reads the Office under its lock, calls
/// answer and writes what comes back. Every rule lives in the Office core functions, so the agent
/// meets the same rules as the window.
public enum OfficeServer {
    public static let name = "aiko-office"

    public static let writeFailed = "Aiko could not write the Office files. Nothing was changed."

    public static func answer(_ line: String, _ input: OfficeServerInput) -> OfficeServerReply {
        guard let request = McpWire.parse(line) else {
            return unchanged(input, McpWire.parseErrorLine())
        }

        // A message without an id is a notification: the protocol forbids an answer.
        guard let id = request.id else {
            return unchanged(input, nil)
        }

        switch request.method {
        case "initialize":
            return unchanged(input, McpWire.result(id, McpWire.hello(request.params, name, input.version)))
        case "ping":
            return unchanged(input, McpWire.result(id, JsonObject()))
        case "tools/list":
            return unchanged(input, McpWire.result(id, McpWire.tools(OfficeToolList.all)))
        case "tools/call":
            let outcome = OfficeTools.call(
                McpWire.text(request.params, "name"), McpWire.arguments(request.params), input)
            return OfficeServerReply(
                line: McpWire.toolResult(id, outcome.text, isError: outcome.isError),
                book: outcome.book,
                changed: outcome.changed)
        default:
            return unchanged(input, McpWire.error(id, McpWire.methodNotFound, "Method not found"))
        }
    }

    /// Only a tool call reads the Office. The bridge answers the rest without touching the disk,
    /// so a session starts even when the Office folder is not there yet.
    public static func readsOffice(_ line: String) -> Bool {
        guard let request = McpWire.parse(line) else {
            return false
        }

        return request.id != nil && request.method == "tools/call"
    }

    /// The answer to a tool call whose change could not be written: the model must not read
    /// "done" for a change that is not in the file.
    public static func writeFailedReply(_ line: String) -> String? {
        McpWire.toolFailure(line, writeFailed)
    }

    /// The answer to a tool call in an environment Aiko does not know or without an Office folder.
    public static func noOfficeReply(_ line: String) -> String? {
        McpWire.toolFailure(
            line,
            "This session runs in a Claude Code folder that is not an Aiko environment with an Office. Open Aiko once, or start the session from Aiko.")
    }

    private static func unchanged(_ input: OfficeServerInput, _ line: String?) -> OfficeServerReply {
        OfficeServerReply(line: line, book: input.book, changed: false)
    }
}
