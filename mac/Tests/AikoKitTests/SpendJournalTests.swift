import Foundation
import Testing

@testable import AikoKit

/// The spend journal by the rows of spec/cases/spend-journal (D-556). The twin of
/// SpendJournalCaseTests.cs.
struct SpendJournalTests {
    private static var cases: JsonObject { SpecCases.json("spend-journal") }

    @Test
    func aLogGivesCountersOncePerAnswer() {
        let office = Self.office(Self.cases["office"])
        for row in Self.cases["read"]?.arrayValue ?? [] {
            let name = row["name"]?.stringValue ?? ""
            let from = SpendPlace(offset: row["from"]?["offset"]?.int64Value ?? 0, lastMessage: row["from"]?["lastMessage"]?.stringValue)
            let text = (row["lines"]?.arrayValue ?? []).map { $0.stringValue ?? "" }.joined(separator: "\n") + "\n"
            let bytes = Int64(text.utf8.count)

            let read = SpendReader.read(SpendChunk(text, bytes: bytes, from: from, agent: row["agent"]?.stringValue), "Personal", office)

            let want = (row["counts"]?.arrayValue ?? []).map { count in
                (count.arrayValue ?? []).map { $0.stringValue ?? $0.int64Value.map(String.init) ?? "" }.joined(separator: "|")
            }
            let got = read.counts.map { count in
                [
                    count.day, count.deck ?? "", count.release.map(String.init) ?? "", count.skill ?? "", count.agent ?? "", count.model,
                    "\(count.input)", "\(count.cacheWrite)", "\(count.cacheRead)", "\(count.output)",
                ].joined(separator: "|")
            }
            #expect(want == got, "\(name)")
            #expect(row["lastMessage"]?.stringValue == read.next.lastMessage, "\(name)")
            #expect(from.offset + bytes == read.next.offset, "\(name)")
            #expect(read.counts.allSatisfy { $0.provider == SpendReader.claude })
        }
    }

    private static func place(_ row: JsonNode?, offset: Int64) -> SpendPlace {
        var place = SpendPlace(offset: offset, lastMessage: row?["lastMessage"]?.stringValue)
        place.folder = row?["folder"]?.stringValue
        place.session = row?["session"]?.stringValue
        place.model = row?["model"]?.stringValue
        place.local = row?["local"]?.boolValue ?? false
        return place
    }

    @Test
    func aFileOfCodexGivesTheSameCounters() throws {
        let office = Self.office(Self.cases["office"])
        let codex = try #require(AgentCatalog.find("codex"))
        let rows = Self.cases["codex"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            let name = row["name"]?.stringValue ?? ""
            let from = Self.place(row["from"], offset: row["from"]?["offset"]?.int64Value ?? 0)
            let text = (row["lines"]?.arrayValue ?? []).map { $0.stringValue ?? "" }.joined(separator: "\n") + "\n"
            let bytes = Int64(text.utf8.count)

            let read = SpendReader.readCodex(SpendChunk(text, bytes: bytes, from: from), "Personal", office, codex) {
                $0 == "c-rel" ? "s-rel" : nil
            }

            let want = (row["counts"]?.arrayValue ?? []).map { count in
                (count.arrayValue ?? []).map { $0.stringValue ?? $0.int64Value.map(String.init) ?? "" }.joined(separator: "|")
            }
            let got = read.counts.map { count in
                [
                    count.day, count.deck ?? "", count.release.map(String.init) ?? "", count.skill ?? "", count.agent ?? "", count.model,
                    "\(count.input)", "\(count.cacheWrite)", "\(count.cacheRead)", "\(count.output)",
                ].joined(separator: "|")
            }
            let next = Self.place(row["next"], offset: from.offset + bytes)
            #expect(want == got, "\(name)")
            #expect(next == read.next, "\(name)")
            #expect(read.counts.allSatisfy { $0.provider == "codex" })
            #expect(SpendJournal.readPlaces(SpendJournal.writePlaces(["f": next])) == ["f": next])
        }
    }

