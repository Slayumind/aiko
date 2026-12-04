import AikoKit
import AppKit
import SwiftUI

/// The thin frame around the terminal, the twin of _terminalFrame in TerminalPanel.Signal.cs: the
/// name of the session in a gap of the top line, and at its right end the state of the session, or
/// the limit when it is near its end (D-452), or the release or card the session works on (D-497). The terminal itself is AppKit and stands in the room
/// the host leaves inside this frame.
struct TerminalFrameView: View {
    @ObservedObject var state: TerminalState

    /// The padding inside the frame above the terminal, as Padding.Top of the Windows frame.
    private static let paddingTop: CGFloat = 4

    /// How far the terminal stands below the top of the frame: the height of the labels in the line
    /// and the padding under them. The labels are one line of TextBody.
    static func top(zoom: CGFloat) -> CGFloat {
        let font = Theme.monoFont(Theme.textBody * zoom)
        return (font.ascender - font.descender + font.leading).rounded(.up) + paddingTop * zoom
    }

    var body: some View {
        if shown, let row {
            TitledFrame(padding: EdgeInsets()) {
                Text(row.name)
                    .font(Theme.mono(Theme.textBody))
                    .foregroundStyle(Theme.ink)
                    .lineLimit(1)
                    .truncationMode(.tail)
                    .frame(maxWidth: 360, alignment: .leading)
                    .allowsHitTesting(false)
            } aside: {
                aside(row)
            } content: {
                Color.clear.allowsHitTesting(false)
            }
        }
    }

    /// The frame stands only around a terminal: a message in place of it has none.
    private var shown: Bool { state.stage == .none }

    private var row: SessionRow? {
        state.groups.lazy.flatMap(\.rows).first { $0.id == state.chosen }
    }

    @ViewBuilder private func aside(_ row: SessionRow) -> some View {
        let tab = state.tabs.first(where: \.selected)
        let signal = WindowSignals.of(state.groups.flatMap { $0.rows.map(\.state) }, limit: tab?.tone ?? .unknown)
        // A limit near its end comes first; then the release or card the session works on, which
        // stands in place of the state mark the list already shows (D-497).
        if signal == .limitNearEnd && row.state != .waiting {
            StatusMark(look: .limitNearEnd, word: Strings.format(Strings.terminalLimitMark, tab?.percent ?? 0))
                .allowsHitTesting(false)
        } else if let office = state.officeLine {
            OfficeLineLabel(line: office.line, deck: office.deck, open: { state.onOfficeLineOpen?() }, unlink: { state.onOfficeLineUnlink?() })
        } else if let look = StatusLook(row.state) {
            StatusMark(look: look).allowsHitTesting(false)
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

    @State private var overName = false
    @State private var overCross = false

    var body: some View {
        HStack(spacing: 0) {
            OfficeLook.deckIcon(deck, .small).padding(.trailing, 6)
            Text(line.name)
                .foregroundStyle(Theme.ink)
                .underline(overName)
                .lineLimit(1)
                .truncationMode(.tail)
                .frame(maxWidth: 300, alignment: .leading)
                .contentShape(Rectangle())
                .onHoverFading { overName = $0 }
                .onTapGesture(perform: open)
                .tip(line.release != nil ? Strings.format(Strings.officeOpenRelease, line.name) : Strings.officeOpenCardTip)
            // Criteria ticked of all (D-530); a release without criteria shows only its name.
            if line.release != nil, line.all > 0 {
                Text(" · " + Strings.format(Strings.officeOf, line.done, line.all))
                    .foregroundStyle(Lit(Theme.quietText))
                    .lineLimit(1)
            }
            Glyph("cross", .small, overCross ? Theme.ink : Theme.quietText)
                .padding(.leading, 8)
                .contentShape(Rectangle())
                .onHoverFading { overCross = $0 }
                .onTapGesture(perform: unlink)
                .tip(Strings.officeUnlinkTip)
        }
        .font(Theme.mono(Theme.textBody))
    }
}
