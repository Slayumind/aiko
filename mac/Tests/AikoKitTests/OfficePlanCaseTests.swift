import Foundation
import Testing

@testable import AikoKit

/// The Plan by the rows of spec/cases/office-plan: the boards of both scales, the selection, the
/// change of scale and the moves of a drag. The twin of OfficePlanCaseTests.cs.
struct OfficePlanCaseTests {
    private static var cases: JsonObject { SpecCases.json("office-plan") }

    private static var today: DateOnly { MemoryFile.day(cases["today"]?.stringValue ?? "") ?? DateOnly(1, 1, 1) }

    private static func offices() -> [PlanOffice] {
        (cases["offices"]?.arrayValue ?? []).map {
            PlanOffice($0["environment"]?.stringValue ?? "", OfficeRuleCaseTests.readOffice($0["office"]))
        }
    }

    private static func board(_ scale: PlanScale) -> PlanBoard {
        OfficePlan.board(offices(), scale, today)
    }

    @Test(arguments: [(PlanScale.day, "day"), (PlanScale.month, "month")])
    func aBoardHasTheDecksColumnsAndBarsOfTheCases(_ scale: PlanScale, _ key: String) {
        let expected = Self.cases[key]
        let board = Self.board(scale)

        #expect(Self.strings(expected?["decks"]) == board.decks)
        let columns = expected?["columns"]?.arrayValue ?? []
        #expect(columns.count == board.columns.count)
        for (want, column) in zip(columns, board.columns) {
            #expect(Self.strings(want["rows"]) == column.rows.map(Self.name))
            #expect(Self.int(want["count"]) == column.count)
            #expect(Self.int(want["done"]) == column.done)
            #expect(Self.maybe(want["norm"]) == column.norm)
            #expect(want["over"]?.boolValue == column.over)
            let bar = (want["bar"]?.arrayValue ?? []).map { block -> String in
                let parts = block.arrayValue ?? []
                return "\(parts[0].stringValue ?? "nil") \(Self.int(parts[1])) \(Self.int(parts[2]))"
            }
            #expect(bar == column.bar.map { "\($0.group ?? "nil") \($0.width) \($0.level)" })
        }
    }

    @Test
    func theDayHasTheNormOfBothEnvironmentsAndTheSignsOfItsCards() {
        let expected = Self.cases["day"]
        let board = Self.board(.day)

        #expect(Self.int(expected?["norm"]) == board.norm)
        let signs = expected?["signs"]?.objectValue ?? JsonObject()
        for name in signs.keys {
            #expect(board.rows.first { Self.name($0) == name }?.sign?.rawValue == signs[name]?.stringValue)
        }
    }

    @Test
    func theMonthShowsTheGoalsOfThisMonthWithoutSigns() {
        let expected = Self.cases["month"]
        let board = Self.board(.month)

        #expect(Self.strings(expected?["goalRows"]) == board.rows.filter(\.goal).map(Self.name))
        #expect(board.rows.allSatisfy { $0.sign == nil })
    }

