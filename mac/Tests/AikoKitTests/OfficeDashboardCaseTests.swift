import Foundation
import Testing

@testable import AikoKit

/// The dashboard by the rows of spec/cases/office-dashboard: the boards of both windows, the
/// summary of today, the selection, the roll and the sessions that wait. The twin of
/// OfficeDashboardCaseTests.cs.
struct OfficeDashboardCaseTests {
    private static var cases: JsonObject { SpecCases.json("office-dashboard") }

    private static var now: OfficeMoment { OfficeMoment.parse(cases["now"]?.stringValue ?? "")! }

    private static func offices() -> [DashOffice] {
        (cases["offices"]?.arrayValue ?? []).map {
            DashOffice(
                $0["environment"]?.stringValue ?? "",
                OfficeRuleCaseTests.readOffice($0["office"]),
                OfficeRuleCaseTests.readArchive($0["archive"] ?? .array([])))
        }
    }

    private static func board(_ scale: DashScale, _ back: Int = 0) -> DashBoard {
        OfficeDashboard.board(offices(), scale, back, now)
    }

    @Test
    func aBoardHasTheDaysDecksAndBarsOfTheCases() {
        for want in Self.cases["boards"]?.arrayValue ?? [] {
            let board = Self.board(DashScale(rawValue: want["scale"]?.stringValue ?? "") ?? .week, Self.int(want["back"]))

            #expect(want["first"]?.stringValue == board.first.text)
            #expect(want["last"]?.stringValue == board.last.text)
            #expect(Self.int(want["count"]) == board.count)
            #expect(want["canGoForward"]?.boolValue == board.canGoForward)
            #expect(Self.strings(want["decks"]) == board.decks)
            #expect(Self.pairs(want["deckLines"]) == board.deckLines.map { "\($0.deck) \($0.done)" })
            let columns = want["columns"]?.arrayValue ?? []
            #expect(columns.count == board.columns.count)
            for (expected, column) in zip(columns, board.columns) {
                #expect(expected["day"]?.stringValue == column.day.text)
                #expect(expected["now"]?.boolValue == column.now)
                #expect(expected["ahead"]?.boolValue == column.ahead)
                #expect(Self.strings(expected["items"]) == column.items.map(Self.name))
                let bar = (expected["bar"]?.arrayValue ?? []).map { block -> String in
                    let parts = block.arrayValue ?? []
                    return "\(parts[0].stringValue ?? "nil") \(Self.int(parts[1])) \(Self.int(parts[2]))"
                }
                #expect(bar == column.bar.map { "\($0.group ?? "nil") \($0.width) \($0.level)" })
            }
        }
    }

    @Test
    func aWeekGoesFromMondayToSundayAlsoOverANewYear() {
        for row in Self.cases["weeks"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            let now = OfficeMoment.parse((parts[0].stringValue ?? "") + "T10:00:00+01:00")!
            let board = OfficeDashboard.board([], .week, Self.int(parts[1]), now)

            #expect(parts[2].stringValue == board.first.text)
            #expect(parts[3].stringValue == board.last.text)
        }
    }

    @Test
    func theSummarySaysThePlanTheNormTheLimitsAndWhoWaits() {
        for row in Self.cases["summaries"]?.arrayValue ?? [] {
            let offices = (row["offices"]?.arrayValue ?? []).map {
                PlanOffice($0["environment"]?.stringValue ?? "", OfficeRuleCaseTests.readOffice($0["office"]))
            }
            let limits = (row["limits"]?.arrayValue ?? []).map { limit -> (environment: String, percent: Int?) in
                let parts = limit.arrayValue ?? []
                return (parts[0].stringValue ?? "", parts[1].int64Value.map { Int($0) })
            }
            let sessions = SessionCounts(working: 0, waiting: Self.int(row["asks"]), done: 0, stopped: 0, firstWaiting: nil)

            let parts = DashSummary.parts(OfficePlan.board(offices, .day, Self.now.day), limits, sessions)

            let expected = (row["parts"]?.arrayValue ?? []).map { part -> String in
                let words = part.arrayValue ?? []
                return words.prefix(3).map { $0.stringValue ?? "" }.joined(separator: "|") + "|\(words[3].boolValue ?? false)"
            }
            #expect(expected == parts.map { "\($0.kind.rawValue)|\($0.words)|\($0.value)|\($0.over)" })
        }
    }

