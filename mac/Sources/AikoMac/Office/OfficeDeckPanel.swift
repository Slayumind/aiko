import AikoKit
import SwiftUI

/// What the panel "New deck" holds while it is open (D-500, D-508): a name, the kind Product or Area
/// (D-471), one of the 52 deck icons and one of the 13 deck colours. The code of a new deck is made
/// from the name by the core; a refusal is said in words under the name.
///
/// The same panel edits a deck that is there (D-513). Its code stays: the numbers of its cards are
/// made with it. The twin of OfficeNewDeckPanel.cs.
@MainActor
final class OfficeDeckPanelModel: ObservableObject {
    let editing: OfficeDeck?

    @Published var name = ""
    @Published var kind = DeckKind.product
    @Published var icon = "modules"
    @Published var color: String
    @Published private(set) var problem: String?

    private let store: OfficeStore

    /// The panel is done: cancelled, or the deck is made or saved.
    var onClosed: (() -> Void)?

    init(store: OfficeStore, editing: OfficeDeck? = nil) {
        self.store = store
        self.editing = editing

        // A new deck takes the first colour no deck has yet, so decks stay apart from the start.
        let used = Set(store.office.decks.map(\.color))
        color = OfficeDecks.colors.first { !used.contains($0) } ?? OfficeDecks.colors[0]
        if let editing {
            name = editing.name
            kind = editing.kind
            icon = editing.icon
            color = editing.color
        }
    }

    /// Create, or Save for a deck that is there. Enter in the name does the same.
    func finish() {
        let trimmed = name.trimmingCharacters(in: .whitespacesAndNewlines)
        if let editing {
            let result = store.change { office in
                OfficeCards.editDeck(office, editing.code, .owner) { deck in
                    var changed = deck
                    changed.name = trimmed
                    changed.kind = kind
                    changed.icon = icon
                    changed.color = color
                    return changed
                }
            }
            if result.done {
                onClosed?()
            } else {
                // Busy is said by the scene over the screen, so the panel only stays open.
                problem = result.refusal == .busy ? nil : OfficeLook.refusal(result) ?? Strings.officeNewDeckNoName
            }
            return
        }

        let code = trimmed.isEmpty ? "" : OfficeDecks.codeFor(store.office, trimmed) ?? ""
        var deck = OfficeDeck(code: code, name: trimmed)
        deck.kind = kind
        deck.icon = icon
        deck.color = color
        let result = trimmed.isEmpty
            ? OfficeResult.refused(store.office, .emptyTitle)
            : store.change { OfficeCards.addDeck($0, deck, .owner) }
        if result.done {
            onClosed?()
            return
        }

        switch result.refusal {
        case .emptyTitle: problem = Strings.officeNewDeckNoName
        case .codeTaken: problem = Strings.format(Strings.officeNewDeckCodeTaken, code)
        case .busy: problem = nil
        default: problem = Strings.officeNewDeckBadCode
        }
    }

    /// A new letter in the name takes the refusal away.
    func typed() {
        problem = nil
    }
}

/// The panel over the deck list or the deck: 520 wide, under the bar, in the look of every panel
/// that floats over the window.
struct OfficeDeckPanelView: View {
    @ObservedObject var model: OfficeDeckPanelModel

    @FocusState private var nameFocused: Bool

    var body: some View {
        ViewThatFits(in: .vertical) {
            content
            ScrollView { content }
        }
        .frame(width: 520)
        .floatingPanel()
    }

    private var content: some View {
        VStack(alignment: .leading, spacing: 0) {
            Text(model.editing == nil ? Strings.officeNewDeck : Strings.officeEditDeck)
                .font(Theme.mono(Theme.textBody, weight: .medium))
                .foregroundStyle(Theme.ink)
                .windowsLines(Theme.textBody)
            label(Strings.officeNewDeckName)
            nameField
            if let problem = model.problem {
                small(problem, Theme.caution)
            }
            if let editing = model.editing {
                small(Strings.format(Strings.officeEditDeckCode, editing.code), Theme.quietText)
            }
            label(Strings.officeNewDeckKind)
            kinds
            small(model.kind == .product ? Strings.officeNewDeckProductHint : Strings.officeNewDeckAreaHint, Theme.quietText)
                .padding(.top, 4)
            label(Strings.officeNewDeckIcon)
            icons
            label(Strings.officeNewDeckColour)
            colours
            HStack(spacing: 8) {
                Spacer()
                WindowButton(title: Strings.cancel) { model.onClosed?() }
                WindowButton(title: model.editing == nil ? Strings.create : Strings.save, look: .main) { model.finish() }
            }
            .padding(.top, 16)
        }
        // The padding of Windows plus its line of 1: the line of the floating panel here is drawn
        // inside the frame, the PixelBorder of Windows outside its padding.
        .padding(EdgeInsets(top: 19, leading: 20, bottom: 17, trailing: 20))
        .fixedSize(horizontal: false, vertical: true)
    }

