import Foundation

/// What a session in the terminal did last, as its second line says it (D-352).
public enum TerminalEventKind: String, Sendable, Equatable, CaseIterable {
    /// A message of the person went to the model.
    case thinking
    case reading
    case editing
    case running
    case searching
    /// A page or a search on the web.
    case browsing
    /// An agent of its own was started.
    case delegating
    /// Any other tool. The detail is its name.
    case using
    /// A permission prompt: the detail is what is asked for.
    case asksPermission
    /// A question to the person.
    case asksQuestion
    case finished
    case failed
    case outOfLimit
}

/// The last hook event of a session of the terminal. The bridge writes it into the file of the
/// session; the window reads it. Detail is short and safe to show: the name of a file without its
/// folder, the start of a command, the name of a tool. The prompt and the answers are never read.
///
/// The twin of TerminalEvent.cs.
public struct TerminalEvent: Sendable, Equatable {
    /// The variable that tells the hook which session of the terminal it runs for (D-360).
    public static let sessionVariable = "AIKO_TERMINAL_SESSION"

    /// The argument the bridge answers to with this hook.
    public static let hookArgument = "terminal-event"

    /// The agent of the hook, written after the argument; Claude Code when nothing is.
    public static func agentFrom(_ args: [String]) -> AgentDescription {
        (args.count > 1 ? AgentCatalog.find(args[1]) : nil) ?? AgentCatalog.claude
    }

    /// The events the hook of the terminal is called for.
    public static let hookEvents = [
        "UserPromptSubmit", "PreToolUse", "PermissionRequest", "Notification", "Stop", "StopFailure",
    ]

    /// Characters of a detail at most; a longer one ends in an ellipsis.
    public static let detailLength = 40

    private static let questionNotifications: Set<String> = ["elicitation_dialog", "agent_needs_input"]

    public let kind: TerminalEventKind
    public let detail: String
    /// Milliseconds since 1970.
    public let at: Int64
    /// The id Claude Code gave the hook: /clear starts a new conversation in the same session, and
    /// this is the one to come back to (D-453). Empty when the hook named none.
    public let conversation: String

    public init(kind: TerminalEventKind, detail: String, at: Int64, conversation: String = "") {
        self.kind = kind
        self.detail = detail
        self.at = at
        self.conversation = conversation
    }

    public var isWaiting: Bool { kind == .asksPermission || kind == .asksQuestion }

    /// The turn is over.
    public var isEnd: Bool { kind == .finished || kind == .failed || kind == .outOfLimit }

    /// Whether this event goes into the file over the one written there. Async hooks run side by
    /// side, so the hook of the last tool can finish after Stop; a turn that ended stays
    /// ended until the person sends a message or Claude Code asks something.
    public func replaces(_ written: TerminalEvent?) -> Bool {
        guard let written, written.isEnd else { return true }
        return isEnd || isWaiting || kind == .thinking
    }

    /// The file of a session: its id and ".json". Nil for an id that is not one Aiko gives, so a
    /// variable from elsewhere can never point the bridge at another file.
    public static func fileName(_ sessionId: String?) -> String? {
        guard let id = sessionId, !id.isEmpty, id.utf16.count <= 64,
              id.unicodeScalars.allSatisfy({ $0.isASCII && (CharacterSet.alphanumerics.contains($0) || $0 == "-") })
        else {
            return nil
        }

        return id + ".json"
    }

