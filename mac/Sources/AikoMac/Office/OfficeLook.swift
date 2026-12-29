import AikoKit
import SwiftUI

/// How every Office screen shows the data the same way: the colour and the icon of a deck, the
/// chip (D-476, D-494), the blocker mark (D-486) and the words of statuses and types. The twin of
/// OfficeLook.cs: a screen takes these from here, so the deck list, the deck, the card, focus,
/// roadmap and archive cannot drift apart.
@MainActor
enum OfficeLook {
    /// The colour of one of the thirteen deck colours (D-476, D-619). An unknown name is muted. The
    /// green of a deck is the lime: the mint says «done», so no deck wears it.
    static func deckColour(_ name: String?) -> Color {
        switch name?.lowercased() {
        case "coral": return Theme.dataCoral
        case "olive": return Theme.dataAcid
        case "lime": return Theme.dataLime
        case "green": return Theme.dataLime
        case "teal": return Theme.dataTeal
        case "cyan": return Theme.dataCyan
        case "sky": return Theme.dataSky
        case "indigo": return Theme.dataIndigo
        case "violet": return Theme.dataViolet
        case "orchid": return Theme.dataOrchid
        case "rose": return Theme.dataRose
        case "foreground": return Theme.ink
        default: return Theme.muted
        }
    }

    /// The icon of a deck in its colour. A key that is not in the set falls back to the plain one;
    /// a card without a deck has the plain one in quiet text.
    static func deckIcon(_ deck: OfficeDeck?, _ size: GlyphSize) -> Glyph {
        guard let deck else {
            return Glyph("modules", size, Theme.quietText)
        }

        return Glyph(Glyph.has(deck.icon) ? deck.icon : "modules", size, deckColour(deck.color))
    }

    /// Why a change was refused, in words, or nil when the window has nothing to say about it.
    /// goal says the words of an area: a goal is reached, not shipped. Busy is not said here: the
    /// scene says what is wrong with the files over every screen (OfficeStore.trouble), and a
    /// screen that said it too would say it twice.
    static func refusal(_ result: OfficeResult, goal: Bool = false) -> String? {
        switch result.refusal {
        case .openChecklist: return Strings.format(Strings.officeDoneRefused, result.count)
        case .openCriteria: return Strings.format(goal ? Strings.officeReachRefused : Strings.officeShipRefused, result.count)
        case .shipped: return goal ? Strings.officeReachedNoChange : Strings.officeShippedNoChange
        case .heldCriterion: return Strings.officeCriterionHeld
        case .notFound: return Strings.officeGone
        default: return nil
        }
    }

    /// The same words for a change that moves cards between the Office and its archive.
    static func refusal(_ result: OfficeBookResult) -> String? {
        refusal(OfficeResult(result.book.office, refusal: result.refusal))
    }

    /// Small mono words, the Mono of Widgets.cs: quiet names, counts and marks.
    static func tiny(_ text: String, _ tone: Color) -> some View {
        Text(text)
            .font(Theme.mono(Theme.textTiny))
            .foregroundStyle(Lit(tone))
    }
}

extension View {
    /// The face of every chip (D-494), the style Chip of Windows: 6 inside on both sides, 18 high,
    /// on the Raised ground, no line. A chip of a value and a chip of a property both wear it.
    func officeChipFace() -> some View {
        padding(.horizontal, 6)
            .frame(height: 18)
            .background(Theme.raised)
    }
}
