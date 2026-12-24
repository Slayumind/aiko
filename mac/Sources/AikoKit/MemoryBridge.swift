import Foundation

/// The five jobs the bridge does for the memory.
public enum MemoryBridgeMode: Sendable, Equatable, CaseIterable {
    /// SessionStart hook: the rules of the memory.
    case rules

    /// SessionStart hook: the facts. A hook of its own, because each hook output has its own cut.
    case facts

    /// SessionStart hook: the long-term facts, a hook of its own for the same reason.
    case longTerm

    /// UserPromptSubmit hook: bring the long-term facts whose keys are in the message, refresh facts by their keys, and remind the model when the person
    /// talks about themselves.
    case prompt

    /// The MCP server with the remember and forget tools. It runs as long as the session.
    case serve
}

/// What a memory job of the bridge decided: the text to print, if any, and the memory file to
/// write, if it changed. `badFile` says the file on disk could not be read as a memory, so the
/// bridge must keep it aside before it writes a new one over it. `given` is the new record of what
/// each session got (MemoryGiven), if it changed.
public struct MemoryBridgeStep: Sendable, Equatable {
    public let output: String?
    public let memoryJson: String?
    public let badFile: Bool
    public let given: String?

    public init(output: String?, memoryJson: String?, badFile: Bool = false, given: String? = nil) {
        self.output = output
        self.memoryJson = memoryJson
        self.badFile = badFile
        self.given = given
    }
}

/// Every decision the bridge makes for the memory. The bridge itself only reads stdin and the
/// file, calls one function here, and prints and writes what comes back.
public enum MemoryBridge {
    /// "Aiko.Bridge memory rules|facts|long|prompt|serve".
    public static let argument = "memory"

    /// Claude Code cuts a hook output longer than this and gives the model a short preview. It
    /// counts UTF-16 units, so the texts are measured that way here.
    public static let hookLimit = 10_000

    public static let writeFailed = "Aiko could not write the memory file. Nothing was saved."

    public static func modeFor(_ arguments: [String]) -> MemoryBridgeMode? {
        guard arguments.count >= 2, arguments[0] == argument else {
            return nil
        }

        return MemoryBridgeMode.allCases.first { argumentFor($0) == arguments[1] }
    }

    /// Whether a hook of the memory was given to an agent beside Claude Code: "memory facts codex". It
    /// comes with every start of that agent, so the bridge asks AgentPersona.forSession whether the
    /// session gets the memory. Then the switch of the persona does not change the hooks the person
    /// has reviewed.
    public static func isForAgent(_ arguments: [String]) -> Bool { arguments.count >= 3 && arguments[0] == argument }

    public static func argumentFor(_ mode: MemoryBridgeMode) -> String {
        switch mode {
        case .rules: return "rules"
        case .facts: return "facts"
        case .longTerm: return "long"
        case .prompt: return "prompt"
        case .serve: return "serve"
        }
    }

    public static func rulesOutput(_ today: DateOnly) -> String {
        hookOutput("SessionStart", MemoryPrompt.rules(today))
    }

    /// A file nobody could read gives an empty list, not an error: the session must still start.
    public static func factsOutput(_ memoryJson: String?) -> String {
        hookOutput("SessionStart", factsThatFit(MemoryFile.fromJson(memoryJson).memory))
    }

    /// The long-term facts at the start of a session, or no output when there are none. A context
    /// that was cut gets its facts again by their keys.
    public static func onLongTermStart(
        _ hookInput: String, _ memoryJson: String?, _ given: String?, _ now: Date
    ) -> MemoryBridgeStep {
        let root = JsonNode.parse(hookInput)?.objectValue
        return MemoryBridgeStep(
            output: longTermThatFits(MemoryFile.fromJson(memoryJson).memory).map { hookOutput("SessionStart", $0) },
            memoryJson: nil,
            given: MemoryGiven.onStart(root?["session_id"]?.stringValue, root?["source"]?.stringValue, given, now))
    }

    /// Facts saved through the tools always fit. A file edited by hand may not, and a block over
    /// the cut reaches the model with no facts at all.
    ///
    /// So a fact over the limit stays out of the block, pinned or not: the settings window marks
    /// it "too long" and says the model does not see it, and that must be true. If the block is
    /// still over the cut, for example with more facts than the quotas allow, the longest facts
    /// stay out until it fits, the pinned ones last. All of them stay in the file.
    public static func factsThatFit(_ memory: MemoryFile) -> String {
        thatFits(memory, longTerm: false, MemoryPrompt.facts) ?? ""
    }

