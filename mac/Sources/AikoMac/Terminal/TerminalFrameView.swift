import AikoKit
import AppKit
import SwiftUI

/// The thin frame around the terminal, the twin of _terminalFrame in TerminalPanel.Signal.cs: the
/// name of the session in a gap of the top line, and at its right end the state of the session or
/// the release or card the session works on (D-497). Near the end of a limit the line and the name
/// take the colour of the limit (D-537, D-613). The terminal itself is AppKit and stands in the room the host leaves
/// inside this frame.
struct TerminalFrameView: View {
    @ObservedObject var state: TerminalState

    /// The padding inside the frame above the terminal, as Padding.Top of the Windows frame.
    private static let paddingTop: CGFloat = 4

    /// How far the terminal stands below the top of the frame: the height of the labels in the line
    /// and the padding under them. The labels are one line of TextSmall.
    static func top(zoom: CGFloat) -> CGFloat {
        let font = Theme.monoFont(Theme.textSmall * zoom, weight: .medium)
        return (font.ascender - font.descender + font.leading).rounded(.up) + paddingTop * zoom
    }

    var body: some View {
        if shown, let row {
            TitledFrame(padding: EdgeInsets(), line: LimitTint.line(state.limitStep)) {
                title(row)
            } aside: {
                aside
            } content: {
                Color.clear.allowsHitTesting(false)
            }
            .limitTint(state.limitStep)
        }
    }

    /// The name of the session and, quiet after it, the agent that runs it, so two agents side by side
    /// are told apart. When the line is short the name is cut and the agent stays whole.
    private func title(_ row: SessionRow) -> some View {
        HStack(alignment: .firstTextBaseline, spacing: Theme.space6) {
            // The title and the release beside it in the medium weight, as the mockups of the series.
            GlitchName(text: row.name, size: Theme.textSmall, tone: LimitTint.name(state.limitStep), weight: .medium,
                       whole: true, glitches: state.glitches)
                .frame(maxWidth: 360, alignment: .leading)
            if row.kind != .shell {
                SmallText(state.program, Theme.quietText).fixedSize()
            }
        }
        .allowsHitTesting(false)
    }

    /// The frame stands only around a terminal: a message in place of it has none.
    private var shown: Bool { state.stage == .none }

    private var row: SessionRow? {
        state.groups.lazy.flatMap(\.rows).first { $0.id == state.chosen }
    }

    /// The release or card the session works on, in its own colours also near the end of a limit
    /// (D-497). The state is only the sign in the list (D-552).
    @ViewBuilder private var aside: some View {
        if let office = state.officeLine {
            OfficeLineLabel(line: office.line, deck: office.deck, open: { state.onOfficeLineOpen?() }, unlink: { state.onOfficeLineUnlink?() })
        }
    }
}

/// The release or lone card at the right of the terminal's top line: the deck icon, the name, for a
/// release how many of its cards are done in quiet words, and a cross that unlinks the session. The
/// name opens the window of the release or the card (D-497, D-498, D-515).
struct OfficeLineLabel: View {
    let line: SessionLine
    let deck: OfficeDeck?
    let open: () -> Void
    let unlink: () -> Void


    var body: some View {
        HStack(spacing: 0) {
            OfficeLook.deckIcon(deck, .small).padding(.trailing, 6)
            Text(line.name)
                .font(Theme.mono(Theme.textSmall, weight: .medium))
                .foregroundStyle(Theme.ink)
                .lineLimit(1)
                .truncationMode(.tail)
                .frame(maxWidth: 300, alignment: .leading)
                .contentShape(Rectangle())
                .onTapGesture(perform: open)
                .tip(line.release != nil ? Strings.format(Strings.officeOpenRelease, line.name) : Strings.officeOpenCardTip)
            // Criteria ticked of all (D-530); a release without criteria shows only its name.
            if line.release != nil, line.all > 0 {
                Text(" · " + ProgressWords.of(line.done, line.all))
                    .foregroundStyle(Lit(Theme.quietText))
                    .lineLimit(1)
            }
            // The square is taller than the line of the name; the line keeps its height.
            OfficeAction(icon: "cross", tip: Strings.officeUnlinkTip, tone: Theme.quietText, size: .row, action: unlink)
                .padding(.vertical, -6)
                .padding(.leading, 4)
        }
        .font(Theme.mono(Theme.textSmall))
    }
}
