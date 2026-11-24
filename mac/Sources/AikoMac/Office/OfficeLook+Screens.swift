import AikoKit
import SwiftUI

/// What Focus, the Roadmap and the archive show the same way as on Windows: a title that wraps
/// with the chip after its last word, the type under a card, the moved mark of a release, and the
/// days and months in the words of the window.
extension OfficeLook {
    /// A text of strings.json with its words and days filled in the language of the window.
    static func dated(_ text: String, _ values: DatedValue...) -> String {
        OfficeDates.fill(text, values, Strings.language)
    }

    static func day(_ day: DateOnly, _ pattern: String) -> String {
        OfficeDates.format(day, pattern, Strings.language)
    }

    /// "48 карточек", "1 card": the Russian forms count by the last digits (21 карточка).
    static func cards(_ count: Int) -> String {
        let form: String
        if Strings.language == .russian {
            let tens = count % 100
            let ones = count % 10
            form = (11...14).contains(tens) ? Strings.officeCardsMany
                : ones == 1 ? Strings.officeCardsOne
                : (2...4).contains(ones) ? Strings.officeCardsFew
                : Strings.officeCardsMany
        } else {
            form = count == 1 ? Strings.officeCardsOne : Strings.officeCardsMany
        }
        return Strings.format(form, count)
    }

    /// A title that wraps, with marks before it and the chip after its last word, as one text: the
    /// chip of D-494 stands in the line, on the Raised ground in Ink.
    static func wrappedWithChip(_ title: String, chip: String?, tone: Color, before: [(String, Color)] = []) -> Text {
        var text = AttributedString()
        for (words, colour) in before {
            var part = AttributedString(words)
            part.foregroundColor = colour
            text += part
        }

        var name = AttributedString(title)
        name.foregroundColor = tone
        text += name
        if let chip {
            text += AttributedString("\u{00A0}")
            var mark = AttributedString("\u{00A0}\(chip)\u{00A0}")
            mark.font = Theme.mono(Theme.textTiny)
            mark.foregroundColor = Theme.ink
            mark.backgroundColor = Theme.raised
            text += mark
        }

        return Text(text).font(Theme.mono(Theme.textBody))
    }

    /// The type under a card when it is not a plain task; a blocker has its mark.
    @ViewBuilder static func typeTag(_ type: CardType) -> some View {
        switch type {
        case .task: EmptyView()
        case .blocker: BlockerMark(word: Strings.officeTypeBlocker)
        default: tiny(typeWord(type), Theme.quietText)
        }
    }

    /// The month of a release that was a promise of a month that is over, or the month the owner
    /// last moved it from; nil when it never moved.
    static func movedFrom(_ release: OfficeRelease, _ today: DateOnly) -> String? {
        OfficeReleases.isOverdue(release, today) ? release.month : release.moves.last?.from
    }

    /// Every move of a release, one a line, for the tip of the moved mark.
    static func moves(_ release: OfficeRelease) -> String {
        release.moves.map { move in
            let from = OfficeDates.monthName(move.from, genitive: true, Strings.language)
            if let to = move.to {
                return dated(Strings.officeMove, .text(from), .text(OfficeDates.monthName(to, genitive: false, Strings.language)), .day(move.on))
            }
            return dated(Strings.officeMoveLater, .text(from), .day(move.on))
        }.joined(separator: "\n")
    }
}

/// "moved from October" in Caution with the clock mark; its tip holds every move.
struct MovedMark: View {
    let release: OfficeRelease
    let today: DateOnly

    var body: some View {
        if let from = OfficeLook.movedFrom(release, today) {
            HStack(spacing: 5) {
                Glyph("pending", .small, Theme.caution)
                OfficeLook.tiny(
                    Strings.format(Strings.officeMovedFrom, OfficeDates.monthName(from, genitive: true, Strings.language)),
                    Theme.caution)
            }
            .padding(.top, 2)
            .tip(release.moves.isEmpty ? "" : OfficeLook.moves(release))
        }
    }
}

/// The icon of a deck before the lines of a row: 18 wide with 8 after it, its name in the tip.
struct DeckMark: View {
    let deck: OfficeDeck?

    var body: some View {
        OfficeLook.deckIcon(deck, .medium)
            .padding(.top, 1)
            .frame(width: 18, alignment: .leading)
            .tip(deck?.name ?? "")
    }
}
