import AikoKit
import SwiftUI

/// The frame parts of the Office columns, the twin of OfficeParts.cs: the head of a column, the
/// quiet lines under it, the name of a group, the row padding, the empty text and the line
/// between columns. Deck, Focus and the Roadmap draw their columns only with these.
enum OfficeRows {
    /// The step above and below the text of a row of a list. Every list of the Office has it, so a
    /// card stands the same in a deck, in focus, on the roadmap and in a release.
    static let step: CGFloat = 6

    /// The padding of a row of a column: the page edge on both sides and the row step.
    static let padding = EdgeInsets(top: step, leading: Theme.pageGutter, bottom: step, trailing: Theme.pageGutter)
}

/// The head of a column (D-518): its name with a capital letter in the body size, medium, Ink; the
/// number of what it holds on the right; quiet lines under it, such as the kind and the day.
struct OfficeColumnHead<Below: View>: View {
    let name: String
    let count: Int?
    @ViewBuilder let below: () -> Below

    init(_ name: String, count: Int?, @ViewBuilder below: @escaping () -> Below = { EmptyView() }) {
        self.name = name
        self.count = count
        self.below = below
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            HStack(spacing: 8) {
                Text(name)
                    .font(Theme.mono(Theme.textBody, weight: .medium))
                    .foregroundStyle(Theme.ink)
                    .lineLimit(1)
                    .truncationMode(.tail)
                    .windowsLines(Theme.textBody)
                Spacer(minLength: 0)
                if let count {
                    OfficeLook.tiny("\(count)", Theme.quietText)
                }
            }
            below()
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(EdgeInsets(top: 12, leading: Theme.pageGutter, bottom: OfficeRows.step, trailing: Theme.pageGutter))
    }
}

/// A quiet line under the name of a column, in the type of a section label, 2 under the line
/// above it.
struct OfficeHeadLine: View {
    let text: String
    var tone = Theme.quietText

    var body: some View {
        OfficeLook.tiny(text, tone)
            .lineLimit(1)
            .truncationMode(.tail)
            .windowsLines(Theme.textTiny)
            .padding(.top, 2)
    }
}

/// The name of a release or a goal over its cards in a column, and their number on the right.
struct OfficeGroupHead<Title: View>: View {
    let count: Int
    @ViewBuilder let title: () -> Title

    var body: some View {
        HStack(spacing: 8) {
            title()
            Spacer(minLength: 0)
            OfficeLook.tiny("\(count)", Theme.quietText)
        }
        .padding(EdgeInsets(top: 10, leading: Theme.pageGutter, bottom: 3, trailing: Theme.pageGutter))
    }
}

/// What an empty column or page says, in one width (D-518): "Empty." in a column.
struct EmptyColumnLine: View {
    var text = Strings.officeFocusEmpty

    var body: some View {
        Text(text)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(Lit(Theme.quietText))
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: 420, alignment: .leading)
            .padding(EdgeInsets(top: 12, leading: Theme.pageGutter, bottom: 12, trailing: Theme.pageGutter))
    }
}

/// The faint line between two columns: the line of a table (RowLine), as OfficeParts.Columns
/// draws it on Windows.
struct ColumnDivider: View {
    var body: some View {
        Rectangle().fill(Theme.rowLine).frame(width: 1)
    }
}
