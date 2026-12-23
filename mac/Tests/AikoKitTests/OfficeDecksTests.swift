import Foundation
import Testing

@testable import AikoKit

/// The register of decks and the look of a new deck (D-475, D-476, D-500). The twin of
/// OfficeDecksTests in Aiko.Core.Tests.
struct OfficeDecksTests {
    static let now = OfficeMoment(2026, 11, 23, 10, 0, offsetMinutes: 60)

    static let today = DateOnly(2026, 11, 23)

    @Test
    func aCodeIsMadeFromTheNameTheSameWayOnBothPlatforms() {
        let rows = SpecCases.json("office-deck-code")["cases"]?.arrayValue ?? []
        #expect(!rows.isEmpty)
        for row in rows {
            var office = OfficeData()
            office.decks = (row["taken"]?.arrayValue ?? []).compactMap(\.stringValue).map { OfficeDeck(code: $0, name: $0) }
            let name = row["name"]?.stringValue ?? ""

            let elsewhere = row["elsewhere"]?.arrayValue.map { Set($0.compactMap(\.stringValue)) }

            #expect(OfficeDecks.codeFor(office, name, elsewhere: elsewhere) == row["code"]?.stringValue, "\(name)")
        }
    }

    @Test
    func everyCodeMadeFromANameIsTakenByAddDeck() {
        var office = OfficeData()
        for name in ["Aiko", "Aiko", "Здоровье", "Garden Planner App", "2D Art"] {
            let code = OfficeDecks.codeFor(office, name) ?? ""
            let result = OfficeCards.addDeck(office, OfficeDeck(code: code, name: name), .owner)
            #expect(result.done, "\(name): \(String(describing: result.refusal))")
            office = result.office
        }

        #expect(office.decks.map(\.code) == ["AIKO", "AIKO2", "ZDOR", "GPA", "DA"])
    }

    @Test
    func theIconsOfADeckAreTheKeysOfTheIconSet() throws {
        let folder = SpecCases.repository().appendingPathComponent("assets").appendingPathComponent("icons")
        let keys = try String(contentsOf: folder.appendingPathComponent("DECK-KEYS.txt"), encoding: .utf8)
            .components(separatedBy: .newlines)
            .map { $0.trimmingCharacters(in: .whitespaces) }
            .filter { !$0.isEmpty }

        #expect(keys == OfficeDecks.icons)
        #expect(OfficeDecks.icons.count == 52)
        for key in OfficeDecks.icons {
            #expect(FileManager.default.fileExists(atPath: folder.appendingPathComponent(key + ".svg").path), "\(key)")
        }
        #expect(Set(OfficeDecks.colors).count == 13)
        #expect(OfficeDecks.choiceColors == OfficeDecks.colors.filter { $0 != "green" })
        #expect(OfficeDecks.seenColor("green") == "lime")
    }

    /// The deck panel edits a deck in place: name, kind, icon and colour change, the code and the
    /// cards stay, and an empty name is refused.
    @Test
    func anEditOfADeckKeepsItsCodeAndCards() {
        var office = OfficeData()
        office.decks = [OfficeDeck(code: "FA", name: "Family")]
        office = Self.add(office, "FA", "A card", .today)

        let edited = OfficeCards.editDeck(office, "FA", .owner) { deck in
            deck.with {
                $0.code = "NEW"
                $0.name = "Home"
                $0.kind = .area
                $0.icon = "heart"
                $0.color = "olive"
            }
        }

        #expect(edited.done)
        let deck = edited.office.decks.first
        #expect(edited.office.decks.count == 1)
        #expect(deck?.code == "FA" && deck?.name == "Home" && deck?.kind == .area && deck?.icon == "heart" && deck?.color == "olive")
        #expect(edited.office.cards.map(\.deck) == ["FA"])
        #expect(OfficeCards.editDeck(office, "FA", .owner) { $0.with { $0.name = " " } }.refusal == .emptyTitle)
    }

    static func add(
        _ office: OfficeData, _ deck: String, _ title: String, _ when: Horizon, _ type: CardType = .task
    ) -> OfficeData {
        OfficeCards.add(office, deck, title, now, .owner, type: type, when: when).office
    }
}
