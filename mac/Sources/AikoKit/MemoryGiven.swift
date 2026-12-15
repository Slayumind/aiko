import Foundation

/// Which long-term facts each session has got whole, so a name said ten times brings its fact once.
/// The record is a file of its own beside the caches: losing it costs a line said twice. The twin of
/// MemoryGiven.cs; the time is kept in seconds here.
public enum MemoryGiven {
    /// How long a session is remembered after a fact last came to it, in seconds.
    public static let kept: Int64 = 8 * 24 * 3600

    /// Facts that come with one message. The rest come with the next one that names them.
    public static let mostAtOnce = 5

    private struct Entry {
        let session: String
        let at: Int64
        let ids: [String]
    }

    /// The long-term facts the message names and the session has not got, the ones that came up last
    /// first, and the new record. The record is nil when nothing is given.
    public static func onPrompt(
        _ memory: MemoryFile, _ prompt: String, _ session: String?, _ record: String?, _ now: Date
    ) -> (facts: [MemoryFact], record: String?) {
        let sessions = read(record, now)
        let had = sessions.first { $0.session == session }?.ids ?? []
        let message = SearchedText(prompt)
        let named = memory.facts
            .filter { $0.longTerm && !MemoryRules.alwaysWhole($0) && !had.contains($0.id) }
            .filter { fact in fact.keys.contains { MemoryRules.keyMatches($0, message) } }
            .sorted { $0.seen != $1.seen ? $1.seen < $0.seen : $0.number < $1.number }
        let facts = Array(named.prefix(mostAtOnce))
        guard !facts.isEmpty, let session else {
            return (facts, nil)
        }

        let entry = Entry(session: session, at: Int64(now.timeIntervalSince1970), ids: had + facts.map(\.id))
        return (facts, write(sessions.filter { $0.session != session } + [entry]))
    }

    /// A context that was cut has lost the facts, so they may come again. Nil when the record stays
    /// as it is: a session that only goes on still has them.
    public static func onStart(_ session: String?, _ source: String?, _ record: String?, _ now: Date) -> String? {
        let sessions = read(record, now)
        guard source == "compact", sessions.contains(where: { $0.session == session }) else {
            return nil
        }

        return write(sessions.filter { $0.session != session })
    }

    private static func read(_ record: String?, _ now: Date) -> [Entry] {
        (JsonNode.parse(record)?.arrayValue ?? []).compactMap { row in
            guard let session = row["session"]?.stringValue, let at = row["at"]?.int64Value, let ids = row["ids"]?.arrayValue,
                  Int64(now.timeIntervalSince1970) - at < kept else { return nil }
            return Entry(session: session, at: at, ids: ids.compactMap(\.stringValue))
        }
    }

    private static func write(_ entries: [Entry]) -> String {
        JsonNode.array(entries.map { entry -> JsonNode in
            .object(JsonObject([
                ("session", .string(entry.session)),
                ("at", .number(String(entry.at))),
                ("ids", .array(entry.ids.map(JsonNode.string))),
            ]))
        }).toJsonString()
    }
}
