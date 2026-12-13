import Foundation
import Testing

@testable import AikoKit

/// The folders of cases that came with the horizons and the waves: office-waves, deck-move,
/// release-feed, board-step, deck-folder, office-consent, office-first-deck. The twins of
/// OfficeWavesCaseTests, DeckMoveCaseTests, ReleaseFeedCaseTests, BoardStepTests,
/// DeckFolderCaseTests, OfficeConsentCaseTests and OfficeFirstDeckCaseTests in Aiko.Core.Tests.
struct OfficeNewCaseTests {
    private static let now = OfficeMoment(2026, 12, 8, 12, 0)

    // ---- office-waves ----

    @Test
    func theWavesFollowTheCases() {
        let rows = SpecCases.json("office-waves")["cases"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            let name = row["name"]?.stringValue ?? ""
            var office = Self.wavesOffice()
            for step in row["steps"]?.arrayValue ?? [] {
                let parts = step.arrayValue ?? []
                let result = Self.wave(office, parts)
                #expect(parts.last?.stringValue == result.refusal.map { "\($0)" }, "\(name): \(step.toJsonString(escaping: .relaxed))")
                office = result.office
            }

            let waves = (row["waves"]?.arrayValue ?? []).map { wave -> String in
                let parts = wave.arrayValue ?? []
                return "\(Self.int(parts[0])):\(parts[1].stringValue ?? ""):\(parts[2].boolValue ?? false)"
            }
            #expect(waves == office.findRelease(1)?.waves.map { "\($0.id):\($0.name):\($0.live)" }, "\(name)")
            let cards = (row["cards"]?.arrayValue ?? []).map { "\(Self.int($0.arrayValue?[0])):\(Self.id($0.arrayValue?[1]))" }
            #expect(cards == office.cards.sorted { $0.number < $1.number }.map { "\($0.number):\(Self.text($0.wave))" }, "\(name)")
            let groups = (row["groups"]?.arrayValue ?? []).map { "\(Self.id($0.arrayValue?[0])):\(Self.list($0.arrayValue?[1]))" }
            #expect(groups == OfficeWaves.groups(office, 1).map { "\(Self.text($0.wave?.id)):\($0.cards.map(\.number).sorted())" }, "\(name)")
        }
    }

    private static func wave(_ office: OfficeData, _ step: [JsonNode]) -> OfficeResult {
        let who = actor(step[step.count - 2].stringValue)
        switch step[0].stringValue {
        case "add": return OfficeWaves.add(office, 1, step[1].stringValue ?? "", who)
        case "addTo": return OfficeWaves.add(office, int(step[1]), step[2].stringValue ?? "", who)
        case "rename": return OfficeWaves.rename(office, 1, int(step[1]), step[2].stringValue ?? "", who)
        case "delete": return OfficeWaves.delete(office, 1, int(step[1]), who)
        case "live": return OfficeWaves.setLive(office, 1, int(step[1]), step[2].boolValue ?? false, now, who)
        case "put": return OfficeWaves.put(office, int(step[1]), maybe(step[2]))
        case "release": return OfficeCards.setRelease(office, int(step[1]), maybe(step[2]), who)
        default:
            Issue.record("Unknown step \(step[0].stringValue ?? "")")
            return OfficeResult(office)
        }
    }

    private static func wavesOffice() -> OfficeData {
        var office = OfficeData()
        office.decks = [OfficeDeck(code: "AIKO", name: "Aiko")]
        office.releases = [
            OfficeRelease(number: 1, deck: "AIKO", name: "Studios"),
            OfficeRelease(number: 2, deck: "AIKO", name: "Old").with { $0.shippedAt = now.adding(days: -30) },
        ]
        office.cards = (1...4).map { number in card(number, "AIKO", release: number <= 3 ? 1 : nil) }
        return office
    }

    // ---- deck-move ----

