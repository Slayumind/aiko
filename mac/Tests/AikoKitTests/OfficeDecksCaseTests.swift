import Foundation
import Testing

@testable import AikoKit

/// The register of decks and the deck screen by the rows of spec/cases/office-decks (D-554): the
/// counts and «сейчас», the summary, the groups with the shipped releases folded, where a dragged
/// card lands, the selection, Esc and the keys lines. The twin of OfficeDecksCaseTests.cs.
struct OfficeDecksCaseTests {
    private static var cases: JsonObject { SpecCases.json("office-decks") }

    private static var today: DateOnly { MemoryFile.day(cases["today"]?.stringValue ?? "") ?? DateOnly(1, 1, 1) }

    private static func offices() -> [PlanOffice] {
        (cases["offices"]?.arrayValue ?? []).map {
            PlanOffice($0["environment"]?.stringValue ?? "", OfficeRuleCaseTests.readOffice($0["office"]))
        }
    }

    private static func board() -> DeckBoard {
        OfficeBoard.board(offices()[0].office, cases["board"]?["deck"]?.stringValue ?? "", today)!
    }

    @Test
    func theRegisterCountsEveryDeckAndNamesItsReleaseOfThisMonth() {
        let register = OfficeDecks.register(Self.offices(), Self.today)
        let expected = Self.cases["register"]?.arrayValue ?? []

        #expect(expected.map { $0["environment"]?.stringValue ?? "" } == register.environments.map(\.environment))
        for (want, environment) in zip(expected, register.environments) {
            let decks = want["decks"]?.arrayValue ?? []
            #expect(decks.count == environment.decks.count)
            for (deck, line) in zip(decks, environment.decks) {
                let name = deck["code"]?.stringValue ?? ""
                #expect(name == line.deck.code)
                #expect((deck["counts"]?.arrayValue ?? []).map { Self.int($0) } == line.counts, "\(name)")
                #expect(Self.numbers(deck["releases"]) == line.releases.map { Optional($0.number) }, "\(name)")
                #expect(Self.int(deck["shipped"]) == line.shipped, "\(name)")
                #expect(Self.maybe(deck["now"]) == line.now?.number, "\(name)")
                #expect(Self.int(deck["ticked"]) == line.ticked, "\(name)")
                #expect(Self.int(deck["criteria"]) == line.criteria, "\(name)")
                let bar = (deck["bar"]?.arrayValue ?? []).map { block -> String in
                    let parts = block.arrayValue ?? []
                    return "\(parts[0].stringValue ?? "nil") \(Self.int(parts[1])) \(Self.int(parts[2]))"
                }
                #expect(bar == line.bar.map { "\($0.group ?? "nil") \($0.width) \($0.level)" }, "\(name)")
            }
        }
    }

    @Test
    func theRegisterCountsItsDecks() {
        let register = OfficeDecks.register(Self.offices(), Self.today)
        #expect(Self.int(Self.cases["summary"]?["count"]) == register.count)
    }

