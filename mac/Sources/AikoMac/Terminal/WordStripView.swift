import SwiftUI

/// A strip over the input that says one thing: its name in the gap of the line and quiet words under
/// it. The colour of the line is the state: caution waits for the person, destructive is a problem,
/// hairline is only said. The twin of WordStrip.cs.
struct WordStripView: View {
    let title: String
    let text: String
    let line: Color

    var body: some View {
        TitledFrame(padding: EdgeInsets(top: 4, leading: 0, bottom: 10, trailing: 0), line: line) {
            Text(title)
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Theme.ink)
        } aside: {
            EmptyView()
        } content: {
            Text(text)
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Theme.muted)
                .fixedSize(horizontal: false, vertical: true)
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(.horizontal, 14)
        }
    }
}