    @Test
    func theDeckMovesAsTheCasesSay() {
        let rows = SpecCases.json("deck-move")["cases"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            let name = row["name"]?.stringValue ?? ""
            let result = OfficeDeckMove.move(
                Self.from(), Self.to(taken: row["taken"]?.boolValue ?? false), row["deck"]?.stringValue ?? "", Self.actor(row["actor"]?.stringValue))

            #expect(row["refusal"]?.stringValue == result.refusal.map { "\($0)" }, "\(name)")
            #expect(Self.texts(row["fromDecks"]) == result.from.office.decks.map(\.code), "\(name)")
            #expect(Self.list(row["fromReleases"]) == result.from.office.releases.map(\.number), "\(name)")
            #expect(Self.list(row["fromArchive"]) == result.from.archive.cards.map(\.number), "\(name)")
            #expect(Self.int(row["fromSessions"]) == result.from.office.sessions.count, "\(name)")
            let left = (row["fromCards"]?.arrayValue ?? []).map { "\(Self.int($0.arrayValue?[0])):\(Self.list($0.arrayValue?[1]))" }
            #expect(left == result.from.office.cards.map { "\($0.number):\($0.blocks)" }, "\(name)")
            #expect(Self.texts(row["toDecks"]) == result.to.office.decks.map(\.code), "\(name)")
            #expect(Self.list(row["toReleases"]) == result.to.office.releases.map(\.number), "\(name)")
            #expect(Self.placed(row["toCards"]) == result.to.office.cards.map(Self.place), "\(name)")
            #expect(Self.placed(row["toArchive"]) == result.to.archive.cards.map(Self.place), "\(name)")
            #expect(Self.list(row["next"]) == [result.to.office.firstFreeCard, result.to.office.firstFreeRelease], "\(name)")
            let numbers = (row["numbers"]?.arrayValue ?? []).map { Self.list($0) }
            #expect(numbers == result.cards.sorted { $0.key < $1.key }.map { [$0.key, $0.value] }, "\(name)")

            // What a card carries comes along whole: comments and the repeat.
            if result.done {
                let card = result.to.office.findCard(result.cards[5] ?? -1)
                #expect(card?.comments.map(\.body) == ["first"], "\(name)")
                #expect(card?.repeats == .weekly, "\(name)")
            }
        }
    }

    @Test
    func theAgentMovesADeckOnTheOwnersWordAndReadsTheNewNumbers() {
        func call(_ to: String, _ asked: Bool) -> String {
            #"{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"office_deck_move","arguments":{"deck":"CO","to":"\#(to)","ownerAsked":\#(asked)}}}"#
        }
        let decks = [OfficeRouteEnvironment("Personal", ["AIKO"]), OfficeRouteEnvironment("Work", ["CO", "KL"])]

        #expect(OfficeServer.moveTarget(call("Personal", true)) == "Personal")
        #expect(OfficeServer.moveTarget(#"{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"office_decks","arguments":{}}}"#) == nil)
        #expect(OfficeServer.moveSource(call("Personal", true), decks) == "Work")

        let moved = OfficeServer.answerMove(call("Personal", true), Self.from(), "Work", Self.to(taken: false), "Personal")
        let content = JsonNode.parse(moved.line ?? "")?["result"]?["content"]?.arrayValue ?? []
        let text = content.first?["text"]?.stringValue ?? ""
        #expect(text.contains("Moved deck CO · Career from Work to Personal. Cards: 3, releases: 1."))
        #expect(text.contains("CO-5 → CO-12"))
        #expect(moved.from.office.findDeck("CO") == nil)
        #expect(moved.to.office.findDeck("CO") != nil)

        let alone = OfficeServer.answerMove(call("Personal", false), Self.from(), "Work", Self.to(taken: false), "Personal")
        #expect(alone.line?.contains(#""isError":true"#) == true)
        #expect(alone.to.office.findDeck("CO") == nil)

        let same = OfficeServer.answerMove(call("Work", true), Self.from(), "Work", Self.from(), "Work")
        #expect(same.line?.contains("already in the environment Work") == true)
    }

