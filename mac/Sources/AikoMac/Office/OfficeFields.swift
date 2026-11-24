import AikoKit
import SwiftUI

/// The parts of a document window of the Office, shared by the card and the release: a field that
/// looks like the text around it, a chip of a property with its list, a ticked line, the field of a
/// new line and the question before something goes for good (D-479, D-480, D-493). The twin of
/// OfficeFields.cs.

/// A text field without a frame that looks like the text around it. It saves on Enter and when it
/// loses the keyboard, and goes back to the saved text on Esc; an empty text is not saved unless
/// emptyAllowed, as for the words of a description. Option+Return starts a new line.
struct BareField: View {
    let saved: String
    var size = Theme.textBody
    var tone = Theme.ink
    var weight = Font.Weight.regular
    var placeholder = ""
    var emptyAllowed = false
    let save: (String) -> Void

    @State private var text = ""
    @FocusState private var focused: Bool

    var body: some View {
        TextField("", text: $text, axis: .vertical)
            .textFieldStyle(.plain)
            .font(Theme.mono(size, weight: weight))
            .foregroundStyle(tone)
            .officeEntry(placeholder, empty: text.isEmpty, size: size, weight: weight)
            // On the gutter with the text around it: Windows takes the inset of its text box back.
            .focused($focused)
            .onAppear { text = saved }
            .onChange(of: saved) { _, now in if !focused { text = now } }
            .onSubmit(finish)
            .onExitCommand { text = saved }
            .onChange(of: focused) { _, now in if !now { finish() } }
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

extension View {
    /// The look of every Office field: the placeholder in QuietText as a Text of its
    /// own over the empty field, as Placeholder on Windows. The prompt of a
    /// TextField took the grey of the system, #474747, not our colour.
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

/// A window whose fields show the caret in Ink, as CaretBrush = Ink on Windows. SwiftUI types
/// through a field editor of its own that it makes when a field takes the keyboard, so the colour
/// is given each time a text view becomes the first responder. Without it the caret was the blue
/// of the system.
class InkCaretWindow: NSWindow {
    override func makeFirstResponder(_ responder: NSResponder?) -> Bool {
        let taken = super.makeFirstResponder(responder)
        (firstResponder as? NSTextView)?.insertionPointColor = Theme.nsInk
        return taken
    }
}

/// One row of a list that floats over the window: "[x] text" with the mark in Positive for the
/// chosen one and QuietText for the others (D-493); a row without a mark stands under the words of
/// the marked ones.
struct OfficeChoice: Identifiable {
    let text: String
    let chosen: Bool?
    var tip = ""

    /// A line above the row parts it from the choices before it, as "skip this time" of a repeat.
    var lineAbove = false
    let pick: () -> Void

    /// The words of a row are its name: no two rows of one list say the same.
    var id: String { text }
}

/// The list under a chip, while it is open, in the space of its page. One at a time.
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
    /// The page whose chips open lists: the list stands 4 under its chip, at least 260 wide, and a
    /// click beside it closes it, as a menu does.
    func officeFloatLayer(_ float: OfficeFloat) -> some View {
        coordinateSpace(name: OfficeFloat.space)
            .environmentObject(float)
            .overlay(alignment: .topLeading) {
                if let anchor = float.anchor {
                    ZStack(alignment: .topLeading) {
                        Color.clear
                            .contentShape(Rectangle())
                            .onTapGesture { float.close() }
                        VStack(alignment: .leading, spacing: 0) {
                            ForEach(float.choices) { choice in
                                if choice.lineAbove {
                                    Rule().padding(.vertical, 4)
                                }
                                FloatRow(choice: choice) { float.close() }
                            }
                        }
                        .padding(.vertical, 6)
                        .frame(minWidth: 260, alignment: .leading)
                        .fixedSize()
                        .floatingPanel()
                        .offset(x: anchor.minX, y: anchor.maxY + 4)
                    }
                }
            }
    }
}

private struct FloatRow: View {
    let choice: OfficeChoice
    let closed: () -> Void

    @State private var hovering = false

    var body: some View {
        line
            .font(Theme.mono(Theme.textBody))
            .padding(.leading, 14)
            .padding(.trailing, 14)
            .padding(.vertical, 4)
            .frame(maxWidth: .infinity, alignment: .leading)
            .background(Theme.raised.opacity(hovering ? 1 : 0))
            .contentShape(Rectangle())
            .onHoverFading { hovering = $0 }
            .onTapGesture {
                closed()
                choice.pick()
            }
            .tip(choice.tip)
    }

    private var line: Text {
        let words = Text(choice.text).foregroundColor(choice.chosen == true || hovering ? Theme.ink : Theme.muted)
        guard let chosen = choice.chosen else {
            // The mark's room stays empty, so the words stand under the words of the marked rows.
            return Text("    ").foregroundColor(.clear) + words
        }
        return Text(chosen ? "[x] " : "[ ] ").foregroundColor(chosen ? Theme.positive : Theme.quietText) + words
    }
}

/// A chip of a property: its name in quiet words and its value. A click opens its list under the
/// chip; a chip without choices only shows its value.
struct PropertyChip: View {
    let key: String
    let value: String
    var quiet = false
    var icon: String?
    var choices: (() -> [OfficeChoice])?

    @EnvironmentObject private var float: OfficeFloat
    @State private var hovering = false
    @State private var frame = CGRect.zero

    var body: some View {
        HStack(spacing: 0) {
            OfficeLook.tiny(key, Theme.quietText)
            if let icon {
                Glyph(icon, .small, Theme.ink).padding(.leading, 6)
            }
            OfficeLook.tiny(value, quiet ? Theme.quietText : Theme.ink)
                .padding(.leading, icon == nil ? 6 : 4)
        }
        .lineLimit(1)
        .officeChipFace()
        .overlay(Theme.hoverLayer.opacity(hovering ? 1 : 0))
        .contentShape(Rectangle())
        .onHoverFading { hovering = $0 && choices != nil }
        .onGeometryChange(for: CGRect.self, of: { $0.frame(in: .named(OfficeFloat.space)) }) { frame = $0 }
        .onTapGesture {
            if let choices { float.show(under: frame, choices()) }
        }
    }
}

/// "[x] text" in Positive or "[ ] text" in QuietText (D-493). A click on the line ticks it; the
/// cross on the right, shown under the mouse, takes it out (D-480).
struct TickRow: View {
    let done: Bool
    let text: String
    let removeTip: String
    let tick: () -> Void
    let remove: () -> Void

    @State private var hovering = false

    var body: some View {
        HStack(alignment: .top, spacing: 0) {
            Text(done ? "[x] " : "[ ] ")
                .foregroundStyle(done ? Theme.positive : Theme.quietText)
            Text(text)
                .foregroundStyle(done ? Theme.muted : Theme.ink)
                .fixedSize(horizontal: false, vertical: true)
                .frame(maxWidth: .infinity, alignment: .leading)
            // The square of a row action, taken out of the height of the line: the line stays as
            // high as its text, as on Windows.
            OfficeAction(icon: "cross", tip: removeTip, hoverTone: Theme.destructive, tone: Theme.quietText, size: .row, action: remove)
                .padding(.vertical, -4)
                .opacity(hovering ? 1 : 0)
        }
        .font(Theme.mono(Theme.textBody))
        .padding(.vertical, 1)
        // The text stands under its section label; the light of the mouse reaches 6 into the
        // margin, as on Windows (D-518).
        .background(Theme.raised.opacity(hovering ? 1 : 0).padding(.leading, -6))
        .contentShape(Rectangle())
        .onHoverFading { hovering = $0 }
        .onTapGesture(perform: tick)
    }
}

/// The field of a new line at the end of a ticked list: "[ ]" and the words. Enter adds the line
/// and empties the field; Esc empties it.
struct NewTickRow: View {
    let hint: String
    let add: (String) -> Void

    @State private var text = ""

    var body: some View {
        HStack(alignment: .top, spacing: 0) {
            Text("[ ] ").foregroundStyle(Theme.quietText)
            TextField("", text: $text)
                .textFieldStyle(.plain)
                .foregroundStyle(Theme.ink)
                .officeEntry(hint, empty: text.isEmpty, size: Theme.textBody)
                .onSubmit {
                    guard !text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else { return }
                    let line = text
                    text = ""
                    add(line)
                }
                .onExitCommand { text = "" }
        }
        .font(Theme.mono(Theme.textBody))
        .padding(.vertical, 1)
    }
}

/// The question before something goes for good, in the look of the archive's question: a panel
/// over the page without a dark layer, the buttons in words (D-485).
struct OfficeQuestion {
    let title: String
    let body: String
    let yes: String
    let answered: () -> Void

    /// How far the panel stands from the top of a document window.
    static let documentTop: CGFloat = 120

    /// How far the panel stands from the top of the Office in the main window.
    static let mainTop: CGFloat = 160
}

extension View {
    /// The question over the page while it is asked. A click beside the panel goes nowhere: the
    /// question waits for its answer, Cancel or Esc.
    ///
    /// One rule on both platforms: the panel stands 120 from the top in a document window (card,
    /// release) and 160 in the main window, as the approved mockup of the archive.
    func officeQuestion(_ question: OfficeQuestion?, top: CGFloat = OfficeQuestion.documentTop,
                        cancel: @escaping () -> Void) -> some View {
        overlay(alignment: .top) {
            if let question {
                ZStack(alignment: .top) {
                    Color.clear.contentShape(Rectangle())
                    VStack(alignment: .leading, spacing: 0) {
                        Text(question.title)
                            .font(Theme.mono(Theme.textBody, weight: .medium))
                            .foregroundStyle(Theme.ink)
                        Text(question.body)
                            .font(Theme.mono(Theme.textBody))
                            .foregroundStyle(Theme.muted)
                            .fixedSize(horizontal: false, vertical: true)
                            .padding(.top, 10)
                        HStack(spacing: 8) {
                            Spacer()
                            WindowButton(title: Strings.cancel, press: cancel)
                            WindowButton(title: question.yes, look: .danger, press: question.answered)
                        }
                        .padding(.top, 16)
                    }
                    .padding(EdgeInsets(top: 18, leading: 20, bottom: 16, trailing: 20))
                    .frame(width: 420)
                    .floatingPanel()
                    .padding(.top, top)
                }
                .onExitCommand(perform: cancel)
            }
        }
    }
}
