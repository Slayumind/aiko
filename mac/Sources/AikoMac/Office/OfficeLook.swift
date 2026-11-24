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

    /// The name of a column of the deck screen.
    static func columnName(_ status: CardStatus) -> String {
        switch status {
        case .backlog: return Strings.officeColumnBacklog
        case .todo: return Strings.officeColumnTodo
        case .done: return Strings.officeColumnDone
        }
    }

    static func typeWord(_ type: CardType) -> String {
        switch type {
        case .debt: return Strings.officeTypeDebt
        case .idea: return Strings.officeTypeIdea
        case .blocker: return Strings.officeTypeBlocker
        case .task: return Strings.officeTypeTask
        }
    }

    /// Why a change was refused, in words, or nil when the window has nothing to say about it.
    /// goal says the words of an area: a goal is reached, not shipped.
    static func refusal(_ result: OfficeResult, goal: Bool = false) -> String? {
        switch result.refusal {
        case .openChecklist: return Strings.format(Strings.officeDoneRefused, result.count)
        case .openCriteria: return Strings.format(goal ? Strings.officeReachRefused : Strings.officeShipRefused, result.count)
        case .busy: return Strings.officeBusy
        default: return nil
        }
    }

    /// Small mono words, the Mono of Widgets.cs: quiet names, counts and marks.
    static func tiny(_ text: String, _ tone: Color) -> some View {
        Text(text)
            .font(Theme.mono(Theme.textTiny))
            .foregroundStyle(tone)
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
            .padding(.horizontal, 6)
            .frame(height: 18)
            .background(Theme.raised)
            .fixedSize()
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
