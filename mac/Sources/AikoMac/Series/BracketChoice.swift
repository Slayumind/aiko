import AikoKit
import SwiftUI

/// A choice written as text (DESIGN, «Выбранное — в квадратных скобках»): «[день] месяц». The
/// chosen word is ink in brackets; the others are muted, grow brighter under the mouse and are
/// picked by a click. Where it has less room than its words, the words go on the next line, flush
/// with the first (D-579). The twin of BracketChoice.cs.
struct BracketChoice: View {
    let words: [String]
    /// The place of the chosen word; nil for none.
    let chosen: Int?
    var size = Theme.textSmall
    /// A click on the chosen word takes the choice away, and picked says nil.
    var clears = false
    /// The agents the words name, by place: each word has the sign of its agent before it, in the tone
    /// of the word. Empty for words that name none.
    var agents: [String] = []
    let picked: (Int?) -> Void

    var body: some View {
        Flow(gap: Theme.wordGap) {
            ForEach(Array(words.enumerated()), id: \.offset) { at, word in
                BracketWord(
                    word: word, chosen: at == chosen, agent: agents.indices.contains(at) ? agents[at] : "", size: size,
                    fixed: at == chosen && !clears
                ) {
                    picked(at == chosen ? nil : at)
                }
            }
        }
    }

    /// The chosen word in brackets, the others as they are, for a text that is not a control.
    static func bracketed(_ word: String, _ chosen: Bool) -> String { chosen ? "[" + word + "]" : word }

    /// The tone of a word of a choice that is not a control: ink when chosen, muted when not.
    static func tone(_ chosen: Bool) -> Color { chosen ? Theme.ink : Theme.muted }
}

/// One word of a choice.
struct BracketWord: View {
    let word: String
    let chosen: Bool
    /// The agent whose sign stands before the word, inside the brackets: «[✳ Claude]». Empty for none.
    var agent = ""
    var size = Theme.textSmall
    /// The chosen word of a choice that always has one: it takes no click.
    var fixed = false
    let pick: () -> Void

    @State private var hovered = false

    var body: some View {
        let tone = chosen || hovered ? Theme.ink : Theme.muted

        return HStack(spacing: 0) {
            if AgentSign.has(agent) {
                if chosen { Text("[") }
                AgentSign(agent: agent, tone: tone).padding(.trailing, Theme.space6)
                Text(chosen ? word + "]" : word)
            } else {
                Text(BracketChoice.bracketed(word, chosen))
            }
        }
        .font(Theme.mono(size))
        .foregroundStyle(tone)
        .lineLimit(1)
        .contentShape(Rectangle())
        .onHoverFading { hovered = $0 && !fixed }
        .onTapGesture { if !fixed { pick() } }
    }
}

/// Elements one after another that go on the next line when the row is full. The twin of WrapPanel.
struct Flow: Layout {
    var gap: CGFloat = 8
    var lineGap: CGFloat = 4

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let places = places(subviews, room: proposal.width ?? .infinity)
        return CGSize(width: places.map(\.maxX).max() ?? 0, height: places.map(\.maxY).max() ?? 0)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        for (view, box) in zip(subviews, places(subviews, room: bounds.width)) {
            view.place(at: CGPoint(x: bounds.minX + box.minX, y: bounds.minY + box.minY), proposal: ProposedViewSize(box.size))
        }
    }

    private func places(_ subviews: Subviews, room: CGFloat) -> [CGRect] {
        var at = CGPoint.zero
        var line: CGFloat = 0
        return subviews.map { view in
            var size = view.sizeThatFits(.unspecified)
            if at.x > 0, at.x + size.width > room + 0.5 {
                at = CGPoint(x: 0, y: at.y + line + lineGap)
                line = 0
            }
            size.width = min(size.width, room)
            let box = CGRect(origin: at, size: size)
            at.x += size.width + gap
            line = max(line, size.height)
            return box
        }
    }
}
