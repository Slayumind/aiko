import Foundation

/// What the persona says once as a session nears the end of its limit (D-614). The prompt hook of
/// the persona reads the limits of the environment; at 75 % and at 90 % it gives the model one line
/// of context, once a step for each session and window of the limit. The model writes the words
/// itself, about the work at hand. At 100 % the session can no longer answer, so nothing is said.
/// The twin of LimitVoice.cs.
public enum LimitVoice {
    /// How long a session is remembered after it last heard of its limit: eight days, in seconds.
    static let kept: Int64 = 8 * 24 * 3600

    /// One session and the last step it heard of, in which window of the limit. Times are whole
    /// seconds since 1970.
    private struct Heard {
        let session: String
        let step: Int64
        let resetsAt: Int64?
        let at: Int64
    }

    /// The context for the model and the new record of what was heard, or nil when there is
    /// nothing to say.
    public static func onPrompt(
        _ hookInput: String, _ snapshot: LimitSnapshot?, _ heardJson: String?, _ now: Date, _ timeZone: TimeZone = .current
    ) -> (context: String, json: String)? {
        guard let session = JsonNode.parse(hookInput)?["session_id"]?.stringValue, !session.isEmpty,
              let snapshot, let badge = LimitBadge.forSnapshot(snapshot, now), badge.tone != .unknown else { return nil }

        let step: Int64
        switch BranchChips.tone(badge.percent) {
        case .near: step = 1
        case .close: step = 2
        case .plain, .reached: return nil
        }

        let moment = Int64(now.timeIntervalSince1970)
        let resetsAt = badge.resetsAt.map { Int64($0.timeIntervalSince1970) }
        var heard = read(heardJson).filter { moment - $0.at < kept }
        if let before = heard.first(where: { $0.session == session }), before.resetsAt == resetsAt, before.step >= step {
            return nil
        }

        heard.removeAll { $0.session == session }
        heard.append(Heard(session: session, step: step, resetsAt: resetsAt, at: moment))
        return (context(badge, now, timeZone), write(heard))
    }

    /// The line for the model, in English as every line of context.
    static func context(_ badge: LimitBadge, _ now: Date, _ timeZone: TimeZone) -> String {
        let window = badge.kind == .sevenDay ? "weekly" : "five-hour"
        var reset = ""
        if let at = badge.resetsAt, at > now {
            let format = DateFormatter()
            format.locale = Locale(identifier: "en_US_POSIX")
            format.timeZone = timeZone
            format.dateFormat = "EEE HH:mm"
            reset = " It resets " + format.string(from: at) + "."
        }

        return "Aiko limits: the \(window) limit of this environment is at \(badge.percent) %.\(reset) "
            + "Say it once, in your own voice, in the opening italic line of your next reply, and tie it to the work at hand: "
            + "what you will finish first or do more carefully now. Write the words yourself and do not repeat them later. "
            + "Do not suggest moving the work to another environment."
    }

    private static func read(_ json: String?) -> [Heard] {
        (JsonNode.parse(json)?.arrayValue ?? []).compactMap { row in
            guard let session = row["session"]?.stringValue, let step = row["step"]?.int64Value,
                  let at = row["at"]?.int64Value else { return nil }
            return Heard(session: session, step: step, resetsAt: row["resetsAt"]?.int64Value, at: at)
        }
    }

    private static func write(_ heard: [Heard]) -> String {
        let rows = heard.map { row -> JsonNode in
            .object(JsonObject([
                ("session", .string(row.session)),
                ("step", .number(String(row.step))),
                ("resetsAt", row.resetsAt.map { .number(String($0)) } ?? .null),
                ("at", .number(String(row.at))),
            ]))
        }
        return JsonNode.array(rows).toJsonString()
    }
}