    /// Nil for an event that changes nothing in the row, or for input that is not a hook call.
    /// now is in milliseconds since 1970.
    public static func fromHook(_ json: String?, now: Int64, agent: AgentDescription) -> TerminalEvent? {
        guard let root = parse(json) else {
            return nil
        }

        let tool = root["tool_name"]?.stringValue ?? ""
        let input = root["tool_input"]?.objectValue
        let found: (TerminalEventKind, String)?
        switch root["hook_event_name"]?.stringValue {
        case "UserPromptSubmit":
            found = (.thinking, "")
        case "PreToolUse":
            // Only the start of a tool: async hooks overtake each other, and the end of one tool
            // came seconds after the start of the next (a live check, D-366).
            found = toolEvent(agent, tool, input)
        case "PermissionRequest":
            // In the plan mode Claude Code asks a permission for ExitPlanMode: it stays a question (D-580).
            found = agent.questions.contains(tool)
                ? (.asksQuestion, "") : (.asksPermission, toolEvent(agent, tool, input).1)
        case "Notification":
            // A permission prompt is told by PermissionRequest six seconds earlier (spike 2026-10),
            // and with the detail; the notification would only wipe it.
            found = questionNotifications.contains(root["notification_type"]?.stringValue ?? "") ? (.asksQuestion, "") : nil
        case "Stop", "Interrupt":
            // The person stopped the turn: it is over, and the next move is theirs.
            found = (.finished, "")
        case "StopFailure":
            found = (root["error_type"]?.stringValue == "rate_limit" ? .outOfLimit : .failed, "")
        default:
            found = nil
        }

        guard let (kind, detail) = found else {
            return nil
        }

        return TerminalEvent(kind: kind, detail: short(detail), at: now, conversation: conversationIn(root, "session_id"))
    }

    public func toJson() -> String {
        var root = JsonObject()
        root["kind"] = .string(kind.rawValue)
        root["detail"] = .string(detail)
        root["at"] = .number(String(at))
        if !conversation.isEmpty {
            root["conversation"] = .string(conversation)
        }
        return JsonNode.object(root).toJsonString(indented: false, escaping: .relaxed) + "\n"
    }

    /// Never throws: a broken or unknown file is no event.
    public static func fromJson(_ json: String?) -> TerminalEvent? {
        guard let root = parse(json),
              let name = root["kind"]?.stringValue,
              let kind = TerminalEventKind.allCases.first(where: { $0.rawValue.lowercased() == name.lowercased() }),
              let at = root["at"]?.int64Value
        else {
            return nil
        }

        return TerminalEvent(
            kind: kind, detail: short(root["detail"]?.stringValue ?? ""), at: at,
            conversation: conversationIn(root, "conversation"))
    }

    /// The id of a conversation is a UUID; anything else is ignored, because it becomes an argument
    /// of Claude Code at the next start.
    private static func conversationIn(_ root: JsonObject, _ key: String) -> String {
        guard let text = root[key]?.stringValue, text.utf8.count == 36, UUID(uuidString: text) != nil else {
            return ""
        }
        return text
    }

    /// A tool that stops the turn until the person answers, such as a question with choices, says
    /// that the session waits (RESEARCH, D-539). A tool the description does not name says its name.
    private static func toolEvent(
        _ agent: AgentDescription, _ tool: String, _ input: JsonObject?
    ) -> (TerminalEventKind, String) {
        if agent.questions.contains(tool) {
            return (.asksQuestion, "")
        }
        guard let meaning = agent.tools[tool] else {
            return (.using, toolName(tool))
        }

        let text = meaning.fields.lazy.compactMap { input?[$0]?.stringValue }.first
        switch meaning.detail {
        case .file:
            return (meaning.does, nameOf(text ?? ""))
        case .patch:
            return (meaning.does, nameOf(fileOfPatch(text)))
        case .line:
            return (meaning.does, firstLine(text))
        case .host:
            return (meaning.does, host(text))
        }
    }

    /// The first file of a patch: «*** Update File: src/a.cs». Nothing else of the patch is read.
    private static func fileOfPatch(_ patch: String?) -> String {
        for line in (patch ?? "").split(whereSeparator: \.isNewline) where line.hasPrefix("*** ") {
            if let mark = line.range(of: " File: ") {
                return line[mark.upperBound...].trimmingCharacters(in: .whitespaces)
            }
        }
        return ""
    }

    /// The name of the file only: a folder may hold names the person would not show.
    private static func nameOf(_ path: String) -> String {
        var cut = Substring(path)
        while let last = cut.last, last == "/" || last == "\\" {
            cut = cut.dropLast()
        }

        if let at = cut.lastIndex(where: { $0 == "/" || $0 == "\\" }) {
            return String(cut[cut.index(after: at)...])
        }
        return String(cut)
    }

