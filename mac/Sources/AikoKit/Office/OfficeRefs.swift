import Foundation

/// A card reference as a person or an agent types it: "AIKO-571", "#571" or "571". The deck part
/// is a check: numbers are unique in the Office of an environment, so the number finds the card.
public struct CardRef: Sendable, Equatable {
    public let deck: String?
    public let number: Int

    public init(_ deck: String?, _ number: Int) {
        self.deck = deck
        self.number = number
    }
}

/// Card references and the deck of a folder.
public enum OfficeRefs {
    private static let pattern = OfficeRegex(#"^(?:(?<deck>[A-Za-z][A-Za-z0-9]{1,5})-|#)?(?<number>\d{1,9})$"#)

    public static func parse(_ text: String?) -> CardRef? {
        guard let text else {
            return nil
        }

        let trimmed = text.trimmedText
        guard let match = pattern.firstMatch(trimmed),
              let digits = OfficeRegex.group(match, "number", in: trimmed),
              let number = Int(digits), number > 0 else {
            return nil
        }

        return CardRef(OfficeRegex.group(match, "deck", in: trimmed)?.uppercased(), number)
    }

    /// The card a reference names. A deck part that is not the card's deck finds nothing: the
    /// agent may mean another card.
    public static func find(_ office: OfficeData, _ text: String?) -> OfficeCard? {
        guard let reference = parse(text), let card = office.findCard(reference.number) else {
            return nil
        }

        if let deck = reference.deck, !(card.deck.map { $0.sameIgnoringCase(deck) } ?? false) {
            return nil
        }

        return card
    }

    /// "AIKO-571", or "#571" for a card in the inbox.
    public static func of(_ card: OfficeCard) -> String {
        card.deck.map { "\($0)-\(card.number)" } ?? "#\(card.number)"
    }

    /// The folder a session of a deck starts in: the first folder of the deck, or the Office folder
    /// when the deck has none or is not known (D-481). Rows: spec/cases/deck-folder.
    public static func sessionFolder(_ office: OfficeData, _ deck: String?, _ officeFolder: String) -> String {
        office.findDeck(deck)?.folders.first { !$0.trimmingCharacters(in: .whitespaces).isEmpty } ?? officeFolder
    }

    /// The deck whose folder holds this one: the folder itself or a folder inside it. The deepest
    /// match wins, so a project inside another project finds its own deck.
    public static func deckOfFolder(_ office: OfficeData, _ folder: String?) -> OfficeDeck? {
        guard let folder, !folder.isBlankText else {
            return nil
        }

        let path = normal(folder)
        let matches = office.decks
            .flatMap { deck in deck.folders.map { (deck: deck, folder: normal($0)) } }
            .filter { pair in
                !pair.folder.isEmpty
                    && (path.sameIgnoringCase(pair.folder) || startsIgnoringCase(path, pair.folder + "/"))
            }

        return matches.stableSorted { $0.folder.unitCount > $1.folder.unitCount }.first?.deck
    }

    /// A folder written one way for comparing: forward slashes, no slash at the end.
    static func normal(_ folder: String) -> String {
        var text = folder.trimmedText.replacingOccurrences(of: "\\", with: "/")
        while text.hasSuffix("/") {
            text.removeLast()
        }
        return text
    }

    /// StartsWith with OrdinalIgnoreCase.
    private static func startsIgnoringCase(_ text: String, _ prefix: String) -> Bool {
        let units = Array(text.utf16)
        let start = Array(prefix.utf16)
        return units.count >= start.count
            && String(decoding: units.prefix(start.count), as: UTF16.self).sameIgnoringCase(prefix)
    }
}
