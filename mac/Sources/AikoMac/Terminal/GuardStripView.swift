import AikoKit
import SwiftUI

/// The question of the guard as the strip shows it: what waits and where it runs.
struct GuardStrip: Equatable {
    let ask: GuardAsk
    let place: String
}

/// The question of the guard before a command that cannot be undone (D-594): a yellow frame over
/// the input of the session that asks, with the command, where it runs and what cannot be undone.
/// The twin of TerminalPanel.Guard.cs. A clock ticks only while a question is shown: its minutes
/// move.
struct GuardStripView: View {
    @ObservedObject var state: TerminalState

    var body: some View {
        if let strip = state.guardStrip {
            TimelineView(.periodic(from: .now, by: 30)) { clock in
                frame(strip, now: Int64(clock.date.timeIntervalSince1970 * 1000))
            }
            .fixedSize(horizontal: false, vertical: true)
            .onGeometryChange(for: CGFloat.self, of: { $0.size.height }) { state.onGuardHeight?($0) }
            .frame(maxHeight: .infinity, alignment: .top)
        }
    }

    private func frame(_ strip: GuardStrip, now: Int64) -> some View {
        TitledFrame(padding: EdgeInsets(top: 4, leading: 0, bottom: 10, trailing: 0), line: Theme.caution) {
            (Text(Strings.guardCaption).foregroundColor(Theme.ink)
                + Text(" · " + GuardWords.waits(strip.ask, now)).foregroundColor(Theme.caution))
                .font(Theme.mono(Theme.textSmall))
        } aside: {
            Text(GuardWords.expires(strip.ask, now))
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Theme.quietText)
        } content: {
            Grid(alignment: .topLeading, horizontalSpacing: 20, verticalSpacing: 3) {
                row(Strings.guardCommand, strip.ask.command, Theme.ink)
                row(Strings.guardWhere, strip.place, Theme.muted)
                row(Strings.guardLoses, GuardWords.loses(strip.ask.kind), Theme.muted)
            }
            .padding(.horizontal, 14)
        }
    }

    @ViewBuilder private func row(_ key: String, _ value: String, _ tone: Color) -> some View {
        if !value.isEmpty {
            GridRow {
                Text(key).foregroundStyle(Theme.quietText)
                Text(value)
                    .foregroundStyle(tone)
                    .fixedSize(horizontal: false, vertical: true)
                    .frame(maxWidth: .infinity, alignment: .leading)
            }
            .font(Theme.mono(Theme.textSmall))
        }
    }
}