    private static func host(_ url: String?) -> String {
        guard let url, let parsed = URL(string: url), parsed.scheme != nil else {
            return ""
        }
        return parsed.host ?? ""
    }

    /// A tool of a server is named mcp__server__tool: the tool part says the most.
    private static func toolName(_ tool: String) -> String {
        guard tool.hasPrefix("mcp__"), let at = tool.range(of: "__", options: .backwards),
              tool.distance(from: tool.startIndex, to: at.lowerBound) > 4
        else {
            return tool
        }
        return String(tool[at.upperBound...])
    }

    private static func firstLine(_ text: String?) -> String {
        let line = (text ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
        if let end = line.firstIndex(where: { $0 == "\r" || $0 == "\n" || $0 == "\r\n" }) {
            return String(line[..<end])
        }
        return line
    }

    /// One line, spaces squeezed, at most detailLength characters with the ellipsis.
    public static func short(_ text: String) -> String {
        var line = ""
        for c in text {
            if c.isWhitespace || c.unicodeScalars.allSatisfy({ $0.properties.generalCategory == .control }) {
                if let last = line.last, last != " " {
                    line.append(" ")
                }
            } else {
                line.append(c)
            }
        }

        while line.last == " " {
            line.removeLast()
        }
        guard line.count > detailLength else {
            return line
        }

        var cut = String(line.prefix(detailLength - 1))
        while cut.last?.isWhitespace == true {
            cut.removeLast()
        }
        return cut + "\u{2026}"
    }

    private static func parse(_ json: String?) -> JsonObject? {
        guard let json, !json.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else {
            return nil
        }
        return JsonNode.parse(json)?.objectValue
    }
}

/// The settings a session of the terminal starts with, through --settings: the hook of the
/// terminal for every event it needs. Claude Code adds these hooks to the ones of the person and of
/// the plugins, and settings.json is not touched. async keeps the session from waiting, and an
/// async hook decides no permission.
///
/// The twin of TerminalHooks in TerminalEvent.cs.
public enum TerminalHooks {
    /// A rule that lets Claude Code read the pictures of this session and change nothing there. An
    /// added folder (--add-dir) gave it full access and a question at every start (D-451). Signs
    /// that mean something in a rule become "?", which stands for any one character.
    public static func picturesRule(_ picturesFolder: String) -> String {
        var path = picturesFolder.replacingOccurrences(of: "\\", with: "/")
        while path.hasSuffix("/") {
            path.removeLast()
        }

        let signs = Array(path)
        if signs.count > 1, signs[1] == ":" {
            path = "/" + signs[0].lowercased() + String(signs[2...])
        }

        let safe = String(path.map { "()[]{}*?!#".contains($0) ? "?" : $0 })
        return "Read(/\(safe)/**)"
    }

    public static func settingsJson(_ bridgeExePath: String) -> String {
        var events = JsonObject()
        for name in TerminalEvent.hookEvents {
            var hook = JsonObject()
            hook["type"] = .string("command")
            hook["command"] = .string(bridgeExePath)
            hook["args"] = .array([.string(TerminalEvent.hookArgument)])
            hook["async"] = .bool(true)

            var matcher = JsonObject()
            matcher["hooks"] = .array([.object(hook)])
            events[name] = .array([.object(matcher)])
        }

        var root = JsonObject()
        root["hooks"] = .object(events)
        return JsonNode.object(root).toJsonString(indented: true, escaping: .relaxed) + "\n"
    }
}

/// What a running session of Claude Code is doing, from its title and its last hook event (D-352,
/// D-360). Times are in milliseconds. seenAt is when the person last looked at the session, and
/// answeredAt when the person last typed into it: a question that came before is answered.
///
/// After Esc on a permission prompt Claude Code calls no hook (RESEARCH), so "waiting" would stay
/// for ever. Typing into the session is what ends it: that is how the person answers.
///
/// The twin of TerminalPulse in TerminalEvent.cs.
public enum TerminalPulse {
    public static func of(_ title: ClaudeTitle?, _ last: TerminalEvent?, seenAt: Int64, answeredAt: Int64) -> TerminalActivity {
        // A title that asks stays until the question is answered, so a key that only moves in the
        // list of answers changes nothing.
        if title?.asks == true {
            return .waiting
        }

        if let last, last.isWaiting, last.at > answeredAt {
            return .waiting
        }

        if title?.working == true {
            return .working
        }

        if let last, last.isEnd, last.at > seenAt {
            return .done
        }
        return .idle
    }

