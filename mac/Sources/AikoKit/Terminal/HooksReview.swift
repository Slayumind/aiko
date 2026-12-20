import Foundation

/// The talk with an agent about the hooks of Aiko: which of those given with its start the person has
/// let run. The agent answers itself (its app server, one JSON line each way), so Aiko does not read
/// its files, and the answer is there before the first message of a session.
///
/// The twin of HooksReview.cs.
public enum HooksReview {
    private static let askId: Int64 = 2

    /// What is written to the agent, line by line.
    public static func lines(_ folder: String) -> [String] {
        let client = JsonNode.object(JsonObject([("name", .string("aiko")), ("version", .string("1"))]))
        return [
            line([
                ("id", .number("1")), ("method", .string("initialize")),
                ("params", .object(JsonObject([("clientInfo", client)]))),
            ]),
            line([("method", .string("initialized"))]),
            line([
                ("id", .number(String(askId))), ("method", .string("hooks/list")),
                ("params", .object(JsonObject([("cwds", .array([.string(folder)]))]))),
            ]),
        ]
    }

    /// True when every hook given with the start is trusted, false when one is not or the agent cannot
    /// say. Nil for a line that is not the answer.
    public static func trusted(_ line: String) -> Bool? {
        guard let answer = JsonNode.parse(line), answer["id"]?.int64Value == askId else {
            return nil
        }

        let given = (answer["result"]?["data"]?.arrayValue ?? [])
            .flatMap { $0["hooks"]?.arrayValue ?? [] }
            .filter { $0["source"]?.stringValue == "sessionFlags" }
        return !given.isEmpty && given.allSatisfy { $0["trustStatus"]?.stringValue == "trusted" }
    }

    private static func line(_ pairs: [(String, JsonNode)]) -> String {
        JsonNode.object(JsonObject(pairs)).toJsonString(escaping: .relaxed)
    }
}