    @Test
    func aSelectionKeepsTheRowsOfTheCasesBright() {
        for row in Self.cases["lit"]?.arrayValue ?? [] {
            let scale = PlanScale(rawValue: row["scale"]?.stringValue ?? "") ?? .day
            let pick = Self.pick(row["pick"])
            let lit = Self.board(scale).rows.filter { PlanSelection.lit(pick, $0, scale) }.map(Self.name)
            #expect(Self.strings(row["rows"]) == lit, "\(row.toJsonString(escaping: .relaxed))")
            let heads = Self.board(scale).columns.flatMap { column in
                column.groups.filter { PlanSelection.lit(pick, $0, scale) }.map { "\(column.index):\($0.deck)" }
            }
            #expect(Self.strings(row["heads"]) == heads, "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    @Test
    func aDivisionIsBrightWhenARowItStandsForIsLit() {
        let board = Self.board(.day)
        let today = board.columns[0]
        let pick = PlanPick.ofDeck("GPA")

        #expect(today.bar.map { PlanSelection.lit(pick, today, $0, .day) } == [false, false, true, false, true])
    }

    /// A picked row keeps every bar bright (Cyberlution): the bars say where the row can go by
    /// Shift+arrows, so they never go dark under the veil of the rows.
    @Test
    func aPickedRowKeepsEveryDivisionBright() {
        for scale in [PlanScale.day, .month] {
            let board = Self.board(scale)
            let pick = PlanSelection.ofRow(board.rows[0], scale)
            for column in board.columns {
                #expect(column.bar.allSatisfy { PlanSelection.lit(pick, column, $0, scale) })
            }
        }
    }

    @Test
    func theMonthScaleSelectsTheReleaseOfACard() {
        let day = Self.board(.day)
        for row in Self.cases["rescale"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            #expect(Self.pick(parts[1]) == PlanSelection.rescale(Self.pick(parts[0]), day), "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    @Test
    func aDroppedRowLandsAboveTheNextRowOfItsEnvironment() {
        let day = Self.board(.day)
        for row in Self.cases["before"]?.arrayValue ?? [] {
            let column = day.columns[Self.int(row["column"])]
            let letGo = row["letGo"]?.stringValue.map(Self.key)
            let before = OfficePlan.before(column, Self.key(row["moved"]?.stringValue ?? ""), letGo)
            #expect(Self.maybe(row["before"]) == before, "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    @Test
    func aDragChangesTheDayOfACardOrTheMonthOfARelease() {
        let offices = Self.offices()
        for row in Self.cases["moves"]?.arrayValue ?? [] {
            let office = offices.first { $0.environment == row["environment"]?.stringValue }!.office
            let number = Self.int(row["number"])
            let scale = PlanScale(rawValue: row["scale"]?.stringValue ?? "") ?? .day
            let result = OfficePlan.move(office, scale, number, Self.int(row["column"]), OfficeMoment(Self.today.year, Self.today.month, Self.today.day, 10, 0))

            #expect(result.refusal == nil)
            if scale == .day {
                #expect(result.office.findCard(number)?.when.rawValue == row["when"]?.stringValue)
            } else {
                #expect(result.office.findRelease(number)?.month == row["month"]?.stringValue)
            }
        }
    }

    @Test
    func aSecondClickOnTheSameThingClearsTheSelection() {
        let deck = PlanPick.ofDeck("SL")

        #expect(PlanSelection.toggle(deck, .ofDeck("SL")) == nil)
        #expect(PlanSelection.toggle(deck, .ofColumn(1)) == .ofColumn(1))
        #expect(PlanSelection.toggle(nil, deck) == deck)
    }

    @Test
    func enterIsOfferedOnlyWhereItOpensADeck() {
        let card = PlanKey("Aiko", 1)
        let deck = PlanPick.ofDeck("SL")
        let column = PlanPick.ofColumn(0)

        #expect(PlanSelection.work(.ofCard(card)) == card)
        #expect(PlanSelection.work(.ofRelease(card)) == card)
        #expect(PlanSelection.work(deck) == nil)
        #expect(PlanSelection.opens(deck) == "SL")
        #expect(PlanSelection.opens(column) == nil)
        #expect(PlanSelection.opens(.ofDeck("")) == nil)
        #expect(PlanSelection.opens(.ofCard(card)) == nil)
        #expect(PlanSelection.keys(.day, nil).map(\.key) == ["Tab", "Cmd+Shift+K"])
        #expect(PlanSelection.keys(.day, deck).map(\.key) == ["Tab", "Enter", "Esc", "Cmd+Shift+K"])
        #expect(PlanSelection.keys(.day, column).map(\.key) == ["Tab", "Esc", "Cmd+Shift+K"])
        #expect(PlanSelection.keys(.month, nil).map(\.key) == ["Tab", "R", "Cmd+Shift+K"])
        #expect(PlanSelection.keys(.month, deck).map(\.key) == ["Tab", "Enter", "R", "Esc", "Cmd+Shift+K"])
        #expect(PlanSelection.keys(.month, deck)[2].verb == Strings.keysNewRelease)
        #expect(PlanSelection.keys(.month, deck, goal: true)[2].verb == Strings.keysNewGoal)
    }

    @Test
    func aNewReleaseGoesToTheSelectedDeck() {
        let month = Self.board(.month)
        for row in Self.cases["newIn"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            #expect(parts[1].stringValue == PlanSelection.deckOf(Self.pick(parts[0]), month), "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    private static func name(_ row: PlanRow) -> String {
        "\(row.key.environment):\(row.key.number)"
    }

    private static func key(_ name: String) -> PlanKey {
        let parts = name.split(separator: ":").map(String.init)
        return PlanKey(parts[0], Int(parts[1]) ?? -1)
    }

    private static func pick(_ node: JsonNode?) -> PlanPick? {
        guard let text = node?.stringValue else {
            return nil
        }

        let parts = text.split(separator: ":", maxSplits: 1).map(String.init)
        switch parts[0] {
        case "card": return .ofCard(key(parts[1]))
        case "release": return .ofRelease(key(parts[1]))
        case "deck": return .ofDeck(parts[1])
        default: return .ofColumn(Int(parts[1]) ?? -1)
        }
    }

    private static func strings(_ node: JsonNode?) -> [String] {
        (node?.arrayValue ?? []).map { $0.stringValue ?? "" }
    }

    private static func int(_ node: JsonNode?) -> Int {
        Int(node?.int64Value ?? -1)
    }

    private static func maybe(_ node: JsonNode?) -> Int? {
        node?.int64Value.map { Int($0) }
    }
}
