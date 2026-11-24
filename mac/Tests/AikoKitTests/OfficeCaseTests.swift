import Foundation
import Testing

@testable import AikoKit

/// The Office rules shared with Windows, from spec/cases/office-*. OfficeCaseTests in
/// Aiko.Core.Tests reads the same files; the code of a new deck is in OfficeDecksTests on both.
struct OfficeCaseTests {
    static let now = OfficeMoment(2026, 11, 24, 10, 0, offsetMinutes: 60)

    @Test
    func checklistItemsAreReadTheSameWay() {
        let rows = SpecCases.json("office-checklist")["items"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            let description = row["description"]?.stringValue ?? ""
            let expected = (row["items"]?.arrayValue ?? []).map { item in
                "\(item.arrayValue?[0].stringValue ?? "")|\(item.arrayValue?[1].boolValue ?? false)"
            }

            #expect(Checklist.items(description).map { "\($0.text)|\($0.done)" } == expected, "\(description)")
            #expect(Checklist.open(description) == Self.int(row["open"]))
        }
    }

    @Test
    func checklistChangesGiveTheSameText() {
        let rows = SpecCases.json("office-checklist")["changes"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            let description = row["description"]?.stringValue ?? ""
            let after: String
            switch row["change"]?.stringValue {
            case "set": after = Checklist.set(description, Self.int(row["index"]), row["done"]?.boolValue ?? false)
            case "remove": after = Checklist.remove(description, Self.int(row["index"]))
            case "reset": after = Checklist.reset(description)
            default: after = Checklist.add(description, row["text"]?.stringValue ?? "")
            }

            #expect(after == row["after"]?.stringValue, "\(description)")
        }
    }

    @Test
    func editedProseKeepsTheChecklistInItsPlace() {
        let cases = SpecCases.json("office-checklist")
        for row in cases["prose"]?.arrayValue ?? [] {
            #expect(Checklist.prose(row["description"]?.stringValue ?? "") == row["prose"]?.stringValue)
        }

        let rows = cases["withProse"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            let description = row["description"]?.stringValue ?? ""
            let after = Checklist.withProse(description, row["prose"]?.stringValue ?? "")

            #expect(after == row["after"]?.stringValue, "\(description)")
            #expect(Checklist.items(after) == Checklist.items(description))
        }
    }

    @Test
    func backupsArePlannedTheSameWay() {
        let cases = SpecCases.json("office-backups")
        for row in cases["plans"]?.arrayValue ?? [] {
            let plan = OfficeBackups.plan(Self.strings(row["names"]), Self.day(row["today"]))

            #expect(plan.makeToday == row["make"]?.boolValue)
            #expect(plan.remove == Self.strings(row["remove"]))
        }

        for row in cases["beforeRestore"]?.arrayValue ?? [] {
            let copy = OfficeBackups.beforeRestore(Self.strings(row["names"]), Self.day(row["today"]))

            #expect(copy.officeName == row["office"]?.stringValue)
            #expect(copy.archiveName == row["archive"]?.stringValue)
            #expect(copy.beforeRestore == Self.int(row["number"]))
        }

        for row in cases["available"]?.arrayValue ?? [] {
            let expected = (row["days"]?.arrayValue ?? []).map { day in
                OfficeBackup(
                    Self.day(day.arrayValue?[0]), day.arrayValue?[1].stringValue ?? "", day.arrayValue?[2].stringValue,
                    beforeRestore: Self.int(day.arrayValue?[3]))
            }

            #expect(OfficeBackups.available(Self.strings(row["names"])) == expected)
        }
    }

    @Test
    func anOfficeFileReadsWithTheSameDefaults() {
        let rows = SpecCases.json("office-read")["cases"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            let read = OfficeFile.readOffice(row["json"]?.stringValue)
            let office = read.value
            let words = [
                office.decks.first?.icon, office.decks.first?.color, office.decks.first?.description,
                office.cards.first?.description, office.cards.first?.comments.first?.author, office.releases.first?.goal,
            ]

            #expect(!read.spoiled, "\(row["name"]?.stringValue ?? "")")
            #expect(office.dailyNorm == Self.int(row["dailyNorm"]))
            #expect(words == ["icon", "color", "deckDescription", "cardDescription", "author", "goal"].map { row[$0]?.stringValue })
        }
    }

    @Test
    func aChangeWritesTheSameFilesTheSameWay() {
        let cases = SpecCases.json("office-save")
        for row in cases["writes"]?.arrayValue ?? [] {
            let write = OfficeFile.needsWrite(
                row["before"]?.stringValue ?? "", row["rolled"]?.stringValue ?? "", row["after"]?.stringValue ?? "",
                spoiled: row["spoiled"]?.boolValue ?? false)

            #expect(write == row["write"]?.boolValue)
        }

        for row in cases["bad"]?.arrayValue ?? [] {
            #expect(OfficeFile.badName(row["fileName"]?.stringValue ?? "", Self.strings(row["names"])) == row["bad"]?.stringValue)
        }

        let orders = cases["archiveFirst"]?.arrayValue ?? []
        #expect(!orders.isEmpty)
        for row in orders {
            #expect(OfficeArchiving.archiveFirst(Self.archive(row["before"]), Self.archive(row["after"])) == row["first"]?.boolValue)
        }
    }

    static func archive(_ numbers: JsonNode?) -> OfficeArchive {
        OfficeArchive(cards: (numbers?.arrayValue ?? []).map { OfficeCard(number: int($0), title: "Card", created: now) })
    }

