import Foundation

/// A question of the hook to the owner: may this command run once (D-594). The bridge writes it
/// into a file of the session in the folder of permissions; the window shows it as a strip above
/// the input of that session and writes the answer beside it. Times are in milliseconds. The twin of
/// GuardAsk.cs.
public struct GuardAsk: Sendable, Equatable {
    /// How long the hook waits for an answer; without one the command does not run.
    public static let waitMinutes = 30

    /// The timeout of the hook in Claude Code, in seconds: a minute more than the wait, so the hook
    /// always answers itself. A timeout of the hook is a refusal too (onFailure: block).
    public static let hookTimeout = (waitMinutes + 1) * 60

    public let id: String
    public let kind: GuardKind
    public let command: String
    public let folder: String
    public let askedAt: Int64

    public init(id: String, kind: GuardKind, command: String, folder: String, askedAt: Int64) {
        self.id = id
        self.kind = kind
        self.command = command
        self.folder = folder
        self.askedAt = askedAt
    }

    public var expiresAt: Int64 { askedAt + Int64(Self.waitMinutes) * 60_000 }

    public func expired(_ now: Int64) -> Bool { now >= expiresAt }

    private static let allowEnd = ".allow.json"

    private static let askEnd = ".ask.json"

    /// The file of one question of a session: «session.question.ask.json». Each question has its
    /// own file, so subagents of one session that ask at once do not write over each other. Nil for
    /// a session id Aiko does not give.
    public static func askFile(_ session: String?, _ id: String) -> String? { fileName(session, id, askEnd) }

    /// The file of the answer to one question.
    public static func answerFile(_ session: String?, _ id: String) -> String? { fileName(session, id, ".answer.json") }

    /// The file of the kinds the owner allowed for the whole session (D-598).
    public static func allowFile(_ session: String?) -> String? { stem(session).map { $0 + allowEnd } }

    /// The session and the question of a file of a question; nil for any other file.
    public static func ofAskFile(_ name: String) -> (session: String, id: String)? {
        guard name.lowercased().hasSuffix(askEnd) else { return nil }
        let stem = name.dropLast(askEnd.count)
        guard let dot = stem.lastIndex(of: ".") else { return nil }
        let session = stem[..<dot]
        let id = stem[stem.index(after: dot)...]
        return session.isEmpty || id.isEmpty ? nil : (String(session), String(id))
    }

    /// Whether a file of the folder of permissions is left from an earlier run of the window: an
    /// allowance (D-598), or a question that expired because its hook was stopped with the session
    /// and could not take it away. An answer goes with its question.
    public static func isLeftover(_ name: String, _ text: String?, _ now: Int64) -> Bool {
        name.lowercased().hasSuffix(allowEnd) || (ofAskFile(name) != nil && fromJson(text)?.expired(now) ?? true)
    }

    private static func fileName(_ session: String?, _ id: String, _ end: String) -> String? {
        let plain = !id.isEmpty && id.unicodeScalars.allSatisfy { $0.isASCII && CharacterSet.alphanumerics.contains($0) }
        return plain ? stem(session).map { $0 + "." + id + end } : nil
    }

    private static func stem(_ session: String?) -> String? {
        TerminalEvent.fileName(session).map { String($0.dropLast(".json".count)) }
    }

    public func toJson() -> String {
        guardJson([
            ("id", .string(id)),
            ("kind", .string(kind.rawValue)),
            ("command", .string(command)),
            ("folder", .string(folder)),
            ("askedAt", .number(String(askedAt))),
        ])
    }

    /// A broken file is no question.
    public static func fromJson(_ json: String?) -> GuardAsk? {
        guard let root = JsonNode.parse(json), let id = root["id"]?.stringValue, !id.isEmpty,
              let word = root["kind"]?.stringValue, let kind = GuardKind(rawValue: word) else { return nil }
        return GuardAsk(
            id: id, kind: kind, command: root["command"]?.stringValue ?? "", folder: root["folder"]?.stringValue ?? "",
            askedAt: root["askedAt"]?.int64Value ?? 0)
    }
}

