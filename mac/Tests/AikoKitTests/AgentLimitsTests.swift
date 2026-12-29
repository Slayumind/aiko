import Foundation
import Testing

@testable import AikoKit

/// The limits of an agent beside Claude Code, by the rows of spec/cases/agent-limits. The twin of
/// AgentLimitsTests.cs.
struct AgentLimitsTests {
    private static let now = Date(timeIntervalSince1970: 1_797_768_000)
    private static let keys: [(String, LimitKind)] = [("fiveHour", .fiveHour), ("sevenDay", .sevenDay)]

    private static func rows(_ key: String) -> [JsonNode] { SpecCases.json("agent-limits")[key]?.arrayValue ?? [] }

    private static func windows(_ row: JsonNode?, from start: Date) -> [LimitWindow] {
        keys.compactMap { key, kind in
            guard let window = row?[key]?.arrayValue else { return nil }
            return LimitWindow(
                kind: kind, percent: Int(window[0].int64Value ?? 0),
                resetsAt: start.addingTimeInterval(Double(window[1].int64Value ?? 0)))
        }
    }

    private static func known(_ row: JsonNode?) -> LimitSnapshot {
        guard let row, row.isObject else { return .noData("Work") }
        return LimitSnapshot(
            environment: "Work", source: .sessionFile,
            receivedAt: row["at"]?.stringValue.flatMap(OfficeMoment.parse)?.date ?? .distantPast,
            windows: windows(row, from: Date(timeIntervalSince1970: 0)))
    }

    private static func words(_ snapshot: LimitSnapshot) -> String {
        guard snapshot.hasData else { return "no data" }
        let windows = keys.compactMap { key, kind in
            snapshot.windows.first { $0.kind == kind }.map { "\(key) \($0.percent) \(Int($0.resetsAt.timeIntervalSince1970))" }
        }
        return (windows + ["\(Int(snapshot.receivedAt.timeIntervalSince1970))"]).joined(separator: " ")
    }

    private static func agent(_ row: JsonNode?) -> AgentLimit {
        AgentLimit(
            row?["agent"]?.stringValue ?? "",
            LimitSnapshot(
                environment: "Work", source: .sessionFile,
                receivedAt: now.addingTimeInterval(-Double(row?["ageSeconds"]?.int64Value ?? 0)), windows: windows(row, from: now)),
            inUse: row?["inUse"]?.boolValue ?? true)
    }

    @Test
    func theFileOfASessionGivesTheWindowsAndNothingElse() {
        #expect(!Self.rows("reads").isEmpty)
        for row in Self.rows("reads") {
            let text = (row["lines"]?.arrayValue ?? []).map { $0.stringValue ?? "" }.joined(separator: "\n")
            let read = CodexJournal.limits(text, Self.known(row["before"]))
            #expect(Self.words(read) == Self.words(Self.known(row["after"])), "\(row["name"]?.stringValue ?? "")")
        }
    }

    @Test
    func anEnvironmentShowsTheAgentCloserToItsEnd() {
        #expect(!Self.rows("nearest").isEmpty)
        for row in Self.rows("nearest") {
            let badge = LimitBadge.nearest((row["agents"]?.arrayValue ?? []).map(Self.agent), Self.now)
            let want = row["badge"]
            #expect(badge?.agent == want?["agent"]?.stringValue, "\(row["name"]?.stringValue ?? "")")
            #expect(badge.map { "\($0.kind)" } == want?["kind"]?.stringValue)
            #expect(badge.map { Int64($0.percent) } == want?["percent"]?.int64Value)
            #expect(badge.map { "\(BranchChips.tone($0.percent))" } == want?["step"]?.stringValue)
        }
    }

    @Test
    func theWindowSpeaksForTheAgentOfTheOpenTalk() {
        #expect(!Self.rows("open").isEmpty)
        for row in Self.rows("open") {
            let agents = (row["agents"]?.arrayValue ?? []).map(Self.agent)
            let limit = LimitBadge.open(agents, row["open"]?.stringValue, Self.now)
            let want = row["limit"].flatMap { $0.isObject ? $0 : nil }
            #expect(limit.map { Int64($0.percent) } == want?["percent"]?.int64Value, "\(row["name"]?.stringValue ?? "")")
            #expect(limit.map { "\(BranchChips.tone($0.percent))" } == want?["step"]?.stringValue)
        }
    }