    @Test
    func roadmapColumnsAreTheSame() {
        let rows = SpecCases.json("office-roadmap")["cases"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            var release = OfficeRelease(number: 1, deck: "AIKO", name: "Release")
            release.month = row["month"]?.stringValue
            let today = Self.day(row["today"])

            #expect(OfficeReleases.columnOf(release, today).rawValue == row["column"]?.stringValue)
            #expect(OfficeReleases.isOverdue(release, today) == row["overdue"]?.boolValue)
        }
    }

    @Test
    func textWarningsAreTheSame() {
        let cases = SpecCases.json("office-text")
        for row in cases["titles"]?.arrayValue ?? [] {
            #expect(!OfficeText.title(row["title"]?.stringValue).isEmpty == row["warn"]?.boolValue)
        }

        for row in cases["sentences"]?.arrayValue ?? [] {
            #expect(OfficeText.sentences(row["prose"]?.stringValue ?? "") == Self.int(row["count"]))
        }

        for row in cases["descriptions"]?.arrayValue ?? [] {
            let type = CardType(rawValue: row["type"]?.stringValue ?? "") ?? .task
            let warnings = OfficeText.description(row["description"]?.stringValue, type).map(\.rawValue)
            #expect(warnings == Self.strings(row["warnings"]), "\(row["description"]?.stringValue ?? "")")
        }

        for row in cases["comments"]?.arrayValue ?? [] {
            #expect(!OfficeText.comment(row["body"]?.stringValue).isEmpty == row["warn"]?.boolValue)
        }
    }

    @Test
    func cardReferencesAreReadTheSameWay() {
        let rows = SpecCases.json("office-text")["refs"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            let expected = row["number"]?.int64Value.map { CardRef(row["deck"]?.stringValue, Int($0)) }

            #expect(OfficeRefs.parse(row["text"]?.stringValue) == expected, "\(row["text"]?.stringValue ?? "")")
        }
    }

    @Test
    func releaseCriteriaWarnTheSameWay() {
        let rows = SpecCases.json("office-text")["criteria"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            let warnings = OfficeText.criteria(Self.strings(row["criteria"])).map(\.rawValue)

            #expect(warnings == Self.strings(row["warnings"]), "\(Self.strings(row["criteria"]))")
        }
    }

    @Test
    func aReleaseShipsOnlyWithEveryCriterionTicked() {
        let rows = SpecCases.json("office-release")["ship"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            var office = OfficeData()
            office.decks = [OfficeDeck(code: "AIKO", name: "Aiko")]
            var release = OfficeRelease(number: 1, deck: "AIKO", name: "Cards & Decks")
            release.criteria = (row["criteria"]?.arrayValue ?? []).enumerated().map { index, tick in
                ReleaseCriterion(id: index + 1, text: "c\(index)", done: tick.boolValue ?? false)
            }
            office.releases = [release]

            let result = OfficeReleases.ship(office, 1, Self.now, .owner)

            #expect(result.done == row["ships"]?.boolValue)
            #expect(result.count == Self.int(row["open"]))
            #expect(result.refusal == (result.done ? nil : .openCriteria))
        }
    }

    @Test
    func aDeletedReleaseLeavesItsCardsInTheDeck() {
        let spec = SpecCases.json("office-release")["delete"]
        var office = OfficeData()
        office.decks = [OfficeDeck(code: "AIKO", name: "Aiko")]
        office.releases = [
            OfficeRelease(number: 7, deck: "AIKO", name: "Seven"), OfficeRelease(number: 8, deck: "AIKO", name: "Eight"),
        ]
        for card in spec?["cards"]?.arrayValue ?? [] {
            office = OfficeCards.add(
                office, "AIKO", "Card \(Self.int(card["number"]))", Self.now, .owner,
                release: Self.number(card["release"])).office
        }

        office.sessions = (spec?["sessions"]?.arrayValue ?? []).map { link in
            SessionLink(
                session: link["session"]?.stringValue ?? "", deck: "AIKO",
                release: Self.number(link["release"]), card: Self.number(link["card"]), since: Self.now)
        }

        let result = OfficeReleases.delete(office, Self.int(spec?["release"]), .owner)

        #expect(result.done)
        #expect(!result.office.releases.contains { $0.number == 7 })
        let cards = (spec?["cardsAfter"]?.arrayValue ?? []).map { "\(Self.int($0["number"]))|\(Self.number($0["release"]) ?? -1)" }
        #expect(result.office.cards.map { "\($0.number)|\($0.release ?? -1)" } == cards)
        let sessions = (spec?["sessionsAfter"]?.arrayValue ?? []).map {
            "\($0["session"]?.stringValue ?? "")|\(Self.number($0["release"]) ?? -1)|\(Self.number($0["card"]) ?? -1)"
        }
        #expect(result.office.sessions.map { "\($0.session)|\($0.release ?? -1)|\($0.card ?? -1)" } == sessions)
        #expect(OfficeReleases.delete(office, 7, .agent).refusal == .ownerOnly)
    }

    static func int(_ node: JsonNode?) -> Int {
        Int(node?.int64Value ?? -1)
    }

    static func number(_ node: JsonNode?) -> Int? {
        node?.int64Value.map { Int($0) }
    }

    static func strings(_ node: JsonNode?) -> [String] {
        (node?.arrayValue ?? []).compactMap(\.stringValue)
    }

    static func day(_ node: JsonNode?) -> DateOnly {
        MemoryFile.day(node?.stringValue ?? "") ?? DateOnly(1, 1, 1)
    }
}