    /// What the second line of the row says the session does (D-661); nil when it does nothing of
    /// its own now. The line is always in sight, so it says only what is true at this moment:
    /// - a session that waits with no event of its own asks a question, only its title told so;
    /// - a session that works again after an answer or a new message thinks, whatever came before;
    /// - at rest only a turn that broke has something to say.
    public static func says(_ activity: TerminalActivity, _ last: TerminalEvent?) -> TerminalEvent? {
        switch activity {
        case .waiting:
            if let last, last.isWaiting { return last }
            return TerminalEvent(kind: .asksQuestion, detail: "", at: last?.at ?? 0)
        case .working:
            if let last, !last.isWaiting, !last.isEnd { return last }
            return TerminalEvent(kind: .thinking, detail: "", at: last?.at ?? 0)
        case .idle, .done, .exited:
            guard let last, last.kind == .failed || last.kind == .outOfLimit else { return nil }
            return last
        }
    }

    /// Whether input that went to the program was typed by the person. The terminal also sends
    /// sequences of its own: focus in and out, answers about the cursor. Those are control
    /// sequences (ESC [ ... final) and say nothing. Arrows are such sequences too, but a prompt is
    /// answered with Enter, a digit or Esc, and those count, also when the key itself comes as a
    /// sequence (isKeyWithSign).
    public static func isTyped(_ input: String) -> Bool {
        let units = Array(input.utf16)
        var at = 0
        while at < units.count {
            defer { at += 1 }
            if units[at] != 0x1B || at + 1 >= units.count {
                return true
            }

            if units[at + 1] == 0x4F, at + 2 < units.count {
                at += 2
                continue
            }

            if units[at + 1] != 0x5B {
                return true
            }

            // Parameters and intermediates, then the final character.
            var end = at + 2
            while end < units.count, (0x20...0x3F).contains(units[end]) {
                end += 1
            }

            if end >= units.count || !(0x40...0x7E).contains(units[end]) {
                return true
            }

            if isKeyWithSign(String(decoding: units[(at + 2)..<end], as: UTF16.self), final: units[end]) {
                return true
            }

            at = end
        }

        return false
    }

    /// Whether a sequence is a key with a sign that went down. The pseudo console of Windows asks the
    /// terminal for every key as ESC [ key ; scan ; sign ; down ; state ; count _, and a program may
    /// ask for the kitty protocol: ESC [ sign:other ; modifiers:event u, where event 3 is a key let
    /// go. An arrow, F2 or Shift alone has no sign.
    private static func isKeyWithSign(_ parameters: String, final: UInt16) -> Bool {
        let parts = parameters.split(separator: ";", omittingEmptySubsequences: false)
        switch final {
        case 0x5F:
            return number(in: parts, at: 3) == 1 && number(in: parts, at: 2) > 0
        case 0x75:
            guard isKittySign(number(in: parts, at: 0)) else { return false }
            return parts.count < 2
                || number(in: parts[1].split(separator: ":", omittingEmptySubsequences: false), at: 1) != kittyLetGo
        default:
            return false
        }
    }

    private static let kittyLetGo = 3

    /// The kitty protocol gives keys with no sign the numbers of a private range of Unicode; the
    /// digits, the signs and Enter of the number pad stand there too.
    private static func isKittySign(_ key: Int) -> Bool {
        (key > 0 && key < 0xE000) || (57399...57416).contains(key) || key > 0xF8FF
    }

    /// The number at this place, up to the first colon; 0 when there is none.
    private static func number(in parts: [Substring], at: Int) -> Int {
        guard at < parts.count else { return 0 }
        return Int(parts[at].prefix { $0 != ":" }) ?? 0
    }
}