    @Test
    func aikoIsTiredOnlyWhenNoEnvironmentHasAnAgentWithRoom() {
        #expect(!Self.rows("room").isEmpty)
        for row in Self.rows("room") {
            let rooms = (row["environments"]?.arrayValue ?? []).map { environment in
                LimitBadge.room((environment.arrayValue ?? []).map(Self.agent), Self.now)
            }
            #expect(TrayMood.room(rooms).map(Int64.init) == row["room"]?.int64Value, "\(row["name"]?.stringValue ?? "")")
            // One agent at work, so the chip says what the limit does to a session and not the face at rest.
            let working = SessionCounts(working: 1, waiting: 0, done: 0, stopped: 0, firstWaiting: nil)
            let face = BranchChips.face(working, rooms: rooms, fullest: rooms, persona: true)
            #expect(face.map { "\($0)" } == row["face"]?.stringValue?.lowercased())
        }
    }

    @Test
    func anAgentIsInUseWhileASessionOfItIsOpen() {
        #expect(!Self.rows("use").isEmpty)
        for row in Self.rows("use") {
            let works = AgentLimit.works(
                row["agent"]?.stringValue ?? "", runsHere: row["runsHere"]?.boolValue ?? false, outside: row["outside"]?.boolValue)
            #expect(works == row["inUse"]?.boolValue, "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    @Test
    func theTooltipNamesTheAgentInUseOrTheOneWithRoom() {
        #expect(!Self.rows("told").isEmpty)
        for row in Self.rows("told") {
            let told = LimitBadge.told((row["agents"]?.arrayValue ?? []).map(Self.agent), Self.now)
            let want = row["told"].flatMap { $0.isObject ? $0 : nil }
            #expect(told?.agent == want?["agent"]?.stringValue, "\(row["name"]?.stringValue ?? "")")
            #expect(told.flatMap { LimitBadge.forSnapshot($0.snapshot, Self.now) }.map { Int64($0.percent) } == want?["percent"]?.int64Value)
        }
    }

    @Test
    func aTurnThatEndedOnTheLimitIsKnownByItsTime() {
        #expect(!Self.rows("ends").isEmpty)
        for row in Self.rows("ends") {
            let text = (row["lines"]?.arrayValue ?? []).map { $0.stringValue ?? "" }.joined(separator: "\n")
            let end = row["end"]?.stringValue.flatMap(OfficeMoment.parse)?.date
            #expect(CodexJournal.limitEnd(text) == end, "\(row["name"]?.stringValue ?? "")")
        }
    }

    @Test(arguments: [(StringLanguage.english, 0, 3), (StringLanguage.russian, 4, 5)])
    func thePanelOfTheSpendHasBothWindowsOfAnAgent(_ language: StringLanguage, _ name: Int, _ resets: Int) throws {
        let utc = try #require(TimeZone(identifier: "UTC"))
        #expect(!Self.rows("accounts").isEmpty)
        Strings.$spoken.withValue(language) {
            for row in Self.rows("accounts") {
                let view = AccountView.of(Self.agent(row["agent"]), Self.now, utc)
                let want = (row["windows"]?.arrayValue ?? []).map { window in
                    [name, 1, 2, resets].map { window.arrayValue?[$0].stringValue ?? "" }.joined(separator: " ")
                }
                #expect(view.windows.map { "\($0.name) \($0.percent) \($0.step) \($0.resets)" } == want, "\(row["name"]?.stringValue ?? "")")
                #expect(!view.note.isEmpty == row["note"]?.boolValue)
            }
        }
    }

    @Test
    func theLineNamesTheAgentItSpeaksOf() {
        Strings.$spoken.withValue(.english) {
            var badge = LimitBadge(kind: .fiveHour, percent: 42, tone: .normal, resetsAt: Self.now.addingTimeInterval(8600))
            #expect(DashWaiting.limit("Aiko", badge, Self.now).text == "42% · resets in 2h 23m")
            badge.agent = "codex"
            #expect(DashWaiting.limit("Aiko", badge, Self.now).text == "Codex 42% · resets in 2h 23m")
            #expect(DashWaiting.limit("Work", nil, Self.now).text.isEmpty)
        }
    }
}
