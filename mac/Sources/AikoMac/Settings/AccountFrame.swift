import AikoKit
import SwiftUI

/// The account of one agent, in the settings and on the first run: a thin frame with its sign and its
/// name in the line, the facts as rows «name value», and under them quiet words with the pair of the
/// account at the right. Claude Code and every agent beside it have the same frame. The twin of
/// AccountFrame.cs.
struct AccountFrame<Pair: View>: View {
    let agent: AgentDescription
    let rows: [AccountRow]
    let said: String
    var tone = Theme.quietText
    /// False when the frame has no pair: with no words either, their line takes no room.
    var offers = true
    @ViewBuilder let pair: () -> Pair

    @Environment(\.settingsPageWidth) private var page

    /// The column of the names.
    private static var nameWidth: CGFloat { 84 }
    /// A page narrower than this has the value under its name: beside it a word would break in the middle.
    private static var beside: CGFloat { 300 }

    var body: some View {
        TitledFrame {
            HStack(spacing: Theme.space6) {
                AgentSign(agent: agent.id, tone: Theme.muted)
                QuietHint(Strings.format(Strings.sectionAccountOf, agent.name))
            }
            .fixedSize()
        } content: {
            VStack(alignment: .leading, spacing: 0) {
                // A fact that is not known has no row: a name with nothing beside it reads as an error.
                ForEach(rows.filter { !$0.value.isEmpty }, id: \.name) { row in
                    let lay = page < Self.beside
                        ? AnyLayout(VStackLayout(alignment: .leading, spacing: 0))
                        : AnyLayout(HStackLayout(alignment: .firstTextBaseline, spacing: 0))
                    lay {
                        Control.rowHint(row.name).frame(width: Self.nameWidth)
                        HStack(alignment: .firstTextBaseline, spacing: Theme.space6) {
                            if let signedIn = row.signedIn {
                                SignMark(sign: signedIn ? .done : .open, inColumn: false)
                            }
                            QuietHint(row.value, tone: Theme.ink)
                        }
                    }
                }
                if offers || !said.isEmpty {
                    PageLine { QuietHint(said, tone: tone) } pairs: { pair() }
                        .padding(.top, Theme.space10)
                }
            }
        }
        .fixedSize(horizontal: false, vertical: true)
    }
}

/// A fact of an account. The row of the sign-in has its state as a sign before the words (D-552).
struct AccountRow {
    let name: String
    let value: String
    var signedIn: Bool?
}