    @Test
    func aDeckGroupsItsCardsByReleaseAndFoldsTheShippedOnesInDone() {
        let expected = Self.cases["board"]
        let board = Self.board()

        let columns = expected?["columns"]?.arrayValue ?? []
        #expect(columns.count == board.columns.count)
        for (want, column) in zip(columns, board.columns) {
            #expect(want["when"]?.stringValue == column.when.rawValue)
            let groups = (want["groups"]?.arrayValue ?? []).map { group -> String in
                let parts = group.arrayValue ?? []
                return "\(Self.maybe(parts[0]).map { String($0) } ?? ""):\(Self.numbers(parts[1]).map { "\($0!)" }.joined(separator: ","))"
            }
            #expect(groups == column.groups.map { group in
                "\(group.release.map { String($0.number) } ?? ""):\(group.cards.map { "\($0.card.number)" }.joined(separator: ","))"
            })
            let shipped = (want["shipped"]?.arrayValue ?? []).map { "\(Self.int(Self.at($0, 0))) \(Self.int(Self.at($0, 1)))" }
            #expect(shipped == column.shipped.map { "\($0.release.number) \($0.cards)" })
            #expect(Self.int(want["count"]) == column.count)
            #expect(Self.int(want["total"]) == column.total)
        }

        #expect(Self.int(expected?["total"]) == board.total)
        #expect(Self.numbers(expected?["releases"]) == board.releases.map { Optional($0.number) })
        #expect(Self.numbers(expected?["shippedReleases"]) == board.shipped.map { Optional($0.number) })
        let signs = expected?["signs"]?.objectValue ?? JsonObject()
        for name in signs.keys {
            #expect(board.find(Int(name) ?? -1)?.sign.rawValue == signs[name]?.stringValue)
        }

        let metas = expected?["meta"]?.objectValue ?? JsonObject()
        for name in metas.keys {
            #expect(board.find(Int(name) ?? -1)?.meta == metas[name]?.stringValue)
        }

        let groups = board.columns.flatMap(\.groups)
        let groupMetas = expected?["groupMeta"]?.objectValue ?? JsonObject()
        for name in groupMetas.keys {
            let group = groups.first { ($0.release.map { String($0.number) } ?? "null") == name }
            #expect(group?.meta == groupMetas[name]?.stringValue)
        }
    }

    @Test
    func aDraggedCardLandsAboveTheNextCardOfItsOwnGroup() {
        let board = Self.board()
        for row in Self.cases["before"]?.arrayValue ?? [] {
            let moved = board.find(Self.int(Self.at(row, 0)))!
            let before = OfficeBoard.before(board.columns[Self.int(Self.at(row, 1))], moved, Self.maybe(Self.at(row, 2)))
            #expect(Self.maybe(Self.at(row, 3)) == before, "\(row.toJsonString(escaping: .relaxed))")
        }

        for row in Self.cases["next"]?.arrayValue ?? [] {
            let next = board.columns[Self.int(Self.at(row, 0))].nextInGroup(board.find(Self.int(Self.at(row, 1)))!)
            #expect(Self.maybe(Self.at(row, 2)) == next, "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    @Test
    func aSelectionKeepsTheCardsAndDecksOfTheCasesBright() {
        let board = Self.board()
        let cards = board.columns.flatMap(\.cards)
        for row in Self.cases["lit"]?.arrayValue ?? [] {
            let pick = Self.pick(row["pick"])
            #expect(Self.numbers(row["cards"]) == cards.filter { DeckSelection.lit(pick, $0) }.map { Optional($0.card.number) })
        }

        let register = OfficeDecks.register(Self.offices(), Self.today)
        for row in Self.cases["litDecks"]?.arrayValue ?? [] {
            let parts = row["pick"]?.stringValue?.split(separator: ":").map(String.init) ?? []
            let pick = parts.count == 2 ? DeckId(parts[0], parts[1]) : nil
            let lit = register.decks.filter { DeckSelection.lit(pick, $0) }.map(\.deck.code)
            #expect((row["decks"]?.arrayValue ?? []).map { $0.stringValue ?? "" } == lit)
            #expect(pick == nil || register.find(pick)?.deck.code == lit.first)
        }

        for row in Self.cases["on"]?.arrayValue ?? [] {
            #expect(Self.at(row, 1)?.boolValue == DeckSelection.on(Self.pick(Self.at(row, 0)), board), "\(row.toJsonString(escaping: .relaxed))")
        }

        let head = board.columns[0].groups[0]
        #expect(DeckSelection.selected(.ofRelease(10), head))
        #expect(!DeckSelection.selected(.ofCard(10), head))
    }

    @Test
    func escClearsTheSelectionFirstAndThenGoesBackToTheRegister() {
        for row in Self.cases["escape"]?.arrayValue ?? [] {
            let escape = DeckSelection.escape(selected: Self.at(row, 0)?.boolValue ?? false, onDeck: Self.at(row, 1)?.boolValue ?? false)
            #expect(escape.rawValue == Self.at(row, 2)?.stringValue)
        }
    }

    @Test
    func theKeysLinesSayWhatTheKeysDoHere() {
        let keys = Self.cases["keys"]

        // The keys of the cases are those of Windows: Cmd on the Mac is Ctrl there.
        let windows = { (keys: [KeyPair]) in keys.map { $0.key.replacingOccurrences(of: "Cmd+", with: "Ctrl+") } }
        #expect(Self.strings(keys?["deck"]) == windows(DeckSelection.deckKeys(selected: false)))
        #expect(Self.strings(keys?["deckSelected"]) == windows(DeckSelection.deckKeys(selected: true)))
        #expect(DeckSelection.deckKeys(selected: false)[1].verb == Strings.planKeyScale)
        #expect(DeckSelection.deckKeys(selected: true)[5].verb == Strings.planKeyClear)
        #expect(DeckSelection.deckKeys(selected: false)[3].verb == Strings.keysNewRelease)
        #expect(DeckSelection.deckKeys(selected: false, area: true)[3].verb == Strings.keysNewGoal)
    }

    @Test
    func aPanelShowsTheFirstSentenceOfADescription() {
        for row in Self.cases["lead"]?.arrayValue ?? [] {
            #expect(OfficeDecks.lead(Self.at(row, 0)?.stringValue ?? "") == Self.at(row, 1)?.stringValue)
        }
    }

    @Test
    func aSecondClickOnTheSameThingClearsTheSelection() {
        #expect(DeckSelection.toggle(DeckPick.ofCard(1), .ofCard(1)) == nil)
        #expect(DeckSelection.toggle(DeckPick.ofCard(1), .ofRelease(1)) == .ofRelease(1))
        #expect(DeckSelection.toggle("AIKO", "AIKO") == nil)
        #expect(DeckSelection.toggle("AIKO", "FA") == "FA")
    }

    @Test
    func aDeckOfAnotherOfficeHasNoBoard() {
        #expect(OfficeBoard.board(Self.offices()[0].office, "GPA", Self.today) == nil)
    }

    @Test
    func aDeckByMonthsLaysItsReleasesAlongTheRowOfARelease() {
        let want = Self.cases["months"]
        let board = DeckMonths.board(Self.offices()[0].office, want?["deck"]?.stringValue ?? "", Self.today)
        let columns = want?["columns"]?.arrayValue ?? []

        #expect(columns.count == board.count)
        for (rows, column) in zip(columns, board) {
            let expected = (rows.arrayValue ?? []).map { row in (row.arrayValue ?? []).map { Self.int($0) } }
            #expect(expected == column.rows.map { [$0.release.number, $0.ticked, $0.criteria, $0.cardsDone, $0.cards] })
        }

        let bars = board.flatMap(\.rows).filter { !$0.bar.isEmpty }.map(\.release.number)
        #expect((want?["bars"]?.arrayValue ?? []).map { Self.int($0) } == bars)

        for row in want?["next"]?.arrayValue ?? [] {
            let next = board[Self.int(Self.at(row, 0))].next(Self.int(Self.at(row, 1)))
            #expect(Self.maybe(Self.at(row, 2)) == next, "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    /// ↑↓ on a deck by months go through its releases in reading order, the shipped ones last (D-595).
    @Test
    func arrowsOnADeckByMonthsStepThroughItsReleases() {
        let board = DeckMonths.board(Self.offices()[0].office, "AIKO", Self.today)

        #expect(BoardStep.months(board, nil, 1) == .ofRelease(12))
        #expect(BoardStep.months(board, .ofRelease(10), 1) == .ofRelease(11))
        #expect(BoardStep.months(board, nil, -1) == .ofRelease(13))
        #expect(BoardStep.months(board, .ofRelease(13), 1) == .ofRelease(13))
    }

    @Test
    func theColumnOfDecksWeighsEachDeckOnItsScreen() {
        let want = Self.cases["weights"]
        let plan = DeckWeights.ofPlan(OfficePlan.board(Self.offices(), .day, Self.today))
        #expect(Self.weights(want?["plan"]) == plan)
        #expect(DeckWeights.of(plan, DeckId("Aiko", "SL")) == DeckWeights.empty)

        for row in want?["spend"]?.arrayValue ?? [] {
            let spend = (row["spend"]?.objectValue?.members ?? []).map { (Self.deck($0.key), $0.value.doubleValue ?? 0) }
            #expect(Self.weights(row["shares"]) == DeckWeights.ofSpend(Dictionary(uniqueKeysWithValues: spend)))
        }
    }

    private static func deck(_ name: String) -> DeckId {
        let parts = name.split(separator: ":").map(String.init)
        return DeckId(parts[0], parts[1])
    }

    private static func weights(_ node: JsonNode?) -> [DeckId: String] {
        Dictionary(uniqueKeysWithValues: (node?.objectValue?.members ?? []).map { (deck($0.key), $0.value.stringValue ?? "") })
    }

    private static func pick(_ node: JsonNode?) -> DeckPick? {
        let parts = (node?.stringValue ?? "").split(separator: ":").map(String.init)
        guard parts.count == 2, let number = Int(parts[1]) else {
            return nil
        }

        return parts[0] == "card" ? .ofCard(number) : .ofRelease(number)
    }

    private static func at(_ node: JsonNode, _ index: Int) -> JsonNode? {
        node.arrayValue.flatMap { index < $0.count ? $0[index] : nil }
    }

    private static func strings(_ node: JsonNode?) -> [String] {
        (node?.arrayValue ?? []).map { $0.stringValue ?? "" }
    }

    private static func numbers(_ node: JsonNode?) -> [Int?] {
        (node?.arrayValue ?? []).map { maybe($0) }
    }

    private static func int(_ node: JsonNode?) -> Int {
        Int(node?.int64Value ?? -1)
    }

    private static func maybe(_ node: JsonNode?) -> Int? {
        node?.int64Value.map { Int($0) }
    }
}
