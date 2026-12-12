import AikoKit
import SwiftUI

/// How every Office screen shows the data the same way: the colour and the icon of a deck, the
/// chip (D-476, D-494), the blocker mark (D-486) and the words of statuses and types. The twin of
/// OfficeLook.cs: a screen takes these from here, so the deck list, the deck, the card, focus,
/// roadmap and archive cannot drift apart.
@MainActor
enum OfficeLook {
    /// The colour of one of the thirteen deck colours (D-476). An unknown name is muted: a deck
    /// never takes a status colour.
    static func deckColour(_ name: String?) -> Color {
        switch name?.lowercased() {
        case "coral": return Theme.deckCoral
        case "olive": return Theme.deckOlive
        case "lime": return Theme.deckLime
        case "teal": return Theme.deckTeal
        case "cyan": return Theme.deckCyan
        case "sky": return Theme.deckSky
        case "steel": return Theme.deckSteel
        case "indigo": return Theme.deckIndigo
        case "violet": return Theme.deckViolet
        case "orchid": return Theme.deckOrchid
        case "lavender": return Theme.deckLavender
        case "rose": return Theme.deckRose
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
        case .doneCard: return Strings.officeDoneNoFocus
        case .notFound: return Strings.officeGone
        default: return nil
        }
    }

    /// The same words for a change that moves cards between the Office and its archive.
    static func refusal(_ result: OfficeBookResult) -> String? {
        refusal(OfficeResult(result.book.office, refusal: result.refusal))
    }

    /// The height of a line of text of this size on Windows: WPF lays Geist Mono in lines of 1.3
    /// of the size, on whole pixels (11 in 14, 12 in 16, 13 in 17).
    static func windowsLine(_ size: CGFloat) -> CGFloat {
        (size * 1.3).rounded()
    }

    /// The height of a line of text of this size here, as SwiftUI lays it.
    static func macLine(_ size: CGFloat) -> CGFloat {
        let font = Theme.monoFont(size)
        return ceil(font.ascender - font.descender + font.leading)
    }

    /// Small mono words, the Mono of Widgets.cs: quiet names, counts and marks.
    static func tiny(_ text: String, _ tone: Color) -> some View {
        Text(text)
            .font(Theme.mono(Theme.textTiny))
            .foregroundStyle(Lit(tone))
    }
}

/// The one chip of the window (D-494): Raised ground, Ink text 11, 18 high, 6 inside, no line.
struct OfficeChip: View {
    let text: String

    var body: some View {
        Text(text)
            .font(Theme.mono(Theme.textTiny))
            .foregroundStyle(Theme.ink)
            .lineLimit(1)
            .officeChipFace()
            .fixedSize()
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

/// One line of text that may be cut with an ellipsis, with a chip 8 to the right of it. The chip
/// stays whole and right after the text, also when the text is cut (D-494).
struct WithChip: View {
    let text: Text
    let chip: String?

    var body: some View {
        HStack(spacing: 8) {
            text
                .lineLimit(1)
                .truncationMode(.tail)
            if let chip {
                OfficeChip(text: chip)
                    .layoutPriority(1)
            }
        }
    }
}

/// The blocker mark (D-486): the road barrier and a word, in the colour of waiting.
struct BlockerMark: View {
    let word: String

    var body: some View {
        HStack(spacing: 0) {
            Barrier()
            OfficeLook.tiny(word, Theme.caution)
        }
    }
}

/// The road barrier of a blocker in the colour of waiting, 4 before what follows it.
struct Barrier: View {
    var body: some View {
        Glyph("road-barrier", .small, Theme.caution)
            .padding(.trailing, 4)
    }
}

extension View {
    /// Lines of text as high as on Windows: the room SwiftUI lacks goes half above and half below
    /// every line, so a panel of labels and hints keeps the rhythm of its twin.
    func windowsLines(_ size: CGFloat) -> some View {
        let extra = OfficeLook.windowsLine(size) - OfficeLook.macLine(size)
        return lineSpacing(max(0, extra)).padding(.vertical, extra / 2)
    }
}