    @Test
    func theSummaryStandsOnlyOverThisWeek() {
        #expect(DashSummary.shown(Self.board(.week)))
        #expect(!DashSummary.shown(Self.board(.week, 1)))
        #expect(!DashSummary.shown(Self.board(.quarter)))
    }

    @Test
    func aSelectionKeepsTheItemsOfTheCasesInColour() {
        for row in Self.cases["lit"]?.arrayValue ?? [] {
            let board = Self.board(.week, Self.int(row["back"]))
            let pick = Self.pick(row["pick"])

            #expect(Self.strings(row["items"]) == board.items.filter { DashSelection.lit(pick, $0) }.map(Self.name))
            #expect(Self.strings(row["counts"]) == board.columns.map { DashSelection.countText(pick, $0) })
        }
    }

    @Test
    func aClickSelectsAndASecondClickClears() {
        for row in Self.cases["toggle"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            #expect(Self.pick(parts[2]) == DashSelection.toggle(Self.pick(parts[0]), Self.pick(parts[1])!))
        }
    }

    @Test
    func enterOpensOnlyACardOrARelease() {
        for row in Self.cases["open"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            #expect(parts[1].stringValue.map(Self.key) == DashSelection.openable(Self.pick(parts[0])))
        }
    }

    @Test
    func theWindowRollsBackAndNeverPastToday() {
        for row in Self.cases["roll"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            #expect(OfficeDashboard.roll(Self.int(parts[0]), Self.int(parts[1])) == Self.int(parts[2]))
        }

        for row in Self.cases["forward"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            let forward = DashSelection.keys(Self.board(.week, Self.int(parts[0]))).first { $0.key == "→" }
            #expect(forward?.tone.rawValue == parts[1].stringValue)
        }
    }

    @Test
    func theSessionsThatNeedTheOwnerWaitNewestFirst() {
        let sessions = (Self.cases["sessions"]?.arrayValue ?? []).map { session in
            LiveSession(
                id: session["id"]?.stringValue ?? "",
                name: session["name"]?.stringValue ?? "",
                activity: TerminalActivity(rawValue: Self.camel(session["activity"]?.stringValue ?? "")) ?? .idle,
                event: session["event"]?.stringValue.flatMap { TerminalEventKind(rawValue: Self.camel($0)) },
                detail: session["detail"]?.stringValue ?? "",
                since: session["since"]?.int64Value ?? 0)
        }

        let rows = DashWaiting.rows(sessions, Self.cases["waitingNow"]?.int64Value ?? 0)

        let expected = (Self.cases["waiting"]?.arrayValue ?? []).map { row -> String in
            (row.arrayValue ?? []).map { $0.stringValue ?? "" }.joined(separator: "|")
        }
        #expect(expected == rows.map { [$0.session, $0.sign.rawValue, $0.what, $0.meta].joined(separator: "|") })
        for row in Self.cases["ages"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            #expect(DashWaiting.age(parts[0].int64Value ?? 0) == parts[1].stringValue)
        }
    }

    /// "Waiting" in the cases is the raw value "waiting" of the Mac.
    private static func camel(_ name: String) -> String {
        name.prefix(1).lowercased() + name.dropFirst()
    }

    private static func name(_ item: DashItem) -> String {
        "\(item.key.environment):\(item.key.number)"
    }

    private static func key(_ name: String) -> PlanKey {
        let parts = name.split(separator: ":").map(String.init)
        return PlanKey(parts[0], Int(parts[1]) ?? -1)
    }

    private static func pick(_ node: JsonNode?) -> DashPick? {
        guard let text = node?.stringValue else {
            return nil
        }

        let parts = text.split(separator: ":", maxSplits: 1).map(String.init)
        switch parts[0] {
        case "item": return .ofItem(key(parts[1]))
        case "deck": return .ofDeck(parts[1])
        default: return .ofColumn(Int(parts[1]) ?? -1)
        }
    }

    private static func strings(_ node: JsonNode?) -> [String] {
        (node?.arrayValue ?? []).map { $0.stringValue ?? "" }
    }

    private static func pairs(_ node: JsonNode?) -> [String] {
        (node?.arrayValue ?? []).map { item in
            let parts = item.arrayValue ?? []
            return "\(parts[0].stringValue ?? "") \(int(parts[1]))"
        }
    }

    private static func int(_ node: JsonNode?) -> Int {
        Int(node?.int64Value ?? -1)
    }
}
