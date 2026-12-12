import Foundation
import Testing

@testable import AikoKit

/// The keys line of the card and release windows and the words of their red strip, by the rows of
/// spec/cases/document-keys. The twin of DocumentKeysTests.cs. One test at a time: the language is
/// one value for the whole app.
@Suite(.serialized)
struct DocumentKeysTests {
    private static var cases: JsonObject { SpecCases.json("document-keys") }

    @Test(arguments: [(StringLanguage.english, "en"), (StringLanguage.russian, "ru")])
    func everyCardWindowHasThePairsOfTheCases(language: StringLanguage, column: String) {
        Strings.language = language
        defer { Strings.language = .english }

        for row in Self.cases["card"]?.arrayValue ?? [] {
            same(row, column, DocumentKeys.card(Self.card(row["state"])))
        }
    }

    @Test(arguments: [(StringLanguage.english, "en"), (StringLanguage.russian, "ru")])
    func everyReleaseWindowHasThePairsOfTheCases(language: StringLanguage, column: String) {
        Strings.language = language
        defer { Strings.language = .english }

        for row in Self.cases["release"]?.arrayValue ?? [] {
            let state = row["state"]
            same(row, column, DocumentKeys.release(ReleaseWindowState(
                criteria: Int(state?["criteria"]?.int64Value ?? 0),
                open: Int(state?["open"]?.int64Value ?? 0),
                shipped: state?["shipped"]?.boolValue ?? false,
                goal: state?["goal"]?.boolValue ?? false,
                inSession: state?["session"]?.boolValue ?? false,
                deleting: state?["deleting"]?.boolValue ?? false)))
        }
    }

    @Test
    func aKeyDoesWhatItsOpenPairDoes() {
        for row in Self.cases["press"]?.arrayValue ?? [] {
            let keys = DocumentKeys.card(Self.card(row["card"]))
            let action = DocumentKeys.actionOf(keys, row["key"]?.stringValue ?? "")

            #expect(action?.rawValue == row["action"]?.stringValue, "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    @Test(arguments: [(StringLanguage.english, "en"), (StringLanguage.russian, "ru")])
    func theStripSaysWhatGoesAndWhatStays(language: StringLanguage, column: String) {
        Strings.language = language
        defer { Strings.language = .english }

        for row in Self.cases["strip"]?.arrayValue ?? [] {
            let words = DocumentKeys.releaseDeleteWords(
                criteria: Int(row["criteria"]?.int64Value ?? 0),
                cards: Int(row["cards"]?.int64Value ?? 0),
                goal: row["goal"]?.boolValue ?? false)

            #expect(words == row[column]?.stringValue)
        }
    }

    @Test(arguments: [(StringLanguage.english, "en"), (StringLanguage.russian, "ru")])
    func theCommentsHaveTheirPairOnceThereAreSome(language: StringLanguage, column: String) {
        Strings.language = language
        defer { Strings.language = .english }

        for row in Self.cases["comment"]?.arrayValue ?? [] {
            let pair = DocumentKeys.commentPair(Int(row["comments"]?.int64Value ?? 0))
            let expected = row[column]?.arrayValue
            #expect(pair?.key == expected?.first?.stringValue, "\(row.toJsonString(escaping: .relaxed))")
            #expect(pair?.verb == expected?.last?.stringValue, "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    @Test(arguments: [(StringLanguage.english, "en"), (StringLanguage.russian, "ru")])
    func aLinkedSessionSaysItsEnvironmentAndHowLong(language: StringLanguage, column: String) {
        Strings.language = language
        defer { Strings.language = .english }

        for row in Self.cases["session"]?.arrayValue ?? [] {
            let minutes = Double(row["minutes"]?.int64Value ?? 0)
            #expect(DocumentKeys.session("Aiko", minutes * 60) == row[column]?.stringValue)
        }
    }

    @Test
    func aNameTakesTheQuotesOfTheLanguage() {
        Strings.language = .russian
        #expect(DocumentKeys.quoted("Winter Route") == "«Winter Route»")
        Strings.language = .english
        #expect(DocumentKeys.quoted("Winter Route") == "“Winter Route”")
    }

    private static func card(_ state: JsonNode?) -> CardWindowState {
        CardWindowState(
            items: Int(state?["items"]?.int64Value ?? 0),
            open: Int(state?["open"]?.int64Value ?? 0),
            done: state?["done"]?.boolValue ?? false,
            inSession: state?["session"]?.boolValue ?? false,
            deleting: state?["deleting"]?.boolValue ?? false)
    }

    private func same(_ row: JsonNode, _ column: String, _ keys: [DocumentKey]) {
        let name = row["name"]?.stringValue ?? ""
        let pairs = (row[column]?.arrayValue ?? []).map { pair -> String in
            let parts = pair.arrayValue ?? []
            return parts.map { $0.stringValue ?? "" }.joined(separator: " | ")
        }
        let actions = (row["actions"]?.arrayValue ?? []).map { $0.stringValue ?? "" }

        #expect(keys.map { "\($0.pair.key) | \($0.pair.verb) | \($0.pair.tone.rawValue)" } == pairs, "\(name)")
        #expect(keys.map(\.action.rawValue) == actions, "\(name)")
    }
}
