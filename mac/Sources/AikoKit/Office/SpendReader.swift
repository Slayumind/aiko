import Foundation

/// One piece of a file of Claude Code read from where the last reading stopped: its whole new lines
/// as text, how many bytes they took, the place it stopped before, and the subagent type when it is
/// the journal of a subagent.
public struct SpendChunk: Sendable {
    public let text: String
    public let bytes: Int64
    public let from: SpendPlace
    public let agent: String?

    public init(_ text: String, bytes: Int64, from: SpendPlace, agent: String? = nil) {
        self.text = text
        self.bytes = bytes
        self.from = from
        self.agent = agent
    }
}

/// What the reading of a chunk gave: the counters and the place to start the next time.
public struct SpendRead: Sendable, Equatable {
    public let counts: [SpendCount]
    public let next: SpendPlace
}

/// The tokens of the answers in the journals of Claude Code (D-556). From each line it keeps only
/// the usage of an answer, its model, folder, session, skill and moment; a line it does not know,
/// or the text of a conversation, it leaves. One answer is written as several lines with the same
/// id: it counts once. The deck comes from the folder and the release from the link of the session
/// in the Office at the moment of the answer. Rows: spec/cases/spend-journal. The twin of
/// SpendReader.cs.
public enum SpendReader {
    /// The provider of the logs this reader reads.
    public static let claude = "claude"

    /// Reads the whole lines of a chunk.
    public static func read(_ chunk: SpendChunk, _ environment: String, _ office: OfficeData) -> SpendRead {
        var counts: [SpendCount] = []
        var last = chunk.from.lastMessage
        for line in chunk.text.split(separator: "\n") {
            guard let answer = answer(line), answer.id != last else {
                continue
            }

            last = answer.id
            let day = SpendJournal.dayOf(answer.at)
            if day < SpendJournal.start {
                continue
            }

            let (deck, release) = place(office, answer)
            var count = answer.count
            count.day = day.text
            count.environment = environment
            count.deck = deck
            count.release = release
            count.agent = chunk.agent
            counts.append(count)
        }

        return SpendRead(
            counts: SpendJournal.merge([], counts),
            next: SpendPlace(offset: chunk.from.offset + chunk.bytes, lastMessage: last))
    }

    /// The tokens of the answers in a file of Codex (CodexJournal). The folder, the conversation and the
    /// provider stand in the head of the file, so the place keeps them for the next reading. sessionOf
    /// gives the session of Aiko by the conversation of Codex, for the release it works on.
    public static func readCodex(
        _ chunk: SpendChunk, _ environment: String, _ office: OfficeData, _ agent: AgentDescription,
        sessionOf: (String) -> String?
    ) -> SpendRead {
        var counts: [SpendCount] = []
        var next = chunk.from
        for line in chunk.text.split(separator: "\n") {
            if line.contains("\"session_meta\""), let head = CodexJournal.record(line, "session_meta") {
                next.folder = head.payload["cwd"]?.stringValue
                next.session = head.payload["session_id"]?.stringValue
                next.local = agent.journal?.local.contains(head.payload["model_provider"]?.stringValue ?? "") == true
            } else if line.contains("\"turn_context\""), let turn = CodexJournal.record(line, "turn_context") {
                next.model = turn.payload["model"]?.stringValue ?? next.model
            } else if line.contains("\"token_usage_record\""), let found = CodexJournal.record(line, "token_usage_record"),
                      let usage = found.payload["usage"], usage.isObject,
                      let id = text(found.payload["response_id"]), id != next.lastMessage {
                next.lastMessage = id
                let day = SpendJournal.dayOf(found.at)
                if next.local || day < SpendJournal.start {
                    continue
                }

                let read = usage["cached_input_tokens"]?.int64Value ?? 0
                let write = usage["cache_write_input_tokens"]?.int64Value ?? 0
                var count = SpendCount(
                    day: day.text, environment: environment, folder: next.folder,
                    model: text(found.payload["model"]) ?? next.model ?? "", provider: agent.id,
                    // Codex counts what came from the cache as input too.
                    input: max(0, (usage["input_tokens"]?.int64Value ?? 0) - read - write),
                    cacheWrite: write, cacheRead: read, output: usage["output_tokens"]?.int64Value ?? 0)
                let session = next.session.map { sessionOf($0) ?? $0 }
                (count.deck, count.release) = place(office, Answer(id: id, at: found.at, session: session, count: count))
                counts.append(count)
            }
        }

        next.offset = chunk.from.offset + chunk.bytes
        return SpendRead(counts: SpendJournal.merge([], counts), next: next)
    }

    /// How many of the new bytes are whole lines: up to the last line end, so a line Claude Code is
    /// still writing waits for the next reading.
    public static func wholeLines(_ bytes: Data) -> Int {
        bytes.lastIndex(of: 0x0A).map { bytes.distance(from: bytes.startIndex, to: $0) + 1 } ?? 0
    }

    /// The deck of the folder and the release of the session at the time of the answer (D-611): the
    /// span of its link in the history, or the release of the card it worked on then; a session the
    /// history does not know yet keeps the link it has now.
    private static func place(_ office: OfficeData, _ answer: Answer) -> (deck: String?, release: Int?) {
        let span = answer.session.flatMap { SessionHistory.of(office, $0, answer.at) }
        let known = (office.sessionHistory ?? []).contains { $0.session == answer.session }
        let link = span == nil && !known ? office.sessions.first { $0.session == answer.session } : nil
        let card = span?.card ?? link?.card
        return (
            deck: span?.deck ?? link?.deck ?? OfficeRefs.deckOfFolder(office, answer.count.folder)?.code,
            release: span?.release ?? link?.release ?? card.flatMap { office.findCard($0)?.release })
    }

    /// An answer of the log: what it spent, still without its day, environment, deck and release.
    private struct Answer {
        let id: String
        let at: OfficeMoment
        let session: String?
        let count: SpendCount
    }

    private static func answer(_ line: Substring) -> Answer? {
        // Most lines are not answers: they are left before the slow reading of their JSON.
        guard line.contains("\"usage\""), let entry = JsonNode.parse(String(line)), text(entry["type"]) == "assistant",
              let message = entry["message"], message.objectValue != nil, let usage = message["usage"], usage.objectValue != nil,
              let id = text(message["id"]), let at = text(entry["timestamp"]).flatMap(OfficeMoment.parse) else {
            return nil
        }

        return Answer(
            id: id, at: at, session: text(entry["sessionId"]),
            count: SpendCount(
                day: "", environment: "", folder: text(entry["cwd"]), skill: text(entry["attributionSkill"]),
                model: text(message["model"]) ?? "",
                input: usage["input_tokens"]?.int64Value ?? 0,
                cacheWrite: usage["cache_creation_input_tokens"]?.int64Value ?? 0,
                cacheRead: usage["cache_read_input_tokens"]?.int64Value ?? 0,
                output: usage["output_tokens"]?.int64Value ?? 0))
    }

    private static func text(_ node: JsonNode?) -> String? {
        node?.stringValue.flatMap { $0.isEmpty ? nil : $0 }
    }
}