    /// A card half way into the archive is in both files: it moves once, as its Office copy.
    @Test
    func aCardInBothFilesMovesOnce() {
        var book = Self.from()
        book.archive.cards.append(Self.card(6, "CO").with { $0.archivedAt = Self.now })

        let result = OfficeDeckMove.move(book, Self.to(taken: false), "CO", .owner)

        #expect(result.cards.count == 3)
        #expect(result.to.office.cards.filter { $0.title == "Card 6" }.count == 1)
        #expect(!result.to.archive.cards.contains { $0.title == "Card 6" })
    }

    /// A card of another deck in a release of the deck that moves lets go of the release.
    @Test
    func aCardThatStaysLetsGoOfAReleaseThatMoved() {
        var book = Self.from()
        book.office.cards = book.office.cards.map { card in
            card.number != 9 ? card : card.with {
                $0.release = 2
                $0.wave = 1
                $0.criterion = 1
            }
        }

        let left = OfficeDeckMove.move(book, Self.to(taken: false), "CO", .owner).from.office.findCard(9)

        #expect(left != nil && left?.release == nil && left?.wave == nil && left?.criterion == nil)
    }

    private static func place(_ card: OfficeCard) -> String {
        "\(card.number):\(text(card.release)):\(text(card.wave)):\(card.blocks)"
    }

    private static func placed(_ node: JsonNode?) -> [String] {
        (node?.arrayValue ?? []).map { row in
            let parts = row.arrayValue ?? []
            return "\(int(parts[0])):\(id(parts[1])):\(id(parts[2])):\(list(parts[3]))"
        }
    }

    private static func from() -> OfficeBook {
        var office = OfficeData()
        office.nextCard = 10
        office.nextRelease = 4
        office.decks = [OfficeDeck(code: "CO", name: "Career"), OfficeDeck(code: "KL", name: "Kodiaks")]
        office.releases = [
            OfficeRelease(number: 2, deck: "CO", name: "Next step").with { $0.waves = [ReleaseWave(id: 1, name: "CV")] },
            OfficeRelease(number: 3, deck: "KL", name: "Plan"),
        ]
        office.cards = [
            card(5, "CO", release: 2, wave: 1, blocks: [6]).with {
                $0.repeats = .weekly
                $0.comments = [OfficeComment(at: now, author: "agent", body: "first")]
            },
            card(6, "CO", blocks: [9]),
            card(9, "KL", blocks: [5]),
        ]
        office.sessions = [SessionLink(session: "a", deck: "CO", since: now), SessionLink(session: "b", deck: "KL", since: now)]
        return OfficeBook(office, OfficeArchive(cards: [card(7, "CO", release: 2).with { $0.archivedAt = now }]))
    }

    private static func to(taken: Bool) -> OfficeBook {
        var office = OfficeData()
        office.nextCard = 12
        office.nextRelease = 5
        office.decks = [OfficeDeck(code: "AIKO", name: "Aiko")] + (taken ? [OfficeDeck(code: "CO", name: "Other")] : [])
        office.releases = [OfficeRelease(number: 4, deck: "AIKO", name: "Cards")]
        office.cards = [card(10, "AIKO", release: 4)]
        return OfficeBook(office, .empty)
    }

    private static func card(_ number: Int, _ deck: String, release: Int? = nil, wave: Int? = nil, blocks: [Int] = []) -> OfficeCard {
        OfficeCard(number: number, deck: deck, title: "Card \(number)", created: now).with {
            $0.release = release
            $0.wave = wave
            $0.blocks = blocks
        }
    }

    // ---- release-feed ----

    @Test
    func aFeedListsTheDoneCardsOfTheReleaseAndMakesTheDraft() {
        let cases = SpecCases.json("release-feed")
        let office = OfficeRuleCaseTests.readOffice(cases["office"])
        let offset = OfficeMoment.parse("2026-01-01T00:00:00" + (cases["offset"]?.stringValue ?? "+00:00"))?.offsetMinutes ?? 0
        for want in cases["feeds"]?.arrayValue ?? [] {
            let number = Self.int(want["release"])
            let lines = ReleaseFeed.lines(office, number, offsetMinutes: offset)

            let expected = (want["lines"]?.arrayValue ?? []).map { line -> FeedLine in
                let parts = line.arrayValue ?? []
                return FeedLine(
                    card: Self.int(parts[0]), day: MemoryFile.day(parts[1].stringValue ?? "") ?? DateOnly(1, 1, 1),
                    title: parts[2].stringValue ?? "", changed: parts[3].stringValue)
            }
            #expect(lines == expected, "\(number)")
            #expect(ReleaseFeed.draft(office.findRelease(number)?.name ?? "", lines) == want["draft"]?.stringValue, "\(number)")
        }
    }

