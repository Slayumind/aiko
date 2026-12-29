import AikoKit
import SwiftUI

/// A text of the Office in the line of the mockups, 1.45 of the type, so wrapped titles and lists
/// breathe as there. Under the mouse of its row it grows one step brighter (Lit).
struct SmallText: View {
    let text: String
    let tone: Color
    var size = Theme.textSmall
    var weight = Font.Weight.regular
    /// One line cut with an ellipsis instead of a text that wraps.
    var cut = false

    init(_ text: String, _ tone: Color, size: CGFloat = Theme.textSmall, weight: Font.Weight = .regular, cut: Bool = false) {
        self.text = text
        self.tone = tone
        self.size = size
        self.weight = weight
        self.cut = cut
    }

    var body: some View {
        let extra = WrappedText.extra(size)
        Text(text)
            .font(Theme.mono(size, weight: weight))
            .foregroundStyle(Lit(tone))
            .lineSpacing(extra)
            .lineLimit(cut ? 1 : nil)
            .truncationMode(.tail)
            .fixedSize(horizontal: false, vertical: true)
            .padding(.vertical, extra / 2)
    }
}

/// A row that answers a click and grows brighter under the mouse.
struct ClickRow<Content: View>: View {
    let click: () -> Void
    @ViewBuilder let content: () -> Content

    @State private var hovered = false

    var body: some View {
        content()
            .lit(hovered)
            .contentShape(Rectangle())
            .onHoverFading { hovered = $0 }
            .onTapGesture(perform: click)
    }
}

extension View {
    /// A click on the empty space of a screen. It stands behind the content, so it never hears a click
    /// meant for a row.
    func emptyClick(_ click: @escaping () -> Void) -> some View {
        background { Color.clear.contentShape(Rectangle()).onTapGesture(perform: click) }
    }
}

/// The small parts the Plan and the decks draw in their columns and panels, in the look of the
/// series (DESIGN, «Направление экранов»). The twin of PlanLook.cs.
enum PlanLook {
    /// The room between the sign and the text of a row.
    static let signGap: CGFloat = 6

    /// The step above the head of a group in a column: of a deck on the Plan, of a release in a deck.
    static let headStep = Theme.space8

    /// The step above a release by months, which has no head over it.
    static let releaseStep = Theme.space6

    /// The column of signs of the lines of the panel: «16/20».
    static let lineSign: CGFloat = 40

    /// The room between two columns of a board.
    static let columnGap: CGFloat = 22

    /// The narrowest a column of the Plan or a deck gets; past that the board scrolls sideways (D-595).
    /// D-595 says 220; 218 lets three columns fit whole beside the column of a window of 1000, as on the mockup.
    static let columnMin: CGFloat = 218

    /// Where the head of a screen stands: on the edge of the page, with the same air above and under
    /// it on every screen of the Office (D-609).
    static let head = EdgeInsets(top: 20, leading: Theme.pageGutter, bottom: 16, trailing: Theme.pageGutter)

    /// The meta of a row: nothing for a card, «N/M» of the criteria of a release, «цель · N/M» of a
    /// goal.
    static func meta(_ row: PlanRow, _ scale: PlanScale) -> String? {
        guard scale == .month else { return nil }
        return row.goal ? Strings.format(Strings.planGoalMeta, ratio(row)) : ratio(row)
    }

    /// «13/28».
    static func ratio(_ row: PlanRow) -> String { "\(row.ticked)/\(row.total)" }

    /// «7 из 10».
    static func countOf(_ part: Int, _ all: Int) -> String { Strings.format(Strings.planCountOf, part, all) }

    /// Why a column of the Plan is empty and what to do (AIKO-623, D-588). An empty week right after
    /// a new week says that its unfinished cards went first into Later. With no deck anywhere the
    /// first column says where cards come from, and the others are quiet (D-602); with decks and no
    /// card yet it says how to make the first card.
    static func emptyWords(_ scale: PlanScale, _ column: Int, carried: Int, noDecks: Bool = false, noCards: Bool = false) -> String {
        if noDecks { return column == 0 ? Strings.planNoDecks : "" }
        switch (scale, column) {
        case (.day, _) where noCards: return column == 0 ? InputMap.fill(Strings.planNoCards) : ""
        case (.day, 0): return Strings.planEmptyToday
        case (.day, 1): return Strings.officeEmptyTomorrow
        case (.day, _): return carried > 0 ? Strings.format(Strings.planWeekCarried, carried) : Strings.planEmptyWeek
        case (.month, 0): return Strings.planEmptyThisMonth
        case (.month, 1): return Strings.planEmptyNextMonth
        case (.month, _): return InputMap.fill(Strings.planEmptyLaterMonths)
        }
    }
}

