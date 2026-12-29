import AikoKit
import SwiftUI

/// The left column of the window from two branches (D-595), the twin of the column of
/// TerminalPanel.cs and TerminalPanel.TitleBar.cs: the pair of the branches at the top, Agents and
/// Office; its middle is the list of agents of an environment or the column of decks; at the bottom
/// the pair of the environments, or Plan and Dashboard in the Office.
struct ColumnView: View {
    @ObservedObject var state: TerminalState

    var body: some View {
        VStack(spacing: 0) {
            ChipPair(chips: branches)
            line
                .onGeometryChange(for: CGFloat.self, of: { $0.frame(in: .named("column")).maxY }) { state.listTopForCheck = $0 }
            Group {
                if let scene = state.scene { DeckLegend(scene: scene) } else { SessionListView(state: state) }
            }
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
            line
            ChipPair(chips: state.scene == nil ? environments : lenses)
        }
        .coordinateSpace(name: "column")
        .background(Theme.background)
        .overlay(alignment: .trailing) { Rule(down: true) }
    }

    /// A line across the column ends at the line down its right edge: a hairline is see-through, and the
    /// place the two would share was brighter. The twin of Rule.EndsAtLine.
    private var line: some View {
        Rule().padding(.trailing, Theme.ruleLine)
    }

    private var face: AikoFace? {
        BranchChips.face(state.agents, rooms: state.tabs.map(\.room), fullest: state.tabs.map(\.limit?.percent), persona: state.persona)
    }

    private var branches: [ChipLook] {
        let agents = state.agents
        let inOffice = state.scene != nil
        return [
            ChipLook(
                word: Strings.branchAgents, chosen: !inOffice, icon: .face(face),
                mark: BranchChips.mark(agents), tip: tip(Strings.branchAgents, .agents, BranchChips.row(agents))
            ) { state.onBranch?(.agents) },
            ChipLook(
                word: Strings.office, chosen: inOffice, icon: .glyph(BranchChips.officeIcon), tip: tip(Strings.office, .office, "")
            ) { state.onBranch?(.office) },
        ]
    }

    private var lenses: [ChipLook] {
        [
            ChipLook(word: Strings.officePlan, chosen: state.lens == .plan, icon: .glyph("plan-list")) { state.onLens?(.plan) },
            ChipLook(word: Strings.officeDashboard, chosen: state.lens == .dashboard, icon: .glyph("poll-vertical")) { state.onLens?(.dashboard) },
        ]
    }

    /// The chip of an environment: its name, its limit from 50 % (D-597), and on a chip that is not
    /// chosen the mark of its agents by the rule of the Agents chip (D-600). The tip has the full
    /// row of the agents only when somebody is there; the name alone the chip says itself.
    private var environments: [ChipLook] {
        state.tabs.map { tab in
            ChipLook(
                word: tab.name, chosen: tab.selected, mark: tab.selected ? nil : BranchChips.mark(tab.sessions),
                percent: BranchChips.percent(tab.limit?.percent), agent: tab.limit?.agent ?? "", step: BranchChips.tone(tab.limit?.percent),
                tip: BranchChips.row(tab.sessions)
            ) { state.onEnvironment?(tab.name) }
        }
    }

    /// «Агенты · Cmd+1», and the full row of the states on its own line when there is one.
    private func tip(_ name: String, _ key: InputAction, _ row: String) -> String {
        Strings.format(Strings.branchTip, name, InputMap.key(key)) + (row.isEmpty ? "" : "\n" + row)
    }
}

/// What one chip of the column shows.
struct ChipLook {
    enum Icon {
        case none
        case glyph(String)
        /// The chibi of the most important state, or square-terminal without a persona (D-199).
        case face(AikoFace?)
    }

    let word: String
    let chosen: Bool
    var icon = Icon.none
    var mark: ChipMark?
    var percent: String?
    /// The agent whose limit it is, where the environment has two.
    var agent = ""
    var step = LimitStep.plain
    var tip = ""
    let pick: () -> Void
}

/// Chips side by side with 8 between them: equal, or by what they hold when a content does not fit
/// in an equal one (BranchChips.shares).
struct ChipPair: View {
    let chips: [ChipLook]

