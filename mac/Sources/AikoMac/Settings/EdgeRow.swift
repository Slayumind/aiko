import SwiftUI

/// One row of a list on a settings page (.rows of the mockup): words, a quiet word at the right of the
/// column and quiet words under them. The words keep the column of the page, and the ground of the
/// chosen row and the line of the focus reach both edges of the page. A row that can be chosen is a
/// stop of the keyboard. The twin of EdgeList.cs.
struct EdgeRow: View {
    let words: String
    var aside: String?
    var under: String?
    var chosen = false
    /// What a click, Space or Return does; nil for a row that only shows.
    var pick: (() -> Void)?

    @Environment(\.settingsPageWidth) private var page
    @State private var hovering = false
    @FocusState private var focused: Bool

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            HStack(alignment: .firstTextBaseline, spacing: Theme.space14) {
                Text(words)
                    .foregroundStyle(chosen || hovering ? Theme.ink : Theme.muted)
                    .truncationMode(.tail)
                Spacer(minLength: 0)
                if let aside {
                    Text(aside).foregroundStyle(Theme.quietText).fixedSize()
                }
            }
            .font(Theme.mono(Theme.textSmall))
            .lineLimit(1)
            if let under { QuietHint(under) }
        }
        .padding(.vertical, Theme.space4)
        .background(alignment: .leading) { ground.frame(width: page).offset(x: -Theme.pageGutter) }
        .contentShape(Rectangle())
        .onHoverFading { hovering = $0 && pick != nil }
        .onTapGesture { pick?() }
        .focusable(pick != nil)
        .focused($focused)
        .focusEffectDisabled()
        .onKeyPress(keys: [.space, .return], phases: .down) { _ in
            guard let pick else { return .ignored }
            pick()
            return .handled
        }
        .accessibilityElement(children: .ignore)
        .accessibilityLabel([words, aside, under].compactMap { $0 }.joined(separator: ", "))
        .accessibilityAddTraits(pick == nil ? [] : chosen ? [.isButton, .isSelected] : .isButton)
        .accessibilityAction(.default) { pick?() }
    }

    private var ground: some View {
        Rectangle()
            .fill(chosen ? Theme.raised : .clear)
            .overlay { if focused { Rectangle().strokeBorder(Theme.ink, lineWidth: Theme.ruleLine) } }
    }
}

/// Words that do something on a page and are a stop of the keyboard. The twin of Widgets.TextStop.
struct TextStop: View {
    let words: String
    let press: () -> Void

    @State private var hovering = false
    @FocusState private var focused: Bool

    var body: some View {
        Text(words)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(hovering ? Theme.muted : Theme.quietText)
            .contentShape(Rectangle())
            .onHoverFading { hovering = $0 }
            .onTapGesture(perform: press)
            .focusable()
            .focused($focused)
            .focusEffectDisabled()
            .onKeyPress(keys: [.space, .return], phases: .down) { _ in
                press()
                return .handled
            }
            .focusRing(focused)
            .accessibilityAddTraits(.isButton)
            .accessibilityAction(.default, press)
    }
}

/// Fields side by side, each in a half of the column, so the last one ends at the edge of the frames
/// above. Where a half has less than 220 they stand one under the other. A field alone takes the width
/// it would have beside another one. The twin of FieldPair.cs.
struct FieldPair: Layout {
    private static let leastWidth: CGFloat = 220

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let width = proposal.width ?? 2 * Self.leastWidth + Theme.pageGutter
        let (field, beside) = split(width)
        let heights = subviews.map { $0.sizeThatFits(ProposedViewSize(width: field, height: nil)).height }
        return CGSize(width: width, height: beside ? heights.max() ?? 0 : heights.reduce(0, +))
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        let (field, beside) = split(bounds.width)
        var at = bounds.origin
        for view in subviews {
            let size = ProposedViewSize(width: field, height: nil)
            view.place(at: at, proposal: size)
            if beside {
                at.x += field + Theme.pageGutter
            } else {
                at.y += view.sizeThatFits(size).height
            }
        }
    }

    private func split(_ width: CGFloat) -> (width: CGFloat, beside: Bool) {
        width >= 2 * Self.leastWidth + Theme.pageGutter ? ((width - Theme.pageGutter) / 2, true) : (width, false)
    }
}
