import Foundation

/// The tokens of one day for one place of the work (D-556): the environment, the folder the session
/// ran in, its deck and release, the skill and the subagent that worked, and the model. Four kinds of
/// tokens; no text of a conversation.
public struct SpendCount: Sendable, Equatable {
    public var day: String
    public var environment: String
    public var folder: String?
    public var deck: String?
    public var release: Int?
    public var skill: String?
    public var agent: String?
    public var model: String

    /// Whose agent spent it (D-556, Harness for many): «claude» for the logs of Claude Code; another
    /// CLI writes its own name.
    public var provider: String

    public var input: Int64
    public var cacheWrite: Int64
    public var cacheRead: Int64
    public var output: Int64

    public init(
        day: String, environment: String, folder: String? = nil, deck: String? = nil, release: Int? = nil,
        skill: String? = nil, agent: String? = nil, model: String = "", provider: String = SpendReader.claude,
        input: Int64 = 0, cacheWrite: Int64 = 0, cacheRead: Int64 = 0, output: Int64 = 0
    ) {
        self.day = day
        self.environment = environment
        self.folder = folder
        self.deck = deck
        self.release = release
        self.skill = skill
        self.agent = agent
        self.model = model
        self.provider = provider
        self.input = input
        self.cacheWrite = cacheWrite
        self.cacheRead = cacheRead
        self.output = output
    }

    /// The place of the work without its counters: two records with the same place add up.
    var place: SpendCount {
        var bare = self
        bare.input = 0
        bare.cacheWrite = 0
        bare.cacheRead = 0
        bare.output = 0
        return bare
    }
}

/// Where the reading of one conversation file stopped: the byte after the last whole line, and the
/// id of the last answer counted, because one answer is written as several lines.
public struct SpendPlace: Sendable, Equatable {
    public var offset: Int64
    public var lastMessage: String?

    /// What the head of a file of Codex said, for the answers after this place: the folder and the
    /// conversation of the session, the last model, and whether the model runs on this computer.
    public var folder: String?
    public var session: String?
    public var model: String?
    public var local = false

    public init(offset: Int64 = 0, lastMessage: String? = nil) {
        self.offset = offset
        self.lastMessage = lastMessage
    }

    /// A file shorter than where the reading stopped was written anew: it is read from the start.
    public func inFile(of length: Int64) -> SpendPlace {
        length < offset ? SpendPlace() : self
    }
}

/// The journal of spend of one environment for one month, `spend-2026-12.json` beside its Office,
/// and the places where the reading stopped, `spend-read.json`. Rows: spec/cases/spend-journal. The
/// twin of SpendJournal.cs.
public enum SpendJournal {
    public static let readFileName = "spend-read.json"

    /// The journal starts on this day: what Claude Code still keeps from before is not read (owner, 09.12).
    public static let start = DateOnly(2026, 12, 1)

    /// The month of the file a day goes to.
    public static func fileName(_ day: String) -> String {
        "spend-\(day.prefix(7)).json"
    }

    /// The counters of a file, or none for a missing or spoiled one.
    public static func read(_ json: String?) -> [SpendCount] {
        (JsonNode.parse(json)?["counts"]?.arrayValue ?? []).compactMap { node in
            guard let day = node["day"]?.stringValue, let environment = node["environment"]?.stringValue else {
                return nil
            }

            return SpendCount(
                day: day, environment: environment, folder: node["folder"]?.stringValue, deck: node["deck"]?.stringValue,
                release: node["release"]?.int64Value.map { Int($0) }, skill: node["skill"]?.stringValue,
                agent: node["agent"]?.stringValue, model: node["model"]?.stringValue ?? "",
                provider: node["provider"]?.stringValue ?? SpendReader.claude,
                input: node["input"]?.int64Value ?? 0, cacheWrite: node["cacheWrite"]?.int64Value ?? 0,
                cacheRead: node["cacheRead"]?.int64Value ?? 0, output: node["output"]?.int64Value ?? 0)
        }
    }

    public static func write(_ counts: [SpendCount]) -> String {
        let rows = counts.stableSorted { $0.day < $1.day }.map { count -> JsonNode in
            var row = JsonObject()
            row["day"] = .string(count.day)
            row["environment"] = .string(count.environment)
            for (key, text) in [("folder", count.folder), ("deck", count.deck)] {
                row[key] = text.map(JsonNode.string)
            }
            row["release"] = count.release.map { .number(String($0)) }
            for (key, text) in [("skill", count.skill), ("agent", count.agent), ("model", count.model), ("provider", count.provider)] {
                row[key] = text.map(JsonNode.string)
            }
            for (key, number) in [("input", count.input), ("cacheWrite", count.cacheWrite), ("cacheRead", count.cacheRead), ("output", count.output)] {
                row[key] = .number(String(number))
            }
            return .object(row)
        }
        let file = JsonObject([("schema", .number("1")), ("counts", .array(rows))])
        return JsonNode.object(file).toJsonString(indented: true) + "\n"
    }

    /// New counters added to those of the file: the same place adds up, a new one is appended.
    public static func merge(_ counts: [SpendCount], _ added: [SpendCount]) -> [SpendCount] {
        var all = counts
        for count in added {
            guard let at = all.firstIndex(where: { $0.place == count.place }) else {
                all.append(count)
                continue
            }

            all[at].input += count.input
            all[at].cacheWrite += count.cacheWrite
            all[at].cacheRead += count.cacheRead
            all[at].output += count.output
        }

        return all
    }

    public static func readPlaces(_ json: String?) -> [String: SpendPlace] {
        let members = JsonNode.parse(json)?.objectValue?.members ?? []
        return Dictionary(
            members.map { member in
                let row = member.value
                var place = SpendPlace(offset: row["offset"]?.int64Value ?? 0, lastMessage: row["lastMessage"]?.stringValue)
                place.folder = row["folder"]?.stringValue
                place.session = row["session"]?.stringValue
                place.model = row["model"]?.stringValue
                place.local = row["local"]?.boolValue ?? false
                return (member.key, place)
            },
            uniquingKeysWith: { _, last in last })
    }

    public static func writePlaces(_ places: [String: SpendPlace]) -> String {
        var file = JsonObject()
        for (path, place) in places.sorted(by: { $0.key < $1.key }) {
            var row = JsonObject([("offset", .number(String(place.offset)))])
            for (key, text) in [
                ("lastMessage", place.lastMessage), ("folder", place.folder), ("session", place.session), ("model", place.model),
            ] {
                row[key] = text.map(JsonNode.string)
            }
            if place.local {
                row["local"] = .bool(true)
            }
            file[path] = .object(row)
        }
        return JsonNode.object(file).toJsonString(indented: true) + "\n"
    }

    /// The type of a subagent in the file Claude Code keeps beside its journal, «general-purpose».
    public static func agentType(_ meta: String?) -> String? {
        JsonNode.parse(meta)?["agentType"]?.stringValue.flatMap { $0.isEmpty ? nil : $0 }
    }

    /// The day of a moment of the transcript, in the time of this computer.
    static func dayOf(_ at: OfficeMoment) -> DateOnly {
        OfficeMoment(date: at.date, offsetSeconds: TimeZone.current.secondsFromGMT(for: at.date)).day
    }
}
