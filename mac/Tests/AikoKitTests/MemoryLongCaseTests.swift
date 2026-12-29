import Foundation
import Testing

@testable import AikoKit

/// The long-term memory by the rows of spec/cases/memory-long: what moves a fact there, how it
/// stands in the context and when a message brings it. The twin of MemoryLongCaseTests.cs.
struct MemoryLongCaseTests {
    static let start = DateOnly(2026, 11, 1)
    static let now = Date(timeIntervalSince1970: 1_796_126_400)

    private static var cases: JsonObject { SpecCases.json("memory-long") }

    @Test
    func theLongShelfHasItsPlaces() {
        for category in MemoryRules.categories {
            #expect(Self.cases["quotas"]?[MemoryRules.nameOf(category)]?.int64Value == Int64(MemoryRules.longQuota(category)))
        }

        #expect(MemoryRules.categories.map(MemoryRules.longQuota).reduce(0, +) == 67)
    }

    @Test
    func aFactMovesByTheRules() {
        let rows = Self.cases["changes"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            let name = Comment(rawValue: row["name"]?.stringValue ?? "")
            var memory = Self.filled(row)
            var reply = ""
            var outcome = ""
            for step in row["do"]?.arrayValue ?? [] {
                let day = MemoryFile.day(step["day"]?.stringValue ?? "") ?? Self.start
                if let asked = step["remember"] {
                    let edit = MemoryEdits.remember(memory, Self.request(asked), day)
                    (memory, reply) = (edit.memory, edit.reply)
                } else if let prompt = step["prompt"]?.stringValue {
                    memory = MemoryEdits.touchByPrompt(memory, prompt, day).memory
                } else {
                    let edit = Self.byHand(memory, step, day)
                    (memory, outcome) = (edit.memory, Self.word(edit.outcome))
                }

                // Every state goes through the file and comes back the same.
                #expect(MemoryFile.fromJson(memory.toJson()).memory.facts.map(Self.shown) == memory.facts.map(Self.shown), name)
            }

            if let expected = row["reply"]?.stringValue { #expect(reply == expected, name) }
            if let expected = row["replyStarts"]?.stringValue { #expect(reply.hasPrefix(expected), name) }
            if let expected = row["outcome"]?.stringValue { #expect(outcome == expected, name) }
            if let expected = row["after"]?.arrayValue { #expect(memory.facts.map(Self.shown) == expected.compactMap(\.stringValue), name) }
            if let expected = row["left"]?.int64Value { #expect(memory.facts.count == Int(expected), name) }
            if let expected = row["last"]?.stringValue { #expect(memory.facts.last.map(Self.shown) == expected, name) }
        }
    }

    @Test
    func aLongTermFactStandsWholeOrAsATitle() {
        for row in Self.cases["index"]?.arrayValue ?? [] {
            let fact = MemoryFact(
                "F1", MemoryRules.categoryOf(row["category"]?.stringValue) ?? .you, row["text"]?.stringValue ?? "",
                meaning: row["meaning"]?.stringValue ?? "",
                pinned: row["pinned"]?.boolValue ?? false,
                keys: Self.strings(row["keys"]),
                longTerm: true)
            #expect(MemoryPrompt.longTermLine(fact) == row["line"]?.stringValue)
        }
    }

    @Test
    func aMessageBringsTheFactsItNames() {
        for row in Self.cases["prompts"]?.arrayValue ?? [] {
            let name = Comment(rawValue: row["name"]?.stringValue ?? "")
            let facts = (row["facts"]?.arrayValue ?? []).compactMap(\.arrayValue).map { fact in
                let id = fact[0].stringValue ?? ""
                return MemoryFact(
                    id, .projects, "Makes " + id, keys: Self.strings(fact[2]), seen: Self.start, created: Self.start,
                    longTerm: fact[1].boolValue ?? false)
            }
            let json = MemoryFile(facts.count + 1, facts, []).toJson()
            var given: String?
            for step in row["steps"]?.arrayValue ?? [] {
                let session = step["session"]?.stringValue ?? ""
                if let source = step["start"]?.stringValue {
                    let started = MemoryBridge.onLongTermStart(
                        "{ \"session_id\": \"\(session)\", \"source\": \"\(source)\" }", json, given, Self.now)
                    given = started.given ?? given
                    continue
                }

                let answer = MemoryBridge.onPrompt(
                    "{ \"session_id\": \"\(session)\", \"prompt\": \"\(step["prompt"]?.stringValue ?? "")\" }",
                    json, DateOnly(2026, 12, 1), given: given, Self.now)
                given = answer.given ?? given
                let brought = facts.filter { answer.output?.contains("[\($0.id)] \($0.text)") == true }.map(\.id)
                #expect(brought == Self.strings(step["brings"]), name)
            }
        }
    }

    /// Every place taken by a fact of the full length and the longest title: the block still fits
    /// one hook output, and no fact is left out of it.
    @Test
    func aFullLongShelfFitsOneHookOutput() {
        let categories = MemoryRules.categories.flatMap { Array(repeating: $0, count: MemoryRules.longQuota($0)) }
        let facts = categories.enumerated().map { at, category in
            MemoryFact(
                MemoryFact.idFor(at + 1), category, Array(repeating: "lantern", count: 23).joined(separator: " "),
                keys: category == .work ? [] : ["Lantern", "Ember"], longTerm: true)
        }

        let text = MemoryBridge.longTermThatFits(MemoryFile(68, facts, [])) ?? ""

        #expect(text.utf16.count <= MemoryBridge.hookLimit)
        #expect(facts.allSatisfy { text.contains("[\($0.id)]") })
    }

    @Test
    func nothingLongTermGivesNoBlock() {
        #expect(MemoryBridge.onLongTermStart("{}", nil, nil, Self.now).output == nil)
    }

    @Test
    func thePageHasTheLongShelfFirstAndMarksWhatStandsOut() {
        let memory = MemoryFile(4, [
            MemoryFact("F1", .work, "a", longTerm: true),
            MemoryFact("F2", .work, "b", inferred: true, usefulDays: [Self.start, DateOnly(2026, 11, 2)]),
            MemoryFact("F3", .you, "c"),
            MemoryFact("F4", .you, "d", pinned: true, longTerm: true),
        ], [])

        let page = MemoryPage.from(memory)

        #expect(page.shelves.map(\.longTerm) == [true, false])
        #expect(page.longTerm.count == 2 && page.longTerm.capacity == 67)
        #expect(page.recent.count == 2 && page.recent.capacity == 42)
        let marks = Strings.memoryInferred + " · " + Strings.format(Strings.memoryUseful, 2, 3)
        #expect(page.recent.sections[1].facts[0].marks == marks)
        #expect(page.longTerm.sections[1].facts[0].marks.isEmpty)
        #expect(page.longTerm.sections[0].facts[0].marks == Strings.memoryPinned)
    }

    private static func filled(_ row: JsonNode) -> MemoryFile {
        guard let fill = row["fill"], let category = MemoryRules.categoryOf(fill["category"]?.stringValue),
              let count = fill["count"]?.int64Value else { return .empty }
        let facts = (1...Int(count)).map {
            MemoryFact(
                MemoryFact.idFor($0), category, "fact \($0)", seen: start, created: start,
                longTerm: fill["long"]?.boolValue ?? false)
        }
        return MemoryFile(facts.count + 1, facts, [])
    }

    private static func request(_ asked: JsonNode) -> MemoryRequest {
        MemoryRequest(
            id: asked["id"]?.stringValue,
            category: asked["category"]?.stringValue,
            text: asked["fact"]?.stringValue,
            pin: asked["pin"]?.boolValue,
            keys: asked["keys"].map(strings),
            source: asked["source"]?.stringValue)
    }

    private static func byHand(_ memory: MemoryFile, _ step: JsonNode, _ day: DateOnly) -> MemoryHandEdit {
        if let saved = step["save"]?.stringValue { return MemoryHand.save(memory, saved) }
        if let pinned = step["pin"]?.stringValue { return MemoryHand.pin(memory, pinned, step["on"]?.boolValue ?? false) }
        return MemoryHand.add(
            memory, MemoryRules.categoryOf(step["add"]?["category"]?.stringValue) ?? .you, step["add"]?["text"]?.stringValue, "", day)
    }

    private static func word(_ outcome: MemoryHandOutcome) -> String {
        let name = String(describing: outcome)
        return name.prefix(1).uppercased() + name.dropFirst()
    }

    private static func shown(_ fact: MemoryFact) -> String {
        fact.id + (fact.longTerm ? " long" : " recent \(fact.usefulDays.count)") + (fact.pinned ? " pinned" : "")
            + (fact.inferred ? " inferred" : "")
    }

    private static func strings(_ node: JsonNode?) -> [String] { (node?.arrayValue ?? []).compactMap(\.stringValue) }
}