    // ---- board-step ----

    @Test
    func aStepTakesTheRowOfTheCases() {
        for row in SpecCases.json("board-step")["neighbor"]?.arrayValue ?? [] {
            let next = BoardStep.neighbor(Self.texts(row["order"]), row["current"]?.stringValue, Self.int(row["step"]))
            #expect(next == row["expect"]?.stringValue, "\(row["name"]?.stringValue ?? "")")
        }
    }

    @Test
    func onThePlanTheLastCardOfTodayLeadsToTomorrow() {
        let board = OfficePlan.board([PlanOffice("Aiko", Self.stepOffice())], .day, DateOnly(2026, 12, 7))

        #expect(BoardStep.plan(board, nil, 1) { _ in true } == .ofCard(PlanKey("Aiko", 1)))
        #expect(BoardStep.plan(board, .ofCard(PlanKey("Aiko", 2)), 1) { _ in true } == .ofCard(PlanKey("Aiko", 3)))
        #expect(BoardStep.plan(board, .ofColumn(0), -1) { _ in true } == .ofCard(PlanKey("Aiko", 3)))
    }

    @Test
    func onADeckASelectedReleaseLeadsIntoItsFirstCard() {
        guard let board = OfficeBoard.board(Self.stepOffice(), "AIKO", DateOnly(2026, 12, 7)) else {
            Issue.record("no board")
            return
        }

        #expect(BoardStep.deck(board, .ofRelease(7), 1) == .ofCard(1))
        #expect(BoardStep.deck(board, .ofRelease(7), -1) == .ofCard(1))
        #expect(BoardStep.deck(board, .ofCard(3), 1) == .ofCard(3))
    }

    private static func stepOffice() -> OfficeData {
        var office = OfficeData()
        office.decks = [OfficeDeck(code: "AIKO", name: "Aiko")]
        office.releases = [OfficeRelease(number: 7, deck: "AIKO", name: "Nori")]
        office.cards = [
            card(1, "AIKO", release: 7).with { $0.when = .today },
            card(2, "AIKO").with {
                $0.when = .today
                $0.order = 1
            },
            card(3, "AIKO").with { $0.when = .tomorrow },
        ]
        return office
    }

    // ---- deck-folder ----

    @Test
    func aFolderAndASessionFindTheDeckOfTheCases() {
        let cases = SpecCases.json("deck-folder")
        var office = OfficeData()
        office.decks = (cases["decks"]?.arrayValue ?? []).map { deck in
            OfficeDeck(code: deck["code"]?.stringValue ?? "", name: deck["name"]?.stringValue ?? "").with { $0.folders = Self.texts(deck["folders"]) }
        }

        for row in cases["start"]?.arrayValue ?? [] {
            let folder = OfficeRefs.sessionFolder(office, row.arrayValue?[0].stringValue, cases["office"]?.stringValue ?? "")
            #expect(folder == row.arrayValue?[1].stringValue)
        }

        for row in cases["of"]?.arrayValue ?? [] {
            #expect(OfficeRefs.deckOfFolder(office, row.arrayValue?[0].stringValue)?.code == row.arrayValue?[1].stringValue)
        }
    }

    // ---- office-consent ----