/// The owner's answer to one question, by its id: allow once, allow this kind for the session
/// (D-598), or refuse.
public struct GuardAnswer: Sendable, Equatable {
    public let id: String
    public let allow: Bool
    public let at: Int64
    public let forSession: Bool

    public init(id: String, allow: Bool, at: Int64, forSession: Bool = false) {
        self.id = id
        self.allow = allow
        self.at = at
        self.forSession = forSession
    }

    public func toJson() -> String {
        guardJson([("id", .string(id)), ("allow", .bool(allow)), ("at", .number(String(at))), ("session", .bool(forSession))])
    }

    public static func fromJson(_ json: String?) -> GuardAnswer? {
        guard let root = JsonNode.parse(json), let id = root["id"]?.stringValue, !id.isEmpty,
              let allow = root["allow"]?.boolValue else { return nil }
        return GuardAnswer(id: id, allow: allow, at: root["at"]?.int64Value ?? 0, forSession: root["session"]?.boolValue == true)
    }
}

/// The kinds of commands the owner allowed for one session (D-598): the window writes them, the
/// hook lets a command of such a kind run without a question. The file lives as long as the session
/// in the window: it goes when the session closes and when the window starts, so a new session asks
/// again.
public struct GuardAllowance: Sendable, Equatable {
    public static let none = GuardAllowance([])

    public let kinds: Set<GuardKind>

    public init(_ kinds: Set<GuardKind>) {
        self.kinds = kinds
    }

    public func has(_ kind: GuardKind) -> Bool { kinds.contains(kind) }

    public func with(_ kind: GuardKind) -> GuardAllowance { GuardAllowance(kinds.union([kind])) }

    public func toJson() -> String {
        guardJson([("kinds", .array(GuardKind.allCases.filter(kinds.contains).map { .string($0.rawValue) }))])
    }

    /// A broken or missing file allows nothing.
    public static func fromJson(_ json: String?) -> GuardAllowance {
        let names = JsonNode.parse(json)?["kinds"]?.arrayValue?.compactMap(\.stringValue) ?? []
        return GuardAllowance(Set(names.compactMap { GuardKind(rawValue: $0) }))
    }
}

/// How the hook ends.
public enum GuardVerdict: Sendable, Equatable {
    /// Not a command the guard asks about: no output, Claude Code goes on as it would.
    case pass

    /// The owner allowed it once in Aiko.
    case allowed

    /// The owner allowed this kind of command for the whole session in Aiko (D-598).
    case allowedForSession

    /// The owner refused in Aiko.
    case refused

    /// Thirty minutes went by without an answer.
    case expired

    /// The session is not in the terminal of Aiko: Claude Code asks the owner itself.
    case askClaude
}

/// The hook before a command (D-594). The rules are here; the bridge only reads the input, writes
/// the question, waits for the answer and prints what this says.
public enum GuardHook {
    /// The argument the bridge answers to with this hook.
    public static let argument = "guard"

    /// The tools whose command the hook reads.
    public static let matcher = "Bash|PowerShell"

    /// The shell behind the tool Bash: an agent that runs the shell of the system calls PowerShell by
    /// that name on Windows, and its escapes are other ones.
    public static func bashOf(_ agent: AgentDescription, _ platform: PlatformConventions) -> GuardShell {
        agent.systemShell && platform.fallbackShell.kind == .powerShell ? .powerShell : .bash
    }

    /// The command, its folder and the shell of the tool from the hook input; nil for input that is
    /// not a call of Bash or PowerShell. bash is the shell behind the tool Bash.
    public static func read(_ input: String?, bash: GuardShell = .bash) -> (command: String, folder: String, shell: GuardShell)? {
        guard let root = JsonNode.parse(input) else { return nil }
        let shell: GuardShell
        switch root["tool_name"]?.stringValue {
        case "Bash": shell = bash
        case "PowerShell": shell = .powerShell
        default: return nil
        }

        return (root["tool_input"]?["command"]?.stringValue ?? "", root["cwd"]?.stringValue ?? "", shell)
    }