    @Test
    func everyAgentIsInTheOneSumAndHasItsOwnNumber() {
        let row = Self.cases["providers"]
        let counts = (row?["counts"]?.arrayValue ?? []).map { count in
            SpendCount(
                day: "2026-12-09", environment: "Personal", provider: count.arrayValue?[0].stringValue ?? "",
                input: count.arrayValue?[1].int64Value ?? 0)
        }
        let view = SpendBoard.view(counts, DateOnly(2026, 12, 9), days: 7, environment: nil)
        let want = (row?["want"]?.arrayValue ?? []).map {
            SpendRow($0.arrayValue?[0].stringValue ?? "", $0.arrayValue?[1].doubleValue ?? 0)
        }

        #expect(!want.isEmpty && view.providers == want)
        #expect(view.total == row?["total"]?.doubleValue)
    }

    @Test
    func countersAddUpAndReadBack() {
        let one = SpendCount(day: "2026-12-09", environment: "Personal", deck: "AIKO", model: "m", input: 1, output: 2)
        var more = one
        more.input = 10
        var other = one
        other.deck = "SP"

        let merged = SpendJournal.merge([one], [more, other])
        #expect(merged.count == 2)
        #expect(merged[0].input == 11 && merged[0].output == 4)
        #expect(SpendJournal.read(SpendJournal.write(merged)) == merged)
        #expect(SpendJournal.read("not json").isEmpty)
        // The first files of the journal name no agent: only Claude Code was read then.
        #expect(SpendJournal.read(#"{"counts":[{"day":"2026-12-01","environment":"P","model":"m"}]}"#).first?.provider == "claude")

        let places = ["a.jsonl": SpendPlace(offset: 5, lastMessage: "m"), "b.jsonl": SpendPlace(offset: 7)]
        #expect(SpendJournal.readPlaces(SpendJournal.writePlaces(places)) == places)
        #expect(SpendJournal.agentType(#"{"agentType":"general-purpose"}"#) == "general-purpose")
        #expect(SpendJournal.agentType("{") == nil)
        #expect(SpendReader.wholeLines(Data("one\ntwo".utf8)) == 4)
        #expect(SpendReader.wholeLines(Data("one".utf8)) == 0)
        #expect(SpendPlace(offset: 9, lastMessage: "m").inFile(of: 4) == SpendPlace())
    }

    @Test
    func aWeightFollowsThePrice() {
        for row in Self.cases["weight"]?.arrayValue ?? [] {
            let count = SpendCount(
                day: "2026-12-09", environment: "E", model: row["model"]?.stringValue ?? "", input: row["input"]?.int64Value ?? 0,
                cacheWrite: row["cacheWrite"]?.int64Value ?? 0, cacheRead: row["cacheRead"]?.int64Value ?? 0, output: row["output"]?.int64Value ?? 0)
            #expect(abs(SpendBoard.weight(count) - (row["weight"]?.doubleValue ?? -1)) < 1e-6)
        }
    }

    @Test
    func theViewOrdersDecksAndPicksAnEnvironment() {
        for row in Self.cases["view"]?.arrayValue ?? [] {
            // Each count is input tokens of Opus: its weight is its number.
            let counts = (row["counts"]?.arrayValue ?? []).map { count -> SpendCount in
                let parts = count.arrayValue ?? []
                return SpendCount(
                    day: parts[0].stringValue ?? "", environment: parts[1].stringValue ?? "", deck: parts[2].stringValue,
                    model: "claude-opus-5-5", input: parts[3].int64Value ?? 0)
            }
            let today = MemoryFile.day(row["today"]?.stringValue ?? "") ?? DateOnly(1, 1, 1)
            let days = Int(row["days"]?.int64Value ?? 0)

            let both = SpendBoard.view(counts, today, days: days, environment: nil)
            #expect(both.decks.map(\.deck) == (row["both"]?["decks"]?.arrayValue ?? []).map(\.stringValue))
            #expect(both.total == row["both"]?["total"]?.doubleValue)
            #expect(both.days.count == days)
            let environments = (row["both"]?["environments"]?.arrayValue ?? []).map { pair in
                SpendRow(pair.arrayValue?[0].stringValue ?? "", pair.arrayValue?[1].doubleValue ?? 0)
            }
            #expect(both.environments == environments)

            let personal = SpendBoard.view(counts, today, days: days, environment: "Personal")
            #expect(personal.decks.map(\.deck) == (row["personal"]?["decks"]?.arrayValue ?? []).map(\.stringValue))
            #expect(personal.total == row["personal"]?["total"]?.doubleValue)
        }
    }