    private var nameField: some View {
        TextField("", text: $model.name)
            .textFieldStyle(.plain)
            .font(Theme.mono(Theme.textBody))
            .foregroundStyle(Theme.ink)
            .focused($nameFocused)
            .onSubmit { model.finish() }
            .onChange(of: model.name) { model.typed() }
            // A line of 17 and 6 inside a line of 1, as the text box of Windows: 31 high.
            .frame(height: OfficeLook.windowsLine(Theme.textBody))
            .padding(.horizontal, 10)
            .padding(.vertical, 7)
            .background(Theme.background)
            .hairlineFrame()
            .onAppear { nameFocused = true }
    }

    /// Group labels of the panel: the quiet lowercase section label of the window (D-518), small
    /// and mono in QuietText, as SectionLabel on Windows.
    private func label(_ text: String) -> some View {
        OfficeLook.tiny(text, Theme.quietText)
            .windowsLines(Theme.textTiny)
            .padding(.top, 14)
            // 9, not the 10 of Windows: the line of the label here is 1 point taller, and with 10 the
            // part under each label stood 1 point lower than on Windows (measured at 2x).
            .padding(.bottom, 9)
    }

    private func small(_ text: String, _ tone: Color) -> some View {
        Text(text)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(tone)
            .windowsLines(Theme.textSmall)
            .fixedSize(horizontal: false, vertical: true)
            .padding(.top, 6)
    }

    /// Product or Area, a switch of two parts in one hairline frame.
    private var kinds: some View {
        HStack(spacing: 0) {
            kind(.product, Strings.officeDeckProduct)
            kind(.area, Strings.officeDeckArea)
        }
        // The line stands outside the parts, as the PixelBorder of Windows: 25 high, not 23.
        .padding(1)
        .hairlineFrame()
    }

    private func kind(_ value: DeckKind, _ text: String) -> some View {
        let on = value == model.kind
        return Text(text)
            .font(Theme.mono(Theme.textBody))
            .foregroundStyle(on ? Theme.ink : Theme.quietText)
            .padding(.horizontal, 14)
            // 3 above and below a line of 17, as the text of WPF: the parts are 23, the switch 25.
            .frame(height: 23)
            .background(on ? Theme.raised : .clear)
            .contentShape(Rectangle())
            .onTapGesture { model.kind = value }
    }

    /// The 52 icons in rows of 14 cells, 32 by 28, as the wrap panel of Windows lays them in 480.
    private var icons: some View {
        LazyVGrid(columns: Array(repeating: GridItem(.fixed(32), spacing: 2), count: 14), alignment: .leading, spacing: 2) {
            ForEach(OfficeDecks.icons, id: \.self) { key in
                IconChoice(key: key, chosen: key == model.icon) { model.icon = key }
            }
        }
        // The last row keeps its 2 below, as each cell of the wrap panel of Windows does.
        .padding(.bottom, 2)
    }

    private var colours: some View {
        HStack(spacing: 4) {
            ForEach(OfficeDecks.colors, id: \.self) { name in
                Rectangle()
                    .fill(OfficeLook.deckColour(name))
                    .frame(width: 18, height: 18)
                    // The chosen colour has a line of Ink 2 points away from it.
                    .overlay {
                        if name == model.color {
                            Rectangle().strokeBorder(Theme.ink, lineWidth: Theme.iconLine).padding(-3)
                        }
                    }
                    .contentShape(Rectangle())
                    .onTapGesture { model.color = name }
                    .tip(name)
            }
        }
        // 2 above and 4 below, as the margins of the colours on Windows.
        .padding(.top, 2)
        .padding(.bottom, 4)
    }
}

/// One icon of the panel: the chosen one on Raised in Ink, the others Muted with the light layer
/// and Ink under the mouse.
private struct IconChoice: View {
    let key: String
    let chosen: Bool
    let pick: () -> Void

    @State private var hovering = false

    var body: some View {
        Glyph(key, .medium, chosen || hovering ? Theme.ink : Theme.muted)
            .frame(width: 32, height: 28)
            .background(chosen ? Theme.raised : Theme.hoverLayer.opacity(hovering ? 1 : 0))
            .contentShape(Rectangle())
            .onHover { inside in
                withAnimation(Motion.curve(Motion.standard, Motion.hover)) { hovering = inside }
            }
            .onTapGesture(perform: pick)
            .tip(key)
    }
}

extension View {
    /// The deck panel over a screen, under its bar. A click beside the panel closes it, as a menu
    /// does.
    func deckPanel(_ panel: OfficeDeckPanelModel?, close: @escaping () -> Void) -> some View {
        overlay {
            if let panel {
                ZStack(alignment: .top) {
                    Color.clear
                        .contentShape(Rectangle())
                        .onTapGesture(perform: close)
                    OfficeDeckPanelView(model: panel)
                        .padding(.top, 52)
                        .padding(.bottom, 12)
                }
                .transition(.opacity)
            }
        }
        .animation(Motion.curve(Motion.standard, Motion.expand), value: panel != nil)
    }
}