    /// The output for an agent. One with hooks of its own rules takes a yes as silence: Codex reads
    /// "allow" only together with a changed command, and "ask" as a failed hook that lets the command
    /// run, so a command outside the terminal of Aiko is refused there.
    public static func output(_ verdict: GuardVerdict, _ risk: GuardRisk?, _ agent: AgentDescription) -> String? {
        guard agent.reviewsHooks else { return output(verdict, risk) }
        switch verdict {
        case .allowed, .allowedForSession: return nil
        case .askClaude: return output(.refused, risk)
        default: return output(verdict, risk)
        }
    }

    /// The output for Claude Code; nil for pass, which prints nothing.
    public static func output(_ verdict: GuardVerdict, _ risk: GuardRisk?) -> String? {
        guard let said = said(verdict, risk) else { return nil }
        return JsonNode.object(JsonObject([
            ("hookSpecificOutput", .object(JsonObject([
                ("hookEventName", .string("PreToolUse")),
                ("permissionDecision", .string(said.decision)),
                ("permissionDecisionReason", .string(said.reason)),
            ]))),
        ])).toJsonString(escaping: .relaxed)
    }

    private static func said(_ verdict: GuardVerdict, _ risk: GuardRisk?) -> (decision: String, reason: String)? {
        let command = risk?.command ?? ""
        switch verdict {
        case .pass:
            return nil
        case .allowed:
            return ("allow", "The owner allowed this command once in Aiko: \(command)")
        case .allowedForSession:
            return ("allow", "The owner allowed this kind of command for this session in Aiko: \(command)")
        case .refused:
            return ("deny", "The owner refused this command in Aiko: \(command). Do not run it in another way. "
                + "Say what is left undone and go on without it.")
        case .expired:
            return ("deny", "Nobody answered in Aiko within \(GuardAsk.waitMinutes) minutes, so this command did not run: \(command). "
                + "Do not run it in another way. Tell the owner it waits for his yes.")
        case .askClaude:
            return ("ask", "Aiko: \(why(risk?.kind)). Allow it once only if you meant it.")
        }
    }

    /// The text of a failed hook, for stderr with exit code 2: a failure is a refusal.
    public static let failedReason = "Aiko could not check this command, so it did not run. Ask the owner to run it himself."

    /// What cannot be undone, in the words of the hook.
    public static func why(_ kind: GuardKind?) -> String {
        switch kind {
        case .push: return "git push sends the commits away; only a new commit can take them back"
        case .resetHard: return "git reset --hard drops the changes that were not committed"
        case .clean: return "git clean -f deletes the files git does not track"
        case .removeTree: return "a recursive delete removes a whole folder"
        case .removeOutside: return "this deletes files outside the folder of the project"
        case .unread: return "Aiko cannot read this command, so it cannot tell what it does"
        case nil: return "this command cannot be undone"
        }
    }

    /// The verdict from the answer the window wrote, if any, for the question asked.
    public static func answered(_ ask: GuardAsk, _ answer: GuardAnswer?, _ now: Int64) -> GuardVerdict? {
        if let answer, answer.id == ask.id {
            return !answer.allow ? .refused : answer.forSession ? .allowedForSession : .allowed
        }

        return ask.expired(now) ? .expired : nil
    }

    /// Before a question: a kind the owner allowed for this session runs without one (D-598).
    public static func allowed(_ risk: GuardRisk, _ allowance: GuardAllowance) -> GuardVerdict? {
        allowance.has(risk.kind) ? .allowedForSession : nil
    }
}

private func guardJson(_ pairs: [(String, JsonNode)]) -> String {
    JsonNode.object(JsonObject(pairs)).toJsonString(escaping: .relaxed) + "\n"
}
