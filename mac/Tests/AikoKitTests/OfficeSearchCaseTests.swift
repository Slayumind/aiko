import Foundation
import Testing

@testable import AikoKit

/// The search of the title bar by the rows of spec/cases/office-search: what it finds, the filter,
/// the arrows, Esc and the keys line. The twin of OfficeSearchCaseTests.cs.
struct OfficeSearchCaseTests {
    private static var cases: JsonObject { SpecCases.json("office-search") }

    private static func offices() -> [SearchOffice] {
        (cases["offices"]?.arrayValue ?? []).map {
            SearchOffice(
                $0["environment"]?.stringValue ?? "",
                OfficeRuleCaseTests.readOffice($0["office"]),
                OfficeRuleCaseTests.readArchive($0["archive"] ?? .array([])))
        }
    }

    /// The conversations as the session search gives them for the query: the ones whose name holds
    /// it, or all of them, the recent ones, without a query.
    private static func conversations(_ query: String) -> [SearchConversation] {
        (cases["conversations"]?.arrayValue ?? []).compactMap { node in
            let name = node["name"]?.stringValue ?? ""
            guard TextMatch.oneLine(query).isEmpty || TextMatch.parts(name, query) != nil else { return nil }
            let hit = SearchHit(
                id: node["id"]?.stringValue ?? "",
                environment: node["environment"]?.stringValue ?? "",
                folder: node["folder"]?.stringValue ?? "",
                name: [TextPart(name, false)],
                snippet: [],
                lastUsed: node["lastUsed"]?.int64Value ?? 0,
                source: nil)
            return SearchConversation(hit, sign(node["sign"]))
        }
    }

    private static func find(_ query: String) -> SearchFound {
        SearchFinding.find(query, offices(), conversations(query))
    }

    @Test
    func aQueryFindsTheGroupsAndRowsOfTheCases() {
        for expected in Self.cases["finds"]?.arrayValue ?? [] {
            let query = expected["query"]?.stringValue ?? ""
            let found = Self.find(query)

            let groups = (expected["groups"]?.arrayValue ?? []).map { group -> String in
                let parts = group.arrayValue ?? []
                let rows = (parts[1].arrayValue ?? []).map { $0.stringValue ?? "" }.joined(separator: " ")
                return "\(parts[0].stringValue ?? "") \(rows) \(parts[2].int64Value ?? -1)"
            }
            #expect(groups == found.groups.map { "\($0.group.rawValue) \($0.items.map { Self.name($0.key) }.joined(separator: " ")) \($0.total)" }, "\(query)")

            let items = Dictionary(found.groups.flatMap(\.items).map { (Self.name($0.key), $0) }, uniquingKeysWith: { first, _ in first })
            let rows = expected["rows"]?.objectValue ?? JsonObject()
            for name in rows.keys {
                let want = rows[name]
                let item = items[name]
                #expect(item.map { Self.marked($0.title) } == want?["title"]?.stringValue, "\(name)")
                #expect(item?.sign == Self.sign(want?["sign"]), "\(name)")
                #expect(item?.count == want?["count"]?.stringValue, "\(name)")
                #expect(item?.when == want?["when"]?.stringValue.flatMap(OfficeMoment.parse), "\(name)")
            }
        }
    }

    @Test
    func tabGoesThroughTheGroupsThatFoundSomethingAndBackToAll() {
        let found = Self.find("nori")
        for row in Self.cases["nextFilter"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            #expect(SearchMoves.nextFilter(found, Self.group(parts[0])) == Self.group(parts[1]))
        }
    }

    /// A filter that keeps every row found has no count: the line of the query has said that number.
    @Test
    func aFilterSaysItsCountOnlyWhenItIsNotTheWhole() throws {
        for row in Self.cases["filterCounts"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            let group = try #require(Self.group(parts[1]))
            #expect(SearchMoves.filterCount(Self.find(parts[0].stringValue ?? ""), group) == parts[2].doubleValue.map { Int($0) })
        }
    }

    @Test
    func theArrowsWalkTheRowsAndWrapAtTheEnds() {
        let shown = SearchMoves.shown(Self.find("nori"), nil)
        for row in Self.cases["step"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            let from = parts[0].stringValue.flatMap { name in shown.first { Self.name($0.key) == name }?.key }
            let to = SearchMoves.step(shown, from, Int(parts[1].int64Value ?? 0))
            #expect(to.map(Self.name) == parts[2].stringValue)
        }
    }

    @Test
    func escCancelsClearsTheSelectionTheQueryAndThenGoesBack() {
        for row in Self.cases["esc"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            let pick = parts[1].stringValue.map(Self.key)
            let answer = SearchMoves.esc(asking: parts[0].boolValue ?? false, pick, parts[2].stringValue ?? "")
            #expect(answer.rawValue == parts[3].stringValue)
        }
    }

    @Test
    func theKeysLineFollowsTheSelectedRow() {
        for row in Self.cases["keys"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            let pick = Self.group(parts[0]).map { SearchKey($0, "Work", "1") }
            let keys = SearchMoves.keys(pick, found: parts[1].boolValue ?? false, asking: parts[2].boolValue ?? false).map { String($0.key.split(separator: " ").first ?? "") }
            #expect(keys == (parts[3].arrayValue ?? []).map { $0.stringValue ?? "" })
        }
    }

    @Test
    func aGroupShowsAtMostItsLimitAmongAllAndEveryRowAlone() {
        let cards = (1...(SearchFinding.groupLimit + 5)).map { number in
            OfficeCard(number: number, title: "Nori \(number)", created: OfficeMoment(ticks: Int64(number) * 86_400 * OfficeMoment.ticksPerSecond, offsetMinutes: 0))
        }
        var data = OfficeData()
        data.cards = cards
        let office = SearchOffice("Aiko", data, .empty)

        let groups = SearchFinding.find("nori", [office], []).groups

        #expect(groups.count == 1)
        #expect(groups.first?.rows(alone: false).count == SearchFinding.groupLimit)
        #expect(groups.first?.rows(alone: true).count == SearchFinding.groupLimit + 5)
        #expect(groups.first?.total == SearchFinding.groupLimit + 5)
        #expect(groups.first?.items.first?.title.map(\.text).joined() == "Nori 105")
        let found = SearchFinding.find("nori", [office], [])
        #expect(SearchMoves.shown(found, nil).count == SearchFinding.groupLimit)
        #expect(SearchMoves.shown(found, .cards).count == SearchFinding.groupLimit + 5)
    }

    private static func name(_ key: SearchKey) -> String {
        "\(key.group.rawValue):\(key.environment):\(key.id)"
    }

    private static func key(_ name: String) -> SearchKey {
        let parts = name.split(separator: ":").map(String.init)
        return SearchKey(SearchGroup(rawValue: parts[0]) ?? .cards, parts[1], parts[2])
    }

    private static func group(_ node: JsonNode) -> SearchGroup? {
        node.stringValue.flatMap(SearchGroup.init(rawValue:))
    }

    private static func sign(_ node: JsonNode?) -> StateSign? {
        node?.stringValue.flatMap(StateSign.init(rawValue:))
    }

    /// The title with its matches in brackets: "Build the [Nori] model".
    private static func marked(_ parts: [TextPart]) -> String {
        parts.map { $0.match ? "[\($0.text)]" : $0.text }.joined()
    }
}
