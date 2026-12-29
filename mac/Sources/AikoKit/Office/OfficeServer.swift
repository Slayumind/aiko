import Foundation

/// What the Office server needs for one line. Book is the Office of the environment of the session
/// as the disk holds it now. Others reads the Offices of the other environments, only when a tool
/// needs them (the day plan and the shared norm). Session is the id Aiko's terminal gave the session,
/// nil outside it. Folder is where the session runs.
public struct OfficeServerInput {
    public var book: OfficeBook
    public var now: OfficeMoment
    public var version: String
    public var environment: String
    public var session: String?
    public var folder: String?
    public var others: (() -> [DayPlanOffice])?
    /// The environment of the session, when the call went to another one: its answer says where.
    public var here: String?

    public init(
        _ book: OfficeBook, _ now: OfficeMoment, _ version: String, _ environment: String,
        session: String? = nil, folder: String? = nil, others: (() -> [DayPlanOffice])? = nil
    ) {
        self.book = book
        self.now = now
        self.version = version
        self.environment = environment
        self.session = session
        self.folder = folder
        self.others = others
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
                line: McpWire.toolResult(
                    id, OfficeRoute.labelled(outcome.text, input.environment, here: input.here ?? input.environment), isError: outcome.isError),
                book: outcome.book,
                changed: outcome.changed)
        default:
            return unchanged(input, McpWire.error(id, McpWire.methodNotFound, "Method not found"))
        }
    }

    /// The environment a tool call works in (OfficeRoute.target, D-563). Any other message stays
    /// in the environment of the session.
    public static func targetOf(_ line: String, _ environments: [OfficeRouteEnvironment], here: String) -> String {
        guard let request = McpWire.parse(line), request.method == "tools/call" else {
            return here
        }

        return OfficeRoute.target(
            McpWire.text(request.params, "name"), McpWire.arguments(request.params), environments, here: here)
    }

    /// A tool call that answers from every environment (OfficeRoute.spans).
    public static func askWhere(_ line: String, _ environments: [OfficeRouteEnvironment], here: String) -> String? {
        guard let request = McpWire.parse(line), let id = request.id, request.method == "tools/call" else {
            return nil
        }
        let choices = OfficeRoute.choices(McpWire.text(request.params, "name"), McpWire.arguments(request.params), environments, here: here)
        return choices.count > 1 ? McpWire.toolResult(id, OfficeRoute.askWords(choices), isError: true) : nil
    }

    public static func spans(_ line: String) -> Bool {
        guard let request = McpWire.parse(line), request.id != nil, request.method == "tools/call" else {
            return false
        }

        return OfficeRoute.spans(McpWire.text(request.params, "name"), McpWire.arguments(request.params))
    }

    /// The answer of a call that spans: the same tool on the Office of each environment, the
    /// answers joined under their names. These tools only read, so nothing is written.
    public static func answerAcross(_ line: String, _ inputs: [OfficeServerInput]) -> String? {
        guard let request = McpWire.parse(line), let id = request.id else {
            return nil
        }

        let tool = McpWire.text(request.params, "name")
        let arguments = McpWire.arguments(request.params)
        let answers = inputs.map { input in
            let outcome = OfficeTools.call(tool, arguments, input)
            return (environment: input.environment, text: outcome.text, isError: outcome.isError)
        }
        let joined = OfficeRoute.join(answers)
        return McpWire.toolResult(id, joined.text, isError: joined.isError)
    }

    /// The environment a deck moves to, when the line is a call of office_deck_move; else nil.
    /// Such a call changes two Offices, so the bridge reads both and calls answerMove.
    public static func moveTarget(_ line: String) -> String? {
        guard let request = McpWire.parse(line), request.id != nil, request.method == "tools/call",
              McpWire.text(request.params, "name") == OfficeToolList.deckMove else {
            return nil
        }

        return McpWire.text(McpWire.arguments(request.params), "to")?.trimmedText ?? ""
    }

    /// The environment that has the deck a move names, or nil when none has it.
    public static func moveSource(_ line: String, _ environments: [OfficeRouteEnvironment]) -> String? {
        guard let request = McpWire.parse(line), request.method == "tools/call",
              let code = McpWire.text(McpWire.arguments(request.params), "deck")?.trimmedText, !code.isEmpty else {
            return nil
        }

        return environments.first { $0.decks.contains { $0.sameIgnoringCase(code) } }?.name
    }

    /// The answer of office_deck_move from the Office the deck is in to the Office of the
    /// environment named toName, and both Offices after it.
    public static func answerMove(
        _ line: String, _ from: OfficeBook, _ fromName: String, _ to: OfficeBook, _ toName: String
    ) -> (line: String?, from: OfficeBook, to: OfficeBook) {
        guard let request = McpWire.parse(line), let id = request.id else {
            return (nil, from, to)
        }

        func refused(_ text: String) -> (line: String?, from: OfficeBook, to: OfficeBook) {
            (McpWire.toolResult(id, text, isError: true), from, to)
        }

        let args = OfficeArgs(McpWire.arguments(request.params))
        let code = args.text("deck")?.trimmedText ?? ""
        if fromName.sameIgnoringCase(toName) {
            return refused("Deck \(code) is already in the environment \(toName).")
        }

        let result = OfficeDeckMove.move(from, to, code, args.actor)
        if let refusal = result.refusal {
            return refused(OfficeWords.refusal(
                refusal, what: refusal == .codeTaken ? "deck \(code) in the environment \(toName)" : "deck " + code))
        }

        guard let deck = result.to.office.findDeck(code) else {
            return refused(failedText)
        }

        var text = "Moved deck \(deck.code) · \(deck.name) from \(fromName) to \(toName). Cards: \(result.cards.count), releases: \(result.releases.count)."
        if !result.cards.isEmpty {
            let numbers = result.cards.sorted { $0.key < $1.key }.map { "\(deck.code)-\($0.key) → \(deck.code)-\($0.value)" }
            text += "\nNew card numbers: " + numbers.joined(separator: ", ") + "."
        }

        if !result.releases.isEmpty {
            let numbers = result.releases.sorted { $0.key < $1.key }.map { "#\($0.key) → #\($0.value)" }
            text += "\nNew release numbers: " + numbers.joined(separator: ", ") + "."
        }

        return (McpWire.toolResult(id, text, isError: false), result.from, result.to)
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

    /// The answer to a tool call that failed in a way nobody foresaw: the server goes on with the
    /// next call.
    public static let failedText = "Aiko could not answer this call. Nothing was changed. Try again, or tell the owner if it fails again."

    public static func failedReply(_ line: String) -> String? {
        McpWire.toolFailure(line, failedText)
    }

    /// The answer to a tool call while an Office file could not be read as an Office. The file is
    /// kept as it is, so the agent neither reads an empty Office nor writes one over it.
    public static func spoiledReply(_ line: String, _ file: String, environment: String? = nil) -> String? {
        McpWire.toolFailure(line, spoiledText(file, environment: environment))
    }

    /// The words of a spoiled file, for a tool call and for the start of a session.
    public static func spoiledText(_ file: String, environment: String? = nil) -> String {
        "Aiko could not read \(file) of \(environment.map { "the environment " + $0 } ?? "this environment"): the file is spoiled. It is kept as it is and nothing was changed. Tell the owner: he can fix the file or bring back a daily copy in the Office settings of Aiko."
    }

    /// The answer to a deck move to an environment without an Office, or with a name nobody knows.
    public static func unknownEnvironmentReply(_ line: String) -> String? {
        McpWire.toolFailure(line, "No environment with an Office has this name. Name one as office_decks lists it.")
    }

    /// The answer to a tool call whose change was written into one file and not into the other.
    public static func partlyWrittenReply(_ line: String, _ written: String, _ notWritten: String) -> String? {
        McpWire.toolFailure(
            line,
            "Aiko wrote \(written) but could not write \(notWritten). The cards that moved may be in both files now. Read the cards again before the next change.")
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