    @Test
    func everyRowGivesItsOfficesAndAnswer() {
        let home = #"C:\Users\me"#
        for row in SpecCases.json("office-consent")["rows"]?.arrayValue ?? [] {
            let name = row["name"]?.stringValue ?? ""
            let before = Self.settings(row["before"])
            let after: EnvironmentSettings
            switch row["do"]?.stringValue {
            case "ensure": after = OfficeFolders.ensure(before, .windows, home).settings
            case "answer": after = OfficeConsent.answer(before, row["yes"]?.boolValue ?? false, .windows, home)
            case "turn":
                after = OfficeConsent.turn(before, row["environment"]?.stringValue ?? "", row["on"]?.boolValue ?? false, .windows, home)
            default: after = OfficeConsent.migrate(before) { Self.texts(row["holdsWork"]).contains($0) }.settings
            }

            let want = row["after"]
            #expect(want?["wanted"]?.boolValue == after.officeWanted, "\(name)")
            let environments = want?["environments"]?.arrayValue ?? []
            #expect(environments.map { $0["folder"]?.stringValue } == after.environments.map(\.officeFolder), "\(name)")
            #expect(environments.map { $0["parked"]?.stringValue } == after.environments.map(\.officeParked), "\(name)")
            #expect(environments.map { Self.texts($0["projects"]) } == after.environments.map(\.projectFolders), "\(name)")
            #expect(row["opens"]?.boolValue == OfficeConsent.opensOnStart(after), "\(name)")

            // What is written reads back the same.
            let read = EnvironmentSettings.fromJson(after.toJson())
            #expect(read.officeWanted == after.officeWanted, "\(name)")
            #expect(read.environments.map(\.officeParked) == after.environments.map(\.officeParked), "\(name)")
        }
    }

    private static func settings(_ node: JsonNode?) -> EnvironmentSettings {
        var settings = EnvironmentSettings((node?["environments"]?.arrayValue ?? []).map { row in
            var environment = AikoEnvironment(
                row["name"]?.stringValue ?? "", [row["config"]?.stringValue ?? ""], customCommand: row["command"]?.stringValue,
                projectFolders: texts(row["projects"]), officeFolder: row["folder"]?.stringValue)
            environment.officeParked = row["parked"]?.stringValue
            return environment
        })
        settings.officeWanted = node?["wanted"]?.boolValue
        return settings
    }

    // ---- office-first-deck ----

    @Test
    func everyRowSaysWhetherTheOfficeHasNoDeck() {
        for row in SpecCases.json("office-first-deck")["rows"]?.arrayValue ?? [] {
            let offices = (row["decks"]?.arrayValue ?? []).map { count -> OfficeData in
                var office = OfficeData()
                office.decks = (0..<Self.int(count)).map { OfficeDeck(code: "D\($0 + 1)", name: "Deck \($0 + 1)") }
                return office
            }
            #expect(row["noDecks"]?.boolValue == OfficeDecks.noneIn(offices), "\(row["name"]?.stringValue ?? "")")
        }

        #expect(OfficeDecks.newDeckPair.key == InputMap.key(.new))
    }

    // ---- no folder of its own ----

    @Test
    func cardsGoByTheRowThenTheOwnerOrderThenTheNumber() {
        let cards = [
            Self.card(5, "AIKO"),
            Self.card(3, "AIKO").with {
                $0.when = .today
                $0.order = 2
            },
            Self.card(9, "AIKO").with {
                $0.when = .today
                $0.order = 1
            },
            Self.card(1, "AIKO").with {
                $0.when = .today
                $0.order = 1
            },
        ]
        #expect(cards.inRow().map(\.number) == [1, 9, 3, 5])
    }

    // ---- helpers ----

    private static func actor(_ text: String?) -> OfficeActor {
        switch text {
        case "owner": return .owner
        case "asked": return .agentOnRequest
        default: return .agent
        }
    }

    private static func texts(_ node: JsonNode?) -> [String] { (node?.arrayValue ?? []).compactMap(\.stringValue) }

    private static func list(_ node: JsonNode?) -> [Int] { (node?.arrayValue ?? []).map { int($0) } }

    private static func int(_ node: JsonNode?) -> Int { Int(node?.int64Value ?? -1) }

    private static func maybe(_ node: JsonNode?) -> Int? { node?.int64Value.map { Int($0) } }

    private static func id(_ node: JsonNode?) -> String { text(maybe(node)) }

    private static func text(_ number: Int?) -> String { number.map(String.init) ?? "" }
}