    public static func longTermThatFits(_ memory: MemoryFile) -> String? {
        thatFits(memory, longTerm: true, MemoryPrompt.longTerm)
    }

    private static func thatFits(_ memory: MemoryFile, longTerm: Bool, _ written: (MemoryFile) -> String?) -> String? {
        var shown = memory
        shown.facts = memory.facts.filter { $0.longTerm == longTerm && MemoryRules.fits(MemoryRules.lengthOf($0)) }
        var text = written(shown)
        while let long = text, long.utf16.count > hookLimit, let fact = longestToLeaveOut(shown) {
            shown.facts.removeAll { $0.id == fact.id }
            text = written(shown)
        }

        return text
    }

    /// more: another line for the model from the same hook, such as the voice of a limit (LimitVoice).
    /// given: the record of the long-term facts each session has got.
    public static func onPrompt(
        _ hookInput: String, _ memoryJson: String?, _ today: DateOnly, given: String?, _ now: Date, more: String? = nil
    ) -> MemoryBridgeStep {
        let root = JsonNode.parse(hookInput)?.objectValue
        guard let prompt = root?["prompt"]?.stringValue else {
            return MemoryBridgeStep(output: nil, memoryJson: nil)
        }

        // A spoiled file reads as an empty memory, so it brings nothing.
        let read = MemoryFile.fromJson(memoryJson)
        let (facts, record) = MemoryGiven.onPrompt(read.memory, prompt, root?["session_id"]?.stringValue, given, now)
        let lines = [
            facts.isEmpty ? nil : MemoryPrompt.cameUp(facts), MemoryNudge.applies(prompt) ? MemoryNudge.text : nil, more,
        ].compactMap { $0 }
        let output = lines.isEmpty ? nil : hookOutput("UserPromptSubmit", lines.joined(separator: "\n\n"))
        if read.unreadable {
            return MemoryBridgeStep(output: output, memoryJson: nil)
        }

        let touch = MemoryEdits.touchByPrompt(read.memory, prompt, today)
        return MemoryBridgeStep(output: output, memoryJson: touch.touched.isEmpty ? nil : touch.memory.toJson(), given: record)
    }

    public static func onServerLine(
        _ line: String, _ memoryJson: String?, _ today: DateOnly, _ version: String
    ) -> MemoryBridgeStep {
        let read = MemoryFile.fromJson(memoryJson)
        let reply = MemoryServer.answer(line, read.memory, today, version)
        return reply.changed
            ? MemoryBridgeStep(output: reply.line, memoryJson: reply.memory.toJson(), badFile: read.unreadable)
            : MemoryBridgeStep(output: reply.line, memoryJson: nil)
    }

    /// The answer to a tool call whose change could not be written. The model must not read
    /// "Saved" for a fact that is not in the file.
    public static func writeFailedReply(_ line: String) -> String? {
        MemoryServer.toolFailure(line, writeFailed)
    }

    /// The longest first; of two as long, the one not seen for longer, then the smaller id. The
    /// pinned ones go last, and only when they alone are over the cut: a block over it would reach
    /// the model with nothing at all.
    private static func longestToLeaveOut(_ memory: MemoryFile) -> MemoryFact? {
        let loose = memory.facts.filter { !$0.pinned }
        return (loose.isEmpty ? memory.facts : loose).min {
            (-MemoryRules.lengthOf($0), $0.seen, $0.number) < (-MemoryRules.lengthOf($1), $1.seen, $1.number)
        }
    }

    /// additionalContext goes to the model; the person does not see it.
    /// The answer of a hook that gives the model a text, for the memory and the Office hooks.
    static func hookOutput(_ hookEvent: String, _ context: String) -> String {
        let inner = JsonObject([
            ("hookEventName", .string(hookEvent)),
            ("additionalContext", .string(context)),
        ])
        return JsonNode.object(JsonObject([("hookSpecificOutput", .object(inner))]))
            .toJsonString(escaping: .relaxed)
    }
}
