import AikoKit
import AppKit
import SwiftUI

/// What one document window has open besides its fields: the list of a chip, the question before
/// a delete, and the refusal said under the chips until the next change. Esc closes the question
/// first, then the list; only then the window.
@MainActor
final class OfficeDocumentState: ObservableObject {
    @Published var question: OfficeQuestion?
    @Published var said: String?
    let float = OfficeFloat()

    /// True when Esc closed something of the page.
    func escape() -> Bool {
        if question != nil {
            question = nil
            return true
        }
        if float.anchor != nil {
            float.close()
            return true
        }
        return false
    }

    /// One change by the person through the store. A refusal is said under the chips until the
    /// next change; goal says it in the words of an area.
    @discardableResult
    func change(_ store: OfficeStore, goal: Bool = false, _ change: (OfficeData) -> OfficeResult) -> OfficeResult {
        float.close()
        said = nil
        let result = store.change(change)
        said = OfficeLook.refusal(result, goal: goal)
        return result
    }
}

/// The bar of a document window, 38 high with its line, as OfficeCardPage.BarHeight: the deck and
/// what the window shows on the left, the actions on the right. The window is dragged by it.
struct DocumentBar<Actions: View>: View {
    let deck: OfficeDeck?
    let words: String
    @ViewBuilder let actions: () -> Actions

    static var height: CGFloat { Theme.actionBar }

    var body: some View {
        VStack(spacing: 0) {
            HStack(spacing: 0) {
                HStack(spacing: 8) {
                    OfficeLook.deckIcon(deck, .small)
                    Text(words)
                        .font(Theme.mono(Theme.textSmall))
                        .foregroundStyle(Lit(Theme.quietText))
                        .lineLimit(1)
                        .truncationMode(.tail)
                }
                .padding(.leading, Theme.pageGutter)
                .padding(.trailing, 14)
                .frame(maxWidth: .infinity, alignment: .leading)
                HStack(spacing: 0) {
                    actions()
                }
            }
            .frame(height: Self.height)
            Rule()
        }
    }

    /// The thin line between the actions and the cross.
    static var divider: some View {
        Rule(down: true).padding(.horizontal, 4).padding(.vertical, 9).frame(height: height)
    }
}

/// An action of a bar that cannot be pressed now: its icon faint in QuietText, the tip says why,
/// as done while the checklist is open (D-480) and ship while a criterion is (D-515).
struct OfficeActionOff: View {
    let icon: String
    let tip: String
    var body: some View {
        Glyph(icon, .medium, Theme.quietText)
            .opacity(0.45)
            .frame(width: Theme.actionBar, height: Theme.actionBar)
            .contentShape(Rectangle())
            .onHover { inside in
                (inside ? NSCursor.operationNotAllowed : NSCursor.arrow).set()
            }
            .tip(tip)
    }
}

/// The chips of a page in rows, 8 apart both ways, as the WrapPanel on Windows. A chip wider than
/// the row is cut to it.
struct ChipFlow: Layout {
    var spacing: CGFloat = 8

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let placed = arrange(proposal.width ?? .infinity, subviews)
        return placed.size
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        let placed = arrange(bounds.width, subviews)
        for (index, frame) in placed.frames.enumerated() {
            subviews[index].place(
                at: CGPoint(x: bounds.minX + frame.minX, y: bounds.minY + frame.minY),
                proposal: ProposedViewSize(width: frame.width, height: frame.height))
        }
    }

    private func arrange(_ width: CGFloat, _ subviews: Subviews) -> (frames: [CGRect], size: CGSize) {
        var frames: [CGRect] = []
        var x: CGFloat = 0
        var y: CGFloat = 0
        var rowHeight: CGFloat = 0
        var widest: CGFloat = 0
        for subview in subviews {
            let ideal = subview.sizeThatFits(.unspecified)
            let size = CGSize(width: min(ideal.width, width), height: ideal.height)
            if x > 0 && x + size.width > width {
                x = 0
                y += rowHeight + spacing
                rowHeight = 0
            }
            frames.append(CGRect(origin: CGPoint(x: x, y: y), size: size))
            x += size.width + spacing
            rowHeight = max(rowHeight, size.height)
            widest = max(widest, x - spacing)
        }
        return (frames, CGSize(width: widest, height: y + rowHeight))
    }
}

/// A field of a new release: it looks as BareField and keeps its words in the page until Create.
struct DraftField: View {
    @Binding var text: String
    var size = Theme.textBody
    var tone = Theme.ink
    var weight = Font.Weight.regular
    var placeholder = ""
    var focusedAtStart = false

    @FocusState private var focused: Bool

    var body: some View {
        TextField("", text: $text, axis: .vertical)
            .textFieldStyle(.plain)
            .font(Theme.mono(size, weight: weight))
            .foregroundStyle(tone)
            .officeEntry(placeholder, empty: text.isEmpty, size: size, weight: weight)
            // 2 in from the text around it, as the words of a text box on Windows.
            .padding(.leading, 2)
            .focused($focused)
            .onSubmit { focused = false }
            .onAppear {
                if focusedAtStart {
                    DispatchQueue.main.async { focused = true }
                }
            }
    }
}

/// Why a change was refused, in caution, under the chips (D-480, D-515).
struct SaidLine: View {
    let words: String

    var body: some View {
        Text(words)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(Theme.caution)
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: .infinity, alignment: .leading)
    }
}

/// The field of a new comment in a thin frame, with the send icon on the right. Enter sends;
/// Option+Return starts a new line; Esc empties it.
struct CommentField: View {
    let send: (String) -> Void

    @State private var text = ""

    var body: some View {
        HStack(alignment: .top, spacing: 0) {
            TextField("", text: $text, axis: .vertical)
                .textFieldStyle(.plain)
                .font(Theme.mono(Theme.textBody))
                .foregroundStyle(Theme.ink)
                .officeEntry(Strings.officeCommentField, empty: text.isEmpty, size: Theme.textBody)
                .onSubmit(sendText)
                .onExitCommand { text = "" }
                .padding(.top, 1)
                .padding(.leading, 2)
            // The square of a row action, taken out of the height of the line, as on Windows.
            OfficeAction(icon: "add-comment", tip: Strings.officeCommentSend, size: .row, action: sendText)
                .padding(.vertical, -1)
        }
        .padding(EdgeInsets(top: 6, leading: 10, bottom: 6, trailing: 4))
        .hairlineFrame()
    }

    private func sendText() {
        guard !text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { return }
        let body = text
        text = ""
        send(body)
    }
}

/// "Moved from October" in caution: a promise from a month that is over, or a release the owner
/// moved. The tip holds every move.
struct MovedMark: View {
    let words: String
    let tip: String

    var body: some View {
        HStack(spacing: 5) {
            Glyph("pending", .small, Theme.caution)
            OfficeLook.tiny(words, Theme.caution)
        }
        .padding(.top, 2)
        .tip(tip)
    }
}