    @Test
    func aReleaseIsOneRowOfItsEnvironment() {
        let cut = Self.cases["releases"]
        let today = MemoryFile.day(cut?["today"]?.stringValue ?? "") ?? DateOnly(1, 1, 1)
        for row in cut?["rows"]?.arrayValue ?? [] {
            let counts = (row["counts"]?.arrayValue ?? []).map { count -> SpendCount in
                let parts = count.arrayValue ?? []
                return SpendCount(
                    day: parts[0].stringValue ?? "", environment: parts[1].stringValue ?? "", deck: parts[2].stringValue,
                    release: Int(parts[3].int64Value ?? 0), model: "claude-opus-5-5", input: parts[4].int64Value ?? 0)
            }

            let view = SpendBoard.view(counts, today, days: Int(cut?["days"]?.int64Value ?? 0), environment: nil)

            let want = (row["releases"]?.arrayValue ?? []).map { item -> SpendRow in
                let parts = item.arrayValue ?? []
                return SpendRow(parts[1].stringValue ?? "", parts[3].doubleValue ?? 0, deck: parts[2].stringValue, environment: parts[0].stringValue)
            }
            #expect(view.releases == want, Comment(rawValue: row["name"]?.stringValue ?? ""))
        }
    }

    @Test
    func aNameUnderANarrowColumnLeavesRoomForTheNextOne() throws {
        for row in Self.cases["named"]?.arrayValue ?? [] {
            let day = try #require(MemoryFile.day(row["day"]?.stringValue ?? ""))
            let today = try #require(MemoryFile.day(row["today"]?.stringValue ?? ""))
            #expect(SpendBoard.named(day, today, days: Int(row["days"]?.int64Value ?? 0)) == row["named"]?.boolValue)
        }
    }

    @Test(arguments: [(StringLanguage.english, "en", "1,234 M"), (StringLanguage.russian, "ru", "1\u{A0}234 млн")])
    func aWeightReadsInMillionsOrAsAShare(_ language: StringLanguage, _ column: String, _ thousands: String) {
        Strings.$spoken.withValue(language) {
            var both = SpendView(days: [SpendDay(DateOnly(2026, 12, 9), [SpendPart("AIKO", 100)])])
            for row in Self.cases["words"]?.arrayValue ?? [] {
                both.environment = row["share"]?.boolValue == true ? "Personal" : nil
                #expect(SpendBoard.words(row["weight"]?.doubleValue ?? 0, both) == row[column]?.stringValue)
            }

            both.environment = nil
            #expect(SpendBoard.words(1_234_000_000, both) == thousands)
        }
    }

    private static func office(_ node: JsonNode?) -> OfficeData {
        func rows(_ key: String) -> [[JsonNode]] { (node?[key]?.arrayValue ?? []).map { $0.arrayValue ?? [] } }
        func int(_ node: JsonNode) -> Int? { node.int64Value.map { Int($0) } }
        func text(_ node: JsonNode) -> String { node.stringValue ?? "" }
        let epoch = OfficeMoment(ticks: 0, offsetMinutes: 0)

        var office = OfficeData()
        office.decks = rows("decks").map { row in OfficeDeck(code: text(row[0]), name: text(row[0])).with { $0.folders = [text(row[1])] } }
        office.sessions = rows("sessions").map { row in
            var link = SessionLink(session: text(row[0]), deck: text(row[1]), since: epoch)
            link.release = int(row[2])
            return link
        }
        office.cards = rows("cards").map { row in
            OfficeCard(number: int(row[0]) ?? 0, title: "card", created: epoch).with { $0.release = int(row[1]) }
        }
        office.sessionHistory = rows("history").map { row in
            SessionSpan(
                session: text(row[0]), deck: text(row[1]), release: int(row[2]), card: int(row[3]),
                from: OfficeMoment.parse(text(row[4])) ?? epoch, to: row[5].stringValue.flatMap(OfficeMoment.parse))
        }
        return office
    }
}