/// A row of any list of the series: the sign, the title that wraps and the meta on the right. What is
/// not chosen while something else is goes under the veil (D-609). under: what stands below the title
/// in a taller row, as the line and the bar of a release by months.
struct PlanRowView: View {
    let sign: StateSign?
    let title: String
    let done: Bool
    var meta: String?
    var lit = true
    var selected = false
    var under: AnyView?
    /// false in a list where no row can have a sign: its titles start at the edge of the column.
    var signs = true

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            line
            if let under { under.padding(.leading, signs ? SignMark.columnWidth + PlanLook.signGap : 0) }
        }
        .padding(.vertical, under == nil ? 0 : PlanLook.releaseStep)
        // A chosen row stands on a plate of Raised that reaches half of the gap between two columns
        // on both sides (D-628, Cyberlution); the words keep their places.
        .padding(.horizontal, selected ? Theme.space10 : 0)
        .background(selected ? Theme.raised : Color.clear)
        .padding(.horizontal, selected ? -Theme.space10 : 0)
        .shaded(!lit)
        .tip(title)
    }

    private var line: some View {
        HStack(alignment: .firstTextBaseline, spacing: 0) {
            if signs { SignCell(sign: sign) }
            SmallText(title, selected ? Theme.ink : done ? Theme.quietText : Theme.muted)
                .padding(.leading, signs ? PlanLook.signGap : 0)
                .frame(maxWidth: .infinity, alignment: .leading)
            if let meta {
                SmallText(meta, Theme.quietText).fixedSize().padding(.leading, PlanLook.signGap)
            }
        }
    }
}

/// The column of signs of a row, as wide with a sign as without one.
struct SignCell: View {
    let sign: StateSign?

    var body: some View {
        ZStack(alignment: Alignment(horizontal: .leading, vertical: .firstTextBaseline)) {
            SmallText(" ", Theme.quietText)
            if let sign { SignMark(sign: sign, inColumn: false) }
        }
        .frame(width: SignMark.columnWidth, alignment: .leading)
    }
}

/// The icon of a deck in its colour on the line of its name; «Другое» has the box in Muted.
struct DeckIcon: View {
    let deck: OfficeDeck?
    var size = GlyphSize.list
    /// The tone of «Другое». A list that names the colours of a chart gives the grey of its bar.
    var rest = Theme.muted

    var body: some View {
        Group {
            if let deck { OfficeLook.deckIcon(deck, size) } else { Glyph("box", size, rest) }
        }
        .alignmentGuide(.firstTextBaseline) { $0.height - 2 }
    }
}

/// The head of a deck group: its icon over the column of signs, its name over the titles and its
/// count on the right. Selected, the name is in brackets and ink. No count when the title above
/// already says the same number.
struct DeckHeadView: View {
    let deck: OfficeDeck?
    let name: String
    let count: Int?
    let selected: Bool
    let click: () -> Void

    var body: some View {
        ClickRow(click: click) {
            HStack(alignment: .firstTextBaseline, spacing: 0) {
                DeckIcon(deck: deck).frame(width: SignMark.columnWidth)
                SmallText(BracketChoice.bracketed(name, selected), selected ? Theme.ink : Theme.muted, weight: .medium, cut: true)
                    .padding(.leading, PlanLook.signGap)
                Spacer(minLength: 8)
                if let count { SmallText("\(count)", Theme.quietText).fixedSize() }
            }
        }
        .padding(.top, PlanLook.headStep)
        .padding(.bottom, 4)
    }
}

/// A quiet label of a panel, such as «Критерии», with the step above it.
struct PanelLabel: View {
    let text: String
    var first = false

    init(_ text: String, first: Bool = false) {
        self.text = text
        self.first = first
    }

    var body: some View {
        SmallText(text, Theme.quietText, size: Theme.textBody).padding(.top, first ? 0 : 12)
    }
}

/// A word and its value in ink, as «Взято 10 из 10». The word stands at the first line of a value
/// that wraps.
struct PanelPair: View {
    let word: String
    let value: String
    var wordWidth: CGFloat = 82

    var body: some View {
        HStack(alignment: .top, spacing: 0) {
            SmallText(word, Theme.quietText, size: Theme.textBody, cut: true)
                .padding(.trailing, 8)
                .frame(width: wordWidth, alignment: .leading)
            SmallText(value, Theme.ink, size: Theme.textBody).frame(maxWidth: .infinity, alignment: .leading)
        }
    }
}

/// A line of a list in a panel: the sign of a card or the count of a release in its column, the title
/// muted and ink under the mouse.
struct PanelLine: View {
    let sign: StateSign?
    let mark: String
    let title: String
    let click: () -> Void

    var body: some View {
        ClickRow(click: click) {
            HStack(alignment: .firstTextBaseline, spacing: PlanLook.signGap) {
                Group {
                    if let sign { SignMark(sign: sign) } else { SmallText(mark, Theme.quietText).fixedSize() }
                }
                .frame(width: PlanLook.lineSign)
                SmallText(title, Theme.muted).frame(maxWidth: .infinity, alignment: .leading)
            }
        }
        .padding(.top, 4)
    }
}

/// The one empty state of the Office: small quiet words, at most 420 wide. step: in an empty column,
/// what the first row of the columns beside it has above it, so the words stand on its line.
struct EmptyWords: View {
    let text: String
    let step: CGFloat

    init(_ text: String, step: CGFloat = 0) {
        self.text = text
        self.step = step
    }

    var body: some View {
        SmallText(text, Theme.quietText).frame(maxWidth: 420, alignment: .leading).padding(.top, step)
    }
}

/// A word of Aiko on a page, after a hairline at the left as a quote: «Мы молодцы» (D-591).
struct Quote: View {
    let words: String
    var tone = Theme.ink
    var size = Theme.textSmall

    var body: some View {
        SmallText(words, tone, size: size)
            .padding(.leading, 12)
            .overlay(alignment: .leading) { Rule(down: true) }
    }
}
