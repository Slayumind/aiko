import Foundation
import Testing

@testable import AikoKit

/// The links in the words of a card (D-644): the table of spec/cases/card-links, which
/// CardLinksCaseTests.cs reads the same way.
struct CardLinksCaseTests {
    private static var cases: JsonObject { SpecCases.json("card-links") }

    private static func rows(_ name: String) -> [JsonNode] { cases[name]?.arrayValue ?? [] }

    private static func text(_ node: JsonNode, _ name: String) -> String { node[name]?.stringValue ?? "" }

    private static func number(_ node: JsonNode?) -> Int { Int(node?.int64Value ?? -1) }

    /// The cards of the table keep their comments as bare words.
    private static func office() -> OfficeData {
        var office = OfficeData()
        office.decks = ["TEA", "CUP"].map { code in
            OfficeRuleCaseTests.readOffice(.object(JsonObject([
                ("decks", .array([.object(JsonObject([("code", .string(code)), ("name", .string(code))]))])),
                ("cards", .array([])), ("releases", .array([])),
            ]))).decks[0]
        }
        office.cards = (cases["office"]?["cards"]?.arrayValue ?? []).map { node in
            var bare = node.objectValue ?? JsonObject()
            bare["comments"] = .array((node["comments"]?.arrayValue ?? []).map { body in
                .object(JsonObject([("at", .string("2026-12-01T09:00:00+01:00")), ("author", .string("agent")), ("body", body)]))
            })
            return OfficeRuleCaseTests.readOffice(.object(JsonObject([
                ("decks", .array([])), ("cards", .array([.object(bare)])), ("releases", .array([])),
            ]))).cards[0]
        }
        return office
    }

    private static func sources() -> DeckSources {
        let hidden = Set(rows("hidden").compactMap(\.stringValue))
        return DeckSources(
            decisions: rows("logs").flatMap { DecisionLog.read(text($0, "text")) },
            folders: rows("folders").map { FolderFiles(text($0, "folder"), ($0["files"]?.arrayValue ?? []).compactMap(\.stringValue)) },
            onDisk: { hidden.contains($0) })
    }

    @Test
    func aLogGivesItsDecisions() {
        #expect(!Self.rows("logs").isEmpty)
        for row in Self.rows("logs") {
            let expected = (row["decisions"]?.arrayValue ?? []).map {
                Decision(id: Self.text($0, "id"), title: Self.text($0, "title"), date: $0["date"]?.stringValue, body: Self.text($0, "body"))
            }
            #expect(DecisionLog.read(Self.text(row, "text")) == expected)
        }
    }

    @Test
    func aLogIsKnownByItsPath() {
        #expect(!Self.rows("isLog").isEmpty)
        for row in Self.rows("isLog") {
            #expect(DecisionLog.isLog(Self.text(row, "path")) == row["log"]?.boolValue, "\(Self.text(row, "path"))")
        }
    }

    @Test
    func theWordsOfACardLeadToWhatTheyName() {
        let (office, sources) = (Self.office(), Self.sources())
        #expect(!Self.rows("texts").isEmpty)
        for row in Self.rows("texts") {
            let text = Self.text(row, "text")
            let expected = (row["links"]?.arrayValue ?? []).map { link in
                (link.arrayValue ?? []).map { $0.stringValue ?? "\(Self.number($0))" }.joined(separator: " | ")
            }

            let pieces = CardLinks.split(text, office, card: Self.number(row["card"]), sources)

            #expect(pieces.map(\.text).joined() == text)
            let links = pieces.compactMap { piece in
                piece.link.map { ([piece.text, $0.kind.rawValue, $0.target] + ($0.line.map { ["\($0)"] } ?? [])).joined(separator: " | ") }
            }
            #expect(links == expected, "\(text)")
        }
    }

    @Test
    func aCardKnowsWhoNamesIt() {
        let office = Self.office()
        #expect(!Self.rows("mentions").isEmpty)
        for row in Self.rows("mentions") {
            let by = (row["by"]?.arrayValue ?? []).map(Self.number)
            #expect(CardLinks.mentions(office, Self.number(row["card"])).map(\.number) == by)
        }
    }

    @Test
    func aLinkSaysWhatItOpens() {
        let pieces = CardLinks.split("TEA-14 D-1", Self.office(), card: 12, Self.sources())

        #expect(pieces.compactMap { $0.link?.title } == ["Buy a kettle", "Green tea only"])
    }
}
