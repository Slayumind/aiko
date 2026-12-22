import AikoKit
import SwiftUI

/// The account of one program on the page of an environment: a thin frame with its name in the line,
/// the facts as rows «name value», and under them quiet words with the pair of the account at the
/// right. Claude Code and every agent beside it have the same frame. The twin of AccountFrame.cs.
struct AccountFrame<Pair: View>: View {
    let caption: String
    let rows: [AccountRow]
    let said: String
    var tone = Theme.quietText
    @ViewBuilder let pair: () -> Pair

    /// The column of the names.
    private static var nameWidth: CGFloat { 84 }

    var body: some View {
        TitledFrame {
            QuietHint(caption).fixedSize()
        } content: {
            VStack(alignment: .leading, spacing: 0) {
                ForEach(rows, id: \.name) { row in
                    HStack(alignment: .firstTextBaseline, spacing: 0) {
                        Control.rowHint(row.name).frame(width: Self.nameWidth)
                        HStack(alignment: .firstTextBaseline, spacing: Theme.space6) {
                            if let signedIn = row.signedIn {
                                SignMark(sign: signedIn ? .done : .open, inColumn: false)
                            }
                            QuietHint(row.value, tone: Theme.ink)
                        }
                    }
                }
                PageLine { QuietHint(said, tone: tone) } pairs: { pair() }
                    .padding(.top, Theme.space10)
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
