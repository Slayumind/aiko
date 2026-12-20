import Foundation

/// What Aiko reads in the file Codex keeps of a session, one JSON record a line (AIKO-716): the
/// limits here, the tokens in SpendReader. OpenAI does not promise the format, so a record Aiko does
/// not know says nothing and never becomes a zero. The talk around it is left. Rows:
/// spec/cases/agent-limits. The twin of CodexJournal.cs.
public enum CodexJournal {
    /// The name of this format in the description of an agent (AgentJournal).
    public static let format = "codex"

    /// The limits after these lines: the newest record wins, and before is what other files said.
    public static func limits(_ text: String, _ before: LimitSnapshot) -> LimitSnapshot {
        var known = before
        for line in text.split(separator: "\n") where line.contains("\"rate_limits\"") {
            guard let (at, payload) = record(line, "event_msg"), payload["type"]?.stringValue == "token_count",
                  let limits = payload["rate_limits"], limits.isObject, at.date >= known.receivedAt else { continue }

            let windows = ["primary", "secondary"].compactMap { window(limits[$0]) }
            if !windows.isEmpty {
                known = LimitSnapshot(
                    environment: before.environment, source: .sessionFile, receivedAt: at.date, windows: windows)
            } else if limits["rate_limit_reached_type"]?.stringValue?.isEmpty == false, known.hasData {
                known = full(known, at.date)
            }
        }
        return known
    }

    /// When the last turn of a session ended on the limit (AIKO-716): Codex has no hook for it, only
    /// the record of the end of the turn. Nil when the turn ended otherwise, or a new one began: every
    /// turn starts with task_started (885 of them in 57 files of Codex 0.167, no other record does).
    public static func limitEnd(_ text: String) -> Date? {
        var end: Date?
        for line in text.split(separator: "\n") where line.contains("\"event_msg\"") {
            guard let found = record(line, "event_msg") else { continue }
            switch found.payload["type"]?.stringValue {
            case "task_complete":
                end = found.payload["error"]?["codex_error_info"]?.stringValue == "usage_limit_exceeded" ? found.at.date : nil
            case "task_started":
                end = nil
            default:
                break
            }
        }
        return end
    }

    /// The conversation of a file of a session: Codex ends its name with it.
    public static func conversationOf(_ path: String) -> String? {
        let name = ((path as NSString).lastPathComponent as NSString).deletingPathExtension
        let id = String(name.suffix(36))
        return id.count == 36 && UUID(uuidString: id) != nil ? id : nil
    }

    /// The agent says that the limit is out and gives no percent: the fuller window is at its end.
    private static func full(_ known: LimitSnapshot, _ at: Date) -> LimitSnapshot {
        let most = known.windows.map(\.percent).max() ?? 0
        let fullest = known.windows.first { $0.percent == most }?.kind
        return LimitSnapshot(
            environment: known.environment, source: known.source, receivedAt: at,
            windows: known.windows.map {
                $0.kind == fullest ? LimitWindow(kind: $0.kind, percent: 100, resetsAt: $0.resetsAt) : $0
            })
    }

    /// A window is known by its length. Nil for another length, and for one without its numbers.
    private static func window(_ node: JsonNode?) -> LimitWindow? {
        guard let percent = node?["used_percent"]?.doubleValue, let resets = node?["resets_at"]?.doubleValue else { return nil }
        let kind: LimitKind
        switch node?["window_minutes"]?.int64Value {
        case 300: kind = .fiveHour
        case 10080: kind = .sevenDay
        default: return nil
        }
        return LimitWindow(
            kind: kind, percent: Percentage.fromDouble(percent), resetsAt: Date(timeIntervalSince1970: resets.rounded(.down)))
    }

    /// One record of this type with its moment; nil for another one, and for a line cut in the middle.
    static func record(_ line: Substring, _ type: String) -> (at: OfficeMoment, payload: JsonNode)? {
        guard let root = JsonNode.parse(String(line)), root["type"]?.stringValue == type,
              let payload = root["payload"], payload.isObject,
              let at = root["timestamp"]?.stringValue.flatMap(OfficeMoment.parse) else { return nil }
        return (at, payload)
    }
}
