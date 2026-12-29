import AikoKit
import SwiftUI

/// The fields of the Office shared by its pages: a field that looks like the text around it, a chip
/// with its list, and the list that floats over the zone. The twin of OfficeFields.cs.

/// A text field without a frame that looks like the text around it. It saves on Enter and when it
/// loses the keyboard, and goes back to the saved text on Esc; an empty text is not saved unless
/// emptyAllowed, as for the words of a description. Option+Return starts a new line.
struct BareField: View {
    let saved: String
    var size = Theme.textSmall
    var tone = Theme.ink
    var weight = Font.Weight.regular
    var placeholder = ""
    var emptyAllowed = false
    /// A change of this number gives the field the keys: E of the page.
    var asked = 0
    /// The field took the keys, or gave them back.
    var typing: (Bool) -> Void = { _ in }
    /// The title of a card or a release: at rest it is a head of the set in its own case, and the
    /// field under it shows while it has the keys or nothing is written yet (DocumentParts.Headed).
    var headed = false
    let save: (String) -> Void

    @State private var text = ""
    @FocusState private var focused: Bool

    private var resting: Bool { headed && !focused && !text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty }

    var body: some View {
        // A stack and not an overlay: the head is taller than the field, and the page makes room for it.
        ZStack(alignment: .topLeading) {
            field.opacity(resting ? 0 : 1)
            if resting {
                Head(text: text, small: true, plain: true).allowsHitTesting(false)
            }
        }
    }

    private var field: some View {
        TextField("", text: $text, axis: .vertical)
            .textFieldStyle(.plain)
            .font(Theme.mono(size, weight: weight))
            .foregroundStyle(tone)
            .lineSpacing(WrappedText.extra(size))
            .officeEntry(placeholder, empty: text.isEmpty, size: size, weight: weight)
            .padding(.vertical, WrappedText.extra(size) / 2)
            .focused($focused)
            .onAppear { text = saved }
            .onChange(of: saved) { _, now in if !focused { text = now } }
            .onChange(of: asked) { focused = true }
            .onSubmit(finish)
            .onExitCommand {
                text = saved
                focused = false
            }
            .onChange(of: focused) { _, now in
                if !now { finish() }
                typing(now)
            }
    }

    private func finish() {
        let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
        if trimmed.isEmpty && !emptyAllowed {
            text = saved
        } else if trimmed != saved {
            save(trimmed)
        }
        focused = false
    }
}

/// A field of a new release: it looks as BareField and keeps its words in the page until Enter makes
/// the release, or Esc drops it, as the keys line says.
struct DraftField: View {
    @Binding var text: String
    var size = Theme.textSmall
    var tone = Theme.ink
    var weight = Font.Weight.regular
    var placeholder = ""
    var focusedAtStart = false
    var submit: (() -> Void)?
    let cancel: () -> Void

    @FocusState private var focused: Bool

    var body: some View {
        TextField("", text: $text, axis: .vertical)
            .textFieldStyle(.plain)
            .font(Theme.mono(size, weight: weight))
            .foregroundStyle(tone)
            .lineSpacing(WrappedText.extra(size))
            .officeEntry(placeholder, empty: text.isEmpty, size: size, weight: weight)
            .padding(.vertical, WrappedText.extra(size) / 2)
            .focused($focused)
            .onSubmit { if let submit { submit() } else { focused = false } }
            .onExitCommand(perform: cancel)
            .onAppear { if focusedAtStart { DispatchQueue.main.async { focused = true } } }
    }
}

extension View {
    /// The look of every Office field: the placeholder in QuietText as a Text of its own over the
    /// empty field, as Placeholder on Windows. The prompt of a TextField took the grey of the system,
    /// #474747, not our colour.
    func officeEntry(_ placeholder: String, empty: Bool, size: CGFloat, weight: Font.Weight = .regular) -> some View {
        overlay(alignment: .topLeading) {
            if empty && !placeholder.isEmpty {
                Text(placeholder)
                    .font(Theme.mono(size, weight: weight))
                    .foregroundStyle(Theme.quietText)
                    .allowsHitTesting(false)
                    .accessibilityHidden(true)
            }
        }
    }
}

/// A window whose fields show the caret in Ink, as CaretBrush = Ink on Windows, and selected text on
/// the ground of a selection in the terminal. SwiftUI types through a field editor of its own that it
/// makes when a field takes the keyboard, so the colours are given each time a text view becomes the
/// first responder. Without it both were the blue of the system.
class InkCaretWindow: NSWindow {
    override func makeFirstResponder(_ responder: NSResponder?) -> Bool {
        let taken = super.makeFirstResponder(responder)
        if let text = firstResponder as? NSTextView {
            text.insertionPointColor = Theme.nsInk
            text.selectedTextAttributes = [.backgroundColor: Theme.nsBarTrack]
        }
        return taken
    }
}

