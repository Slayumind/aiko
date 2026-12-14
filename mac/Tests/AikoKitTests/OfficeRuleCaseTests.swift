import Foundation
import Testing

@testable import AikoKit

/// The rules of the day, of the place of a card, of sessions, of the day plan and of ticks, from
/// spec/cases/office-day, office-place, office-sessions, office-day-plan, office-deck and the ticks
/// of office-release. A case is an Office as office.json writes it, one change and what must follow;
/// OfficeRuleCaseTests in Aiko.Core.Tests reads the same files the same way.
struct OfficeRuleCaseTests {
    static let now = OfficeMoment(2026, 11, 24, 10, 0, offsetMinutes: 60)

    @Test(arguments: [
        ("office-day", "cases"), ("office-place", "cases"), ("office-sessions", "cases"), ("office-day-plan", "cases"),
        ("office-release", "tick"),
        ("office-deck", "cases"),
    ])
    func aChangeGivesTheSameOfficeOnBothPlatforms(_ folder: String, _ key: String) {
        let rows = SpecCases.json(folder)[key]?.arrayValue ?? []

        #expect(!rows.isEmpty)
        for row in rows {
            Self.check(row, row["name"]?.stringValue ?? "")
        }
    }

    private struct Applied {
        let book: OfficeBook
        let refusal: OfficeRefusal?
        let count: Int
    }

    private static func check(_ row: JsonNode, _ name: String) {
        let change = row["do"] ?? .null
        let op = change["op"]?.stringValue ?? ""
        if op == "propose" {
            checkPlan(row, change, name)
            return
        }

        let before = OfficeBook(readOffice(row["office"]), row["archive"].map(readArchive) ?? .empty)
        if op == "nextCard" {
            let next = OfficeSessions.nextCard(before.office, int(change["release"]), text(change["session"]), skip: maybe(change["skip"]))
            #expect(maybe(row["next"]) == next?.number, "\(name)")
            return
        }

        if op == "holder" {
            let open = Set((change["open"]?.arrayValue ?? []).compactMap(\.stringValue))
            let kind: WorkKind = text(change["kind"]) == "Release" ? .release : .card
            let holder = OfficeSessions.holder(before.office, kind, int(change["number"]), open.contains)
            #expect(row["holder"]?.stringValue == holder?.session, "\(name)")
            return
        }

        if op == "panelStays" {
            let stays = OfficeSessions.panelStays(before.office, worked: change["worked"]?.stringValue, open: change["open"]?.stringValue)
            #expect(row["stays"]?.boolValue == stays, "\(name)")
            return
        }

        let applied = apply(op, change, before)
        let expected = row["refusal"]?.stringValue
        #expect(expected?.lowercased() == applied.refusal.map { "\($0)".lowercased() }, "\(name)")
        if let count = row["count"] {
            #expect(int(count) == applied.count, "\(name)")
        }

        if applied.refusal != nil {
            #expect(OfficeFile.write(before.office) == OfficeFile.write(applied.book.office), "\(name): a refusal changes nothing")
        }

        let office = JsonNode.parse(OfficeFile.write(applied.book.office)) ?? .null
        checkNumbered(row, "cards", office["cards"], name)
        checkNumbered(row, "releases", office["releases"], name)
        if let root = row["after"] {
            #expect(matches(root, office), "\(name): the Office")
        }

        if let sessions = row["sessions"] {
            #expect(matches(sessions, office["sessions"]), "\(name): sessions")
        }

        if let left = row["archived"] {
            #expect((left.arrayValue ?? []).map { int($0) } == applied.book.archive.cards.map(\.number), "\(name): archive")
        }
    }

    private static func apply(_ op: String, _ change: JsonNode, _ book: OfficeBook) -> Applied {
        let office = book.office
        let actor = self.actor(change["actor"]?.stringValue)
        let now = change["now"]?.stringValue.flatMap(OfficeMoment.parse) ?? Self.now
        let result: OfficeResult
        switch op {
        case "steps":
            var stepped = Applied(book: book, refusal: nil, count: 0)
            for step in change["steps"]?.arrayValue ?? [] {
                stepped = apply(step["op"]?.stringValue ?? "", step, stepped.book)
                if stepped.refusal != nil {
                    break
                }
            }

            return stepped
        case "roll":
            return Applied(book: OfficeBook(OfficeDay.roll(office, day(change["today"])), book.archive), refusal: nil, count: 0)
        case "keepOnly":
            let open = Set((change["sessions"]?.arrayValue ?? []).compactMap(\.stringValue))
            return Applied(book: OfficeBook(OfficeSessions.keepOnly(office, open), book.archive), refusal: nil, count: 0)
        case "restore":
            let restored = OfficeArchiving.restore(book, int(change["card"]))
            return Applied(book: restored.book, refusal: restored.refusal, count: 0)
        case "skip":
            result = OfficeDay.skip(office, int(change["card"]), day(change["today"]))
        case "setRepeat":
            result = OfficeDay.setRepeat(office, int(change["card"]), enumCase(change["repeat"]), day(change["today"]))
        case "move":
            result = OfficeCards.move(office, int(change["card"]), enumCase(change["when"]), now, before: maybe(change["before"]))
        case "step":
            result = OfficeDay.step(office, int(change["card"]), int(change["direction"]), now)
        case "drop":
            result = OfficeBoard.drop(office, int(change["card"]), enumCase(change["when"]), maybe(change["before"]), now)
        case "tick":
            result = OfficeReleases.tick(office, int(change["release"]), int(change["criterion"]), change["done"]?.boolValue ?? false, actor)
        case "addDeck":
            result = OfficeCards.addDeck(office, readDeck(change["deck"]), actor, elsewhere: change["elsewhere"]?.arrayValue.map { Set($0.compactMap(\.stringValue)) })
        case "editDeck":
            let edit = readDeck(change["change"], code: "X")
            result = OfficeCards.editDeck(office, text(change["code"]), actor) { deck in
                deck.with {
                    $0.code = edit.code
                    $0.name = edit.name
                    $0.kind = edit.kind
                    $0.icon = edit.icon
                    $0.color = edit.color
                    $0.description = edit.description
                }
            }
        case "linkToCard":
            result = OfficeSessions.linkToCard(office, text(change["session"]), int(change["card"]), now)
        case "take":
            result = OfficeSessions.take(office, text(change["session"]), int(change["card"]), now)
        case "follow":
            result = OfficeResult(OfficeSessions.follow(office, text(change["session"]), int(change["card"])))
        default:
            Issue.record("Unknown change \(op)")
            return Applied(book: book, refusal: nil, count: 0)
        }

        return Applied(book: OfficeBook(result.office, book.archive), refusal: result.refusal, count: result.count)
    }

