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
        #expect(deck.first { $0.verb == Strings.keysNewRelease }?.key == PlanSelection.keys(.month, selected: false).first { $0.verb == Strings.keysNewRelease }?.key)
        #expect(deck.first { $0.verb == Strings.deckKeySession }?.key == InputMap.key(.toSession))
        #expect(SettingsKeys.removeEnvironment.key == "Del")
        #expect(SettingsKeys.rename("x").key == "F2")
    }

    /// A text names a key as {key:action}, filled from the map (D-576).
    @Test func aTextTakesItsKeysFromTheMap() {
        #expect(InputMap.fill("Search · {key:search}") == "Search · " + InputMap.key(.search))
        #expect(InputMap.fill("{key:Back} close") == InputMap.key(.back) + " close")
        #expect(InputMap.fill("{key:nothing}") == "{key:nothing}")
    }
}