    var body: some View {
        ChipShares(gap: 8, chosen: chips.firstIndex(where: \.chosen) ?? -1) {
            ForEach(Array(chips.enumerated()), id: \.offset) { _, chip in
                ChipView(look: chip)
            }
        }
        .padding(.horizontal, 16)
        .padding(.vertical, 12)
    }
}

/// One chip (D-595): a thin frame of Hairline with the text quiet; the chosen one has the frame and
/// the text in Ink and no ground. A glyph takes the tone of its text; the face is a picture and
/// keeps its colours. A narrow chip drops the sign of the agent first, then the percent, then the mark.
private struct ChipView: View {
    let look: ChipLook

    @State private var hovered = false

    var body: some View {
        let tone = look.chosen ? Theme.ink : Theme.quietText
        // The widest that fits: all of it, then without the sign of the agent, without the percent, and
        // the name alone.
        ViewThatFits(in: .horizontal) {
            content(tone, percent: true, mark: true, who: true)
            content(tone, percent: true, mark: true)
            content(tone, percent: false, mark: true)
            content(tone, percent: false, mark: false)
            content(tone, percent: false, mark: false, cut: true)
        }
        .padding(.horizontal, 6)
        .frame(maxWidth: .infinity)
        .frame(height: 28)
        .overlay(Rectangle().strokeBorder(Lit(look.chosen ? Theme.ink : Theme.hairline), lineWidth: Theme.iconLine))
        .lit(hovered && !look.chosen)
        .contentShape(Rectangle())
        .onHoverFading { hovered = $0 }
        .onTapGesture(perform: look.pick)
        .tip(look.tip)
    }

    private func content(_ tone: Color, percent: Bool, mark: Bool, who: Bool = false, cut: Bool = false) -> some View {
        HStack(spacing: 0) {
            icon(tone)
            Text(look.word)
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Lit(tone))
                .lineLimit(1)
                .truncationMode(.tail)
                .fixedSize(horizontal: !cut, vertical: false)
            if percent, let words = look.percent {
                if who, AgentSign.has(look.agent) {
                    AgentSign(agent: look.agent, tone: LimitTint.name(look.step)).padding(.leading, 6).padding(.trailing, -4)
                }
                Text(words)
                    .font(Theme.mono(Theme.textSmall))
                    .foregroundStyle(LimitTint.name(look.step))
                    .fixedSize()
                    .padding(.leading, 8)
            }
            if mark, let sign = look.mark {
                CountedSign(sign: sign.sign, count: sign.count).padding(.leading, 6)
            }
        }
    }

    @ViewBuilder private func icon(_ tone: Color) -> some View {
        switch look.icon {
        case .none:
            EmptyView()
        case .glyph(let name):
            Glyph(name, .list, tone).padding(.trailing, 6)
        case .face(let face):
            ZStack {
                if let face {
                    TurningFace(face: face, size: GlyphSize.medium.rawValue)
                } else {
                    Glyph(BranchChips.noFaceIcon, .list, tone)
                }
            }
            .frame(width: GlyphSize.medium.rawValue, height: GlyphSize.medium.rawValue)
            // A new face fades in over the old one only when the most important state changed.
            .animation(Motion.curve(Motion.standard, Motion.screen), value: face)
            .padding(.trailing, 6)
        }
    }
}

/// The widths of the chips of a pair by the rule of the core. A chip is weighed with all it holds.
private struct ChipShares: Layout {
    let gap: CGFloat
    let chosen: Int

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        CGSize(width: proposal.width ?? 0, height: subviews.map { $0.sizeThatFits(.unspecified).height }.max() ?? 0)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        guard !subviews.isEmpty else { return }
        let room = bounds.width - gap * CGFloat(subviews.count - 1)
        // In whole points, as the edges below: half a point less would cut the word of the chosen chip.
        let needs = subviews.map { Double($0.sizeThatFits(.unspecified).width.rounded(.up)) }
        let shares = BranchChips.shares(Double(room), needs, chosen: chosen)
        let all = max(shares.reduce(0, +), .ulpOfOne)
        var left: CGFloat = 0
        for (view, share) in zip(subviews, shares) {
            let width = room * share / all
            // Both edges on whole points, so the frames of the chips stay sharp.
            let (from, to) = (left.rounded(), (left + width).rounded())
            view.place(at: CGPoint(x: bounds.minX + from, y: bounds.minY), proposal: ProposedViewSize(width: to - from, height: bounds.height))
            left += width + gap
        }
    }
}
