import AikoKit
import SwiftUI

/// The parts of the card and release pages (mock-cw2, mock-rw2): properties as «key value» pairs,
/// the head of a section with its count, a ticked line with its sign. All words are 12; the steps
/// between parts are those of the mockup. The twin of DocumentParts.cs.

/// The pair of a property: the key quiet in its column of 6 characters, the value beside it.
struct Property<Value: View>: View {
    let key: String
    @ViewBuilder let value: () -> Value

    init(_ key: String, @ViewBuilder value: @escaping () -> Value) {
        self.key = key
        self.value = value
    }

    var body: some View {
        HStack(alignment: .firstTextBaseline, spacing: 10) {
            SmallText(key, Theme.quietText, cut: true).frame(width: 72, alignment: .leading)
            value().frame(maxWidth: .infinity, alignment: .leading)
        }
    }
}

/// The deck of a card or a release: its icon in its colour and its name; a click opens it.
struct DeckValue: View {
    let deck: OfficeDeck?
    let name: String
    let open: (() -> Void)?

    var body: some View {
        let row = HStack(alignment: .firstTextBaseline, spacing: 6) {
            OfficeLook.deckIcon(deck, .small).alignmentGuide(.firstTextBaseline) { $0.height - 1 }
            // In a narrow panel the name wraps under itself instead of being cut, as on Windows.
            SmallText(name, Theme.muted)
        }
        if let open {
            ClickRow(click: open) { row }.tip(Strings.officeChipDeckTip)
        } else {
            row
        }
    }
}

/// Words that grow brighter under the mouse and do something on a click.
struct WordLink: View {
    let text: String
    let tone: Color
    var cut = false
    let click: () -> Void

    init(_ text: String, _ tone: Color, cut: Bool = false, click: @escaping () -> Void) {
        self.text = text
        self.tone = tone
        self.cut = cut
        self.click = click
    }

    var body: some View {
        ClickRow(click: click) { SmallText(text, tone, cut: cut) }
    }
}

/// Words that open a list under them.
struct ListLink: View {
    let text: String
    let tone: Color
    let choices: () -> [OfficeChoice]

    @EnvironmentObject private var float: OfficeFloat
    @State private var frame = CGRect.zero

    var body: some View {
        WordLink(text, tone, cut: true) { float.show(under: frame, choices()) }
            .onGeometryChange(for: CGRect.self, of: { $0.frame(in: .named(OfficeFloat.space)) }) { frame = $0 }
    }
}

/// The head of a section: its name quiet, then its count, 8 apart: «Чек-лист 0 из 4».
struct SectionHead: View {
    let name: String
    let count: String

    var body: some View {
        // The count goes under a name that leaves it no room; a longer name is cut.
        Flow(gap: 8) {
            SmallText(name, Theme.quietText, cut: true)
            SmallText(count, Theme.quietText)
        }
    }
}

/// A ticked line: «[ ]» quiet or «[x]» positive in the column of signs, the words beside it. remove:
/// the cross that shows on the right under the mouse and takes the line out (D-480); it has its own
/// place, so the words do not move when it shows. under: a quiet line under the words, «можно
/// теперь: …» of a ticked criterion (D-553).
struct TickedLine: View {
    let done: Bool
    let text: String
    var tone = Theme.muted
    var under: String?
    var removeTip = ""
    var remove: (() -> Void)?
    var click: (() -> Void)?
    /// The words with their links in place of the plain text (LinkedText, D-644).
    var linked: LinkedText?

    @State private var hovered = false

    var body: some View {
        HStack(alignment: .firstTextBaseline, spacing: PlanLook.signGap) {
            SignCell(sign: done ? .done : .open)
            VStack(alignment: .leading, spacing: 0) {
                if let linked { linked } else { SmallText(text, tone) }
                if let under { SmallText(under, Theme.quietText) }
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            if let remove {
                OfficeAction(icon: "cross", tip: removeTip, hoverTone: Theme.destructive, tone: Theme.quietText, size: .row, action: remove)
                    .padding(.vertical, -6)
                    .opacity(hovered ? 1 : 0)
            }
        }
        .lit(hovered && click != nil)
        .contentShape(Rectangle())
        .onHoverFading { hovered = $0 }
        .onTapGesture { click?() }
    }
}

/// The field of a new line at the end of a list: «[ ]» and the words. Enter adds the line and empties
/// the field; Esc empties it, then leaves it. typed: the words so far, for a page that takes them
/// with the rest.
struct NewLineField: View {
    let hint: String
    var typed: (String) -> Void = { _ in }
    let add: (String) -> Void

    @State private var text = ""
    @FocusState private var focused: Bool

    var body: some View {
        HStack(alignment: .firstTextBaseline, spacing: PlanLook.signGap) {
            SignCell(sign: .open)
            TextField("", text: $text)
                .textFieldStyle(.plain)
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Theme.ink)
                .officeEntry(hint, empty: text.isEmpty, size: Theme.textSmall)
                .focused($focused)
                .onSubmit {
                    guard !text.trimmingCharacters(in: .whitespaces).isEmpty else { return }
                    let line = text
                    text = ""
                    add(line)
                    DispatchQueue.main.async { focused = true }
                }
                .onExitCommand { if text.isEmpty { focused = false } else { text = "" } }
                .onChange(of: text) { _, now in typed(now) }
        }
        .padding(.top, 4)
    }
}

/// The bar over a checklist or the criteria: one division per line in the colour of the deck, a
/// ticked one bright and an open one at the first step (D-551). lit: how many of the ticked ones are
/// lit yet, for the moment of done.
struct TickBar: View {
    let ticks: [Bool]
    var deck: OfficeDeck?
    /// A colour in place of the one of a deck: a quota of the memory.
    var tone: Color?
    var lit = Int.max
    var thickness = Theme.barThick

    var body: some View {
        FlatBar(divisions: divisions, thickness: thickness)
    }

    private var divisions: [FlatDivision] {
        let colour = tone ?? OfficeLook.deckColour(deck?.color)
        var shown = 0
        return ticks.map { done in
            defer { if done { shown += 1 } }
            return FlatDivision(colour: colour, level: done && shown < lit ? StepBars.levels - 1 : 0)
        }
    }
}