    private static func checkPlan(_ row: JsonNode, _ change: JsonNode, _ name: String) {
        let offices = (row["offices"]?.arrayValue ?? []).map { item in
            DayPlanOffice(text(item["environment"]), readOffice(item["office"]), here: item["here"]?.boolValue ?? false)
        }

        let plan = OfficeDayPlan.propose(offices, day(change["today"]))

        let expected = row["plan"]
        #expect(int(expected?["norm"]) == plan.norm && int(expected?["taken"]) == plan.taken, "\(name)")
        let picks = (expected?["picks"]?.arrayValue ?? []).map { pick in
            let parts = pick.arrayValue ?? []
            return "\(parts[0].stringValue ?? "") \(int(parts[1])) \(parts[2].stringValue?.lowercased() ?? "")"
        }
        #expect(plan.picks.map { "\($0.environment) \($0.card.number) \("\($0.reason)".lowercased())" } == picks, "\(name)")
    }

    /// The cards (or releases) named by number in the case have the keys it gives.
    private static func checkNumbered(_ row: JsonNode, _ key: String, _ written: JsonNode?, _ name: String) {
        for member in row[key]?.objectValue?.members ?? [] {
            let found = (written?.arrayValue ?? []).first { $0["number"]?.int64Value.map(String.init) == member.key }
            #expect(found != nil && matches(member.value, found), "\(name): \(key) \(member.key)")
        }
    }

    /// The expected keys are in the written JSON with the same values; null means the key is not there.
    private static func matches(_ expected: JsonNode, _ actual: JsonNode?) -> Bool {
        switch expected {
        case .null:
            return actual == nil || actual == .null
        case .object(let object):
            guard let found = actual?.objectValue else { return false }
            return object.members.allSatisfy { matches($0.value, found[$0.key]) }
        case .array(let items):
            guard let list = actual?.arrayValue, list.count == items.count else { return false }
            return zip(items, list).allSatisfy { matches($0.0, $0.1) }
        case .number:
            return actual?.doubleValue != nil && actual?.doubleValue == expected.doubleValue
        default:
            return actual == expected
        }
    }

    static func readOffice(_ node: JsonNode?) -> OfficeData {
        let read = OfficeFile.readOffice(withCardDefaults(node?.objectValue ?? JsonObject()))
        #expect(!read.spoiled)
        return read.value
    }

    /// A deck as office.json writes it; an edit may leave out its code.
    private static func readDeck(_ node: JsonNode?, code: String = "") -> OfficeDeck {
        var deck = node?.objectValue ?? JsonObject()
        if deck["code"] == nil {
            deck["code"] = .string(code)
        }
        let office = JsonObject([("decks", .array([.object(deck)])), ("cards", .array([])), ("releases", .array([]))])
        return readOffice(.object(office)).decks[0]
    }

    static func readArchive(_ cards: JsonNode) -> OfficeArchive {
        let read = OfficeFile.readArchive(withCardDefaults(JsonObject([("cards", cards)])))
        #expect(!read.spoiled)
        return read.value
    }

    /// A card of a case may leave out its title and the moment it was made.
    private static func withCardDefaults(_ root: JsonObject) -> String {
        var root = root
        root["cards"] = .array((root["cards"]?.arrayValue ?? []).map { card in
            var object = card.objectValue ?? JsonObject()
            if object["title"] == nil {
                object["title"] = .string("Card \(int(object["number"]))")
            }
            if object["created"] == nil {
                object["created"] = .string("2026-11-01T09:00:00+01:00")
            }
            return .object(object)
        })
        return JsonNode.object(root).toJsonString()
    }

    private static func actor(_ text: String?) -> OfficeActor {
        switch text {
        case "Agent": return .agent
        case "AgentOnRequest": return .agentOnRequest
        default: return .owner
        }
    }

    private static func enumCase<T: RawRepresentable>(_ node: JsonNode?) -> T where T.RawValue == String {
        T(rawValue: node?.stringValue ?? "")!
    }

    private static func int(_ node: JsonNode?) -> Int {
        Int(node?.int64Value ?? -1)
    }

    private static func maybe(_ node: JsonNode?) -> Int? {
        node?.int64Value.map { Int($0) }
    }

    private static func text(_ node: JsonNode?) -> String {
        node?.stringValue ?? ""
    }

    private static func day(_ node: JsonNode?) -> DateOnly {
        MemoryFile.day(node?.stringValue ?? "") ?? DateOnly(1, 1, 1)
    }
}
