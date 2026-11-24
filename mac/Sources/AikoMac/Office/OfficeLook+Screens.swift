import AikoKit
import SwiftUI

/// What Focus, the Roadmap and the archive show the same way as on Windows: the type under a card.
extension OfficeLook {
    /// The type under a card when it is not a plain task; a blocker has its mark.
    @ViewBuilder static func typeTag(_ type: CardType) -> some View {
        switch type {
        case .task: EmptyView()
        case .blocker: BlockerMark(word: Strings.officeTypeBlocker)
        default: tiny(typeWord(type), Theme.quietText)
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

/// What an empty column says (D-518): «Пусто.», the words of an empty list of Focus, in quiet
/// text where the first row would stand.
struct EmptyColumnLine: View {
    var text = Strings.officeFocusEmpty

    var body: some View {
        Text(text)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(Theme.quietText)
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: 380, alignment: .leading)
            .padding(EdgeInsets(top: 10, leading: 16, bottom: 10, trailing: 16))
    }
}

/// A mark before a wrapped title: the place of a card in quiet text, or the done tick of the set.
enum TitleMark {
    case place(Int)
    case done
}

/// A title that wraps word by word, with marks before it and a real chip glued to its last word,
/// so the chip never starts a line (D-494). The twin of OfficeLook.WrappedWithChip: every line is
/// 19 high, 1.45 of the text, and the chip of 18 fits in it.
///
/// One Text with a chip made of spaces had lines of 17, a chip of 16.5 with uneven sides, and the
/// wrap did not count the chip, so it ran past the column. Here the chip is a view and the flow
/// measures it.
struct ChipTitle: View {
    let title: String
    var chip: String?
    var tone: Color = Theme.ink
    var marks: [TitleMark] = []

    /// The line of the mockups: round(13 × 1.45).
    static let lineHeight: CGFloat = 19

    var body: some View {
        let words = title.split(separator: " ", omittingEmptySubsequences: true).map(String.init)
        WordFlow(lineHeight: Self.lineHeight, space: Self.spaceWidth) {
            ForEach(Array(marks.enumerated()), id: \.offset) { _, mark in
                switch mark {
                case .place(let place): word("\(place).", Theme.quietText)
                case .done: Glyph("check", .small, Theme.positive)
                }
            }
            ForEach(Array(words.dropLast().enumerated()), id: \.offset) { _, text in
                word(text, tone)
            }
            HStack(spacing: 8) {
                word(words.last ?? "", tone)
                if let chip {
                    OfficeChip(text: chip)
                }
            }
            .fixedSize()
        }
        .accessibilityElement(children: .ignore)
        .accessibilityLabel(chip.map { title + ", " + $0 } ?? title)
    }

    private func word(_ text: String, _ colour: Color) -> some View {
        Text(text)
            .font(Theme.mono(Theme.textBody))
            .foregroundStyle(colour)
            .lineLimit(1)
            .fixedSize()
    }

    /// The width of one space of the text, the gap between two words.
    @MainActor private static let spaceWidth: CGFloat =
        (" " as NSString).size(withAttributes: [.font: Theme.monoFont(Theme.textBody)]).width
}

/// Pieces in lines of a fixed height, a space between two pieces, a new line when the next piece
/// does not fit. Each piece sits in the middle of its line.
private struct WordFlow: Layout {
    let lineHeight: CGFloat
    let space: CGFloat

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let rows = lines(subviews, width: proposal.width)
        let widest = rows.map(\.width).max() ?? 0
        return CGSize(width: proposal.width.map { min($0, widest) } ?? widest, height: CGFloat(rows.count) * lineHeight)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        for (number, row) in lines(subviews, width: bounds.width).enumerated() {
            let middle = bounds.minY + (CGFloat(number) + 0.5) * lineHeight
            for (index, x) in row.pieces {
                let size = subviews[index].sizeThatFits(.unspecified)
                subviews[index].place(
                    at: CGPoint(x: bounds.minX + x, y: middle), anchor: .leading,
                    proposal: ProposedViewSize(size))
            }
        }
    }

    private struct Row {
        var pieces: [(index: Int, x: CGFloat)] = []
        var width: CGFloat = 0
    }

    private func lines(_ subviews: Subviews, width: CGFloat?) -> [Row] {
        let limit = width ?? .infinity
        var rows: [Row] = [Row()]
        for index in subviews.indices {
            let size = subviews[index].sizeThatFits(.unspecified)
            var row = rows[rows.count - 1]
            let x = row.pieces.isEmpty ? 0 : row.width + space
            if !row.pieces.isEmpty && x + size.width > limit {
                rows.append(Row(pieces: [(index, 0)], width: size.width))
                continue
            }
            row.pieces.append((index, x))
            row.width = x + size.width
            rows[rows.count - 1] = row
        }
        return rows
    }
}
