import Foundation
import Testing

@testable import AikoKit

/// One key per action on every screen (D-567), by the rows of spec/cases/input-map. The keys of the
/// cases are those of Windows: Cmd on the Mac is Ctrl there. The twin of InputMapTests.cs.
struct InputMapTests {
    private static var cases: JsonObject { SpecCases.json("input-map") }

    private static func windows(_ key: String) -> String { key.replacingOccurrences(of: "Cmd+", with: "Ctrl+") }

    private static func action(_ name: String?) -> InputAction? { name.flatMap(InputAction.init(rawValue:)) }

    @Test
    func everyActionHasTheKeyOfTheCases() {
        let rows = Self.cases["keys"]?.arrayValue ?? []
        #expect(rows.count == InputAction.allCases.count)
        for row in rows {
            let action = Self.action(row["action"]?.stringValue)
            #expect(action != nil)
            if let action {
                #expect(Self.windows(InputMap.key(action)) == row["key"]?.stringValue)
            }
        }
    }

    @Test
    func noScreenHasTwoActionsOnOneKey() {
        let screens = Self.cases["screens"]?.objectValue ?? JsonObject()
        for name in screens.keys {
            let keys = (screens[name]?.arrayValue ?? []).compactMap { Self.action($0.stringValue) }.map(InputMap.key)
            #expect(keys.count == Set(keys).count, "\(name)")
        }
    }

    @Test
    func aScreenFindsTheActionOfAKeyAmongItsOwn() {
        #expect(InputMap.actionOf("R", [.open, .newRelease]) == .newRelease)
        #expect(InputMap.actionOf("R", [.restore, .delete]) == .restore)
        #expect(InputMap.actionOf("R", [.open]) == nil)
    }

    @Test
    func theSameActionHasTheSameKeyOnThePlanAndOnADeck() {
        let deck = DeckSelection.deckKeys(selected: false)
        #expect(deck.first { $0.verb == Strings.keysNewRelease }?.key == PlanSelection.keys(.month, nil).first { $0.verb == Strings.keysNewRelease }?.key)
        // A new session has one key and one verb, «new agent», on a deck as in the list (D-609).
        #expect(deck.first { $0.verb == Strings.keysNewAgent }?.key == InputMap.key(.toSession))
        #expect(SettingsKeys.removeEnvironment.key == "Del")
        #expect(SettingsKeys.rename("x").key == "F2")
    }

    /// Every hold is Space for half a second, to delete and to close alike (D-589).
    @Test
    func everyHoldIsOneGesture() {
        #expect(KeyPairs.holdToDelete.key.hasPrefix(InputMap.key(.hold) + " "))
        #expect(KeyPairs.holdToDelete.key == KeyPairs.holdToClose.key)
    }

    /// Cmd+Enter goes into the session of a selected card or release on every list, first in the
    /// line, and says when one runs already; nothing selected, no pair.
    @Test
    func everyListOffersTheSessionOfTheSelectedFirst() {
        let dash = OfficeDashboard.board([], .week, 0, OfficeMoment(2026, 12, 7, 10, 0))
        let item = PlanKey("Aiko", 1)
        func lines(_ session: Bool?) -> [[KeyPair]] {
            [
                PlanSelection.keys(.day, session == nil ? nil : .ofCard(item), session: session),
                DeckSelection.deckKeys(selected: session != nil, session: session),
                SearchMoves.keys(session == nil ? nil : SearchKey(.cards, "Aiko", "1"), found: true, asking: false, session: session),
                DashSelection.keys(dash, session == nil ? nil : .ofItem(item), session: session),
            ]
        }

        #expect(lines(false).allSatisfy { $0.first == KeyPairs.toSession(false) })
        #expect(lines(true).allSatisfy { $0.first == KeyPairs.toSession(true) })
        for (at, line) in lines(nil).enumerated() where at != 1 {
            #expect(!line.contains { $0.key == InputMap.key(.toSession) })
        }
        #expect(KeyPairs.toSession(false).verb != KeyPairs.toSession(true).verb)
    }

    /// The dashboard says only what can be done now (D-609): Enter while a card or a release is
    /// selected, Esc while anything is.
    @Test
    func theDashboardOffersEnterAndEscOnlyWithASelection() {
        let dash = OfficeDashboard.board([], .week, 0, OfficeMoment(2026, 12, 7, 10, 0))
        func keys(_ pick: DashPick?) -> [String] { DashSelection.keys(dash, pick).map(\.key) }

        #expect(!keys(nil).contains(InputMap.key(.open)) && !keys(nil).contains(InputMap.key(.back)))
        let item = keys(.ofItem(PlanKey("Aiko", 1)))
        #expect(item.contains(InputMap.key(.open)) && item.contains(InputMap.key(.back)))
        let deck = keys(.ofDeck("AIKO"))
        #expect(!deck.contains(InputMap.key(.open)) && deck.contains(InputMap.key(.back)))
    }

    /// A text names a key as {key:action}, filled from the map (D-576).
    @Test func aTextTakesItsKeysFromTheMap() {
        #expect(InputMap.fill("Search · {key:search}") == "Search · " + InputMap.key(.search))
        #expect(InputMap.fill("{key:Back} close") == InputMap.key(.back) + " close")
        #expect(InputMap.fill("{key:nothing}") == "{key:nothing}")
    }
}