/// One row of a list that floats over the window: "[x] text" with the mark in Positive for the
/// chosen one and QuietText for the others (D-493).
struct OfficeChoice: Identifiable {
    let id = UUID()
    let text: String
    let chosen: Bool
    let pick: () -> Void
}

/// The list under a word of a page, while it is open, in the space of the zone. One at a time.
@MainActor
final class OfficeFloat: ObservableObject {
    nonisolated static let space = "office float"

    @Published private(set) var anchor: CGRect?
    @Published private(set) var choices: [OfficeChoice] = []

    func show(under anchor: CGRect, _ choices: [OfficeChoice]) {
        self.anchor = anchor
        self.choices = choices
    }

    func close() {
        anchor = nil
        choices = []
    }
}

extension View {
    /// The zone whose pages open lists: the list stands 4 under its word, at least 260 wide and inside
    /// the zone, and a click beside it closes it, as a menu does.
    func officeFloatLayer(_ float: OfficeFloat) -> some View {
        modifier(FloatLayer(float: float))
    }
}

private struct FloatLayer: ViewModifier {
    /// The room between the list and the edges of the zone.
    private static let edge: CGFloat = 12

    @ObservedObject var float: OfficeFloat
    @State private var width: CGFloat = 260

    func body(content: Content) -> some View {
        content
            .environmentObject(float)
            .overlay {
                if let anchor = float.anchor {
                    GeometryReader { room in
                        ZStack(alignment: .topLeading) {
                            Color.clear
                                .contentShape(Rectangle())
                                .onTapGesture { float.close() }
                            list(room.size, anchor)
                        }
                    }
                }
            }
            .coordinateSpace(name: OfficeFloat.space)
    }

    private func list(_ room: CGSize, _ anchor: CGRect) -> some View {
        let top = anchor.maxY + 4
        let rows = VStack(alignment: .leading, spacing: 0) {
            ForEach(float.choices) { choice in FloatRow(choice: choice) { float.close() } }
        }
        return ViewThatFits(in: .vertical) {
            rows
            ScrollView { rows }
        }
        .frame(minWidth: 260, maxWidth: max(260, room.width - 2 * Self.edge), alignment: .leading)
        .fixedSize(horizontal: true, vertical: false)
        .frame(maxHeight: max(120, room.height - top - Self.edge), alignment: .top)
        .fixedSize(horizontal: false, vertical: true)
        .floatingPanel()
        .onGeometryChange(for: CGFloat.self, of: { $0.size.width }) { width = $0 }
        .offset(x: max(Self.edge, min(anchor.minX, room.width - width - Self.edge)), y: top)
    }
}

private struct FloatRow: View {
    let choice: OfficeChoice
    let closed: () -> Void

    @State private var hovering = false

    var body: some View {
        HStack(spacing: 0) {
            Text(choice.chosen ? "[x] " : "[ ] ").foregroundStyle(Lit(choice.chosen ? Theme.positive : Theme.quietText))
            Text(choice.text).foregroundStyle(Lit(choice.chosen ? Theme.ink : Theme.muted)).lineLimit(1).truncationMode(.tail)
        }
        .font(Theme.mono(Theme.textBody))
        .padding(.horizontal, Theme.listInset)
        .frame(maxWidth: .infinity, alignment: .leading)
        .frame(height: Theme.listRow)
        .lit(hovering)
        .contentShape(Rectangle())
        .onHoverFading { hovering = $0 }
        .onTapGesture {
            closed()
            choice.pick()
        }
    }
}

/// A chip of a property: its name in quiet words and its value. A click opens its list under the
/// chip.
struct PropertyChip: View {
    let key: String
    let value: String
    var quiet = false
    let choices: () -> [OfficeChoice]

    @EnvironmentObject private var float: OfficeFloat
    @State private var hovering = false
    @State private var frame = CGRect.zero

    var body: some View {
        HStack(spacing: key.isEmpty ? 0 : 6) {
            OfficeLook.tiny(key, Theme.quietText)
            OfficeLook.tiny(value, quiet ? Theme.quietText : Theme.ink)
        }
        .lineLimit(1)
        .officeChipFace()
        .fixedSize()
        .lit(hovering)
        .contentShape(Rectangle())
        .onHoverFading { hovering = $0 }
        .onGeometryChange(for: CGRect.self, of: { $0.frame(in: .named(OfficeFloat.space)) }) { frame = $0 }
        .onTapGesture { float.show(under: frame, choices()) }
    }
}
