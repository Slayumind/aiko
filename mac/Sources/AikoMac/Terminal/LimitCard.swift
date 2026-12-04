import AikoKit
import SwiftUI

/// The limits of one environment for its card, the twin of LimitCardView in LimitCard.cs: the words
/// of the card of limits (nil while nothing is read yet) and whether it asks Anthropic itself.
struct LimitCardItem: Equatable {
    let environment: String
    let block: EnvironmentBlock?
    let direct: Bool
}

/// The card of limits as the window shows it: its limits, its width in the room of the window, and
/// the state and limit of the chosen environment (quiet and nil for another one).
struct LimitsPop: Equatable {
    let item: LimitCardItem
    let width: CGFloat
    let signal: WindowSignal
    let percent: Int?
}

/// The card under the tab of an environment, in its own view over the terminal: the window holds
/// it at the left edge of the tab, under the bar. The pointer on the card keeps it open.
struct LimitsPopView: View {
    @ObservedObject var state: TerminalState

    var body: some View {
        if let pop = state.limits {
            LimitCardView(item: pop.item, width: pop.width, signal: pop.signal, percent: pop.percent) { environment in
                state.onSignIn?(environment)
            }
            // It stands on the line under the bar, with no gap (D-541).
            .padding(.trailing, 12)
            .padding(.bottom, 12)
            .onHover { inside in state.onLimitsHover?(inside) }
        }
    }
}

/// The card of limits that opens under the tab of an environment while the pointer rests on it
/// (D-535), the twin of LimitCard.cs: the name and what the environment does, one line per limit,
/// and who it is. It took the place of the open header under the title bar (D-373, D-376).
struct LimitCardView: View {
    let item: LimitCardItem
    let width: CGFloat
    /// The state and limit of the chosen environment; another one passes quiet and nil, and its
    /// card says only what its own card of limits says.
    let signal: WindowSignal
    let percent: Int?
    let onSignIn: (String) -> Void

    static let width: CGFloat = 460
    static let minWidth: CGFloat = 300

    /// Under this width the card names its limit windows short: "5 h" for "5 hours".
    static let compactBelow: CGFloat = 440
    static let rowHeight: CGFloat = 24

    /// The width of the card in a room of this width: whole when it fits, never under the minimum.
    static func widthFor(_ room: CGFloat) -> CGFloat { min(max(room, minWidth), width) }

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            head
            if let block = item.block {
                VStack(alignment: .leading, spacing: 0) {
                    if block.rows.isEmpty {
                        Text(block.note)
                            .font(Theme.mono(Theme.textSmall))
                            .foregroundStyle(Lit(Theme.muted))
                            .fixedSize(horizontal: false, vertical: true)
                            .padding(.top, 4)
                    }
                    // The names, the times and the tone words share their widths, so the bars line up.
                    Grid(alignment: .leading, horizontalSpacing: 0, verticalSpacing: 0) {
                        ForEach(Array(block.rows.enumerated()), id: \.offset) { _, row in
                            LimitLine(row: row, compact: width < Self.compactBelow)
                        }
                    }
                }
                .padding(.top, 4)
                profile(block)
            }
        }
        .padding(12)
        .frame(width: width, alignment: .topLeading)
        .floatingPanel()
    }

    /// The name, and at the right end the state of the environment as a sign and a word, or
    /// "Sign in" when its account is not connected.
    private var head: some View {
        HStack(spacing: 0) {
            Text(item.environment)
                .font(Theme.mono(Theme.textBody, weight: .medium))
                .foregroundStyle(Theme.ink)
                .lineLimit(1)
                .truncationMode(.tail)
            Spacer(minLength: 0)
            if let block = item.block {
                if let mark = headState(block) {
                    mark.padding(.leading, 12)
                }
                if block.needsSignIn {
                    Text(Strings.signIn)
                        .font(Theme.mono(Theme.textTiny))
                        .foregroundStyle(Theme.ink)
                        .underline()
                        .tip(Strings.stateSignInNeeded)
                        .onTapGesture { onSignIn(item.environment) }
                        .padding(.leading, 12)
                }
            }
        }
        .frame(height: 20)
    }

    /// The state as a sign and a word, as HeadState on Windows: a question first, then a limit near
    /// its end, a stopped session, then whether it works (D-452).
    private func headState(_ block: EnvironmentBlock) -> StatusMark? {
        switch signal {
        case .waiting: return StatusMark(look: .waiting)
        case .limitNearEnd:
            return StatusMark(look: .limitNearEnd, word: Strings.format(Strings.terminalLimitMark, percent ?? 0))
        case .stopped: return StatusMark(look: .stopped)
        case .working where !block.showsHalo: return StatusMark(look: .working)
        default: break
        }
        guard block.showsHalo else { return nil }
        let working = block.stateDot == .filled && block.stateIsBright
        return StatusMark(look: working ? .working : .asleep, word: block.state)
    }

    /// "Max 5x · direct mode off · updated 12:04": the plan of the account, the way the limits are
    /// read, and how fresh they are. The name is in the head already.
    private func profile(_ block: EnvironmentBlock) -> some View {
        var parts: [String] = []
        if !block.plan.isEmpty { parts.append(block.plan) }
        parts.append(item.direct ? Strings.terminalDirectOn : Strings.terminalDirectOff)
        if !block.rows.isEmpty { parts.append(block.updated) }

        return Text(parts.joined(separator: " · "))
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(Lit(Theme.muted))
            .lineLimit(1)
            .truncationMode(.tail)
            .padding(.top, 8)
    }
}

/// "5 hours ━━━━━━──── 42%  1h 6m  running low": one line of 24 points per limit.
private struct LimitLine: View {
    let row: LimitRow
    let compact: Bool

    @State private var grown = false

    var body: some View {
        GridRow {
            Text(compact ? row.shortName : row.name)
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Lit(Theme.muted))
                .lineLimit(1)
                .padding(.trailing, 12)
            // The bar grows from the left edge a moment after the card comes in. The height of the
            // line lives on a cell: a modifier on the row itself would make it one cell of the grid.
            LimitBar(value: grown ? row.fill : 0, fill: Theme.tone(row.tone))
                .frame(height: LimitCardView.rowHeight)
                .padding(.trailing, 8)
                .onAppear {
                    guard !Motion.reduceMotion else {
                        grown = true
                        return
                    }
                    withAnimation(.easeOut(duration: 0.48).delay(0.12)) { grown = true }
                }
            Text(row.percent)
                .font(Theme.mono(Theme.textTiny))
                .foregroundStyle(Theme.tone(row.tone))
                .frame(width: 40, alignment: .trailing)
            // The time has a place of its own and is never cut: a longer word widens the place, as
            // on Windows, and the bar gives way.
            Text(row.countdown)
                .font(Theme.mono(Theme.textTiny))
                .foregroundStyle(Lit(Theme.muted))
                .fixedSize()
                .frame(minWidth: 64, alignment: .leading)
                .padding(.leading, 12)
            // Only the word of a tone ("running low"), in its colour.
            Text(row.paceTakesTone ? row.pace : "")
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Theme.tone(row.tone))
                .fixedSize()
                .frame(minWidth: 72, alignment: .leading)
                .padding(.leading, 8)
        }
    }
}
