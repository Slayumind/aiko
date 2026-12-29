import AikoKit
import AppKit
import SwiftUI

/// What the panel "New deck" holds while it is open (D-500, D-508): a name, the environment the deck
/// lives in when the Office shows two (D-529), the folder of its sessions, the kind Product or Area
/// with its hint (D-471), one of the deck icons and one of the deck colours. The code of the deck is
/// made from the name by the core, free in every environment; a refusal is said in words under the
/// name.
///
/// The same panel edits a deck that is there (D-513). Its code stays: the numbers of its cards are made
/// with it. The twin of OfficeNewDeckPanel.cs.
@MainActor
final class NewDeckModel: ObservableObject {
    /// The environments a new deck may go to. A deck that is edited stays in its own.
    let stores: [OfficeStore]
    let editing: OfficeDeck?

    @Published var store: OfficeStore
    @Published var name = "" {
        didSet { problem = nil }
    }
    @Published var kind = DeckKind.product
    @Published var icon = "modules"
    @Published var color: String
    @Published private(set) var problem: String?

    /// The folder where the sessions of the deck start, nil for the Office folder (D-481).
    @Published var folder: String?

    /// The name has the keys: N and Del of the folder are letters then.
    @Published var typing = false

    /// The panel is done: cancelled, or the deck is made or saved.
    var onClosed: (() -> Void)?

    init(stores: [OfficeStore], editing: OfficeDeck? = nil) {
        self.stores = stores
        self.editing = editing
        store = stores[0]

        // A new deck takes the first colour no deck has yet, so decks stay apart from the start.
        let used = Set(stores.flatMap(\.office.decks).map { OfficeDecks.seenColor($0.color) })
        color = OfficeDecks.choiceColors.first { !used.contains($0) } ?? OfficeDecks.choiceColors[0]
        if let editing {
            name = editing.name
            kind = editing.kind
            icon = editing.icon
            color = editing.color
            folder = editing.folders.first
        }
    }

    /// Enter from anywhere in the panel, as its pair says.
    /// «Enter create · Esc cancel», or «save» when a deck is edited: the pairs of the panel, shown in
    /// the keys line of the window while it is open (D-609).
    var keyActions: [KeyAction] {
        [
            KeyAction(InputMap.pair(.open, editing == nil ? Strings.keysCreate : Strings.keysSave)) { [weak self] in self?.finish() },
            KeyAction(KeyPairs.cancel) { [weak self] in self?.onClosed?() },
        ]
    }

    func finish() {
        let name = name.trimmingCharacters(in: .whitespacesAndNewlines)
        if let editing { save(editing, name) } else { make(name) }
    }

    private func save(_ deck: OfficeDeck, _ name: String) {
        // Unchanged, the folders stay as they were; the chosen one goes first, the others are kept.
        let folders = folder == deck.folders.first ? deck.folders : OfficeDecks.withFolder(deck.folders, folder ?? "")
        let (kind, icon, color) = (kind, icon, color)
        let result = store.change { office in
            OfficeCards.editDeck(office, deck.code, .owner) { deck in
                var changed = deck
                changed.name = name
                changed.kind = kind
                changed.icon = icon
                changed.color = color
                changed.folders = folders
                return changed
            }
        }
        // Busy is said by the scene over the screen, so the panel only stays open.
        if result.done { onClosed?() } else {
            problem = result.refusal == .busy ? nil : OfficeLook.refusal(result) ?? Strings.officeNewDeckNoName
        }
    }

    private func make(_ name: String) {
        guard !name.isEmpty else {
            problem = Strings.officeNewDeckNoName
            return
        }
        let elsewhere = Set(stores.filter { $0 !== store }.flatMap { $0.office.decks.map(\.code) })
        let code = OfficeDecks.codeFor(store.office, name, elsewhere: elsewhere) ?? ""
        var deck = OfficeDeck(code: code, name: name)
        deck.kind = kind
        deck.icon = icon
        deck.color = color
        deck.folders = folder.map { [$0] } ?? []
        let result = store.change { OfficeCards.addDeck($0, deck, .owner, elsewhere: elsewhere) }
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

    func pickFolder() {
        let panel = NSOpenPanel()
        panel.message = Strings.pickProject
        panel.canChooseDirectories = true
        panel.canChooseFiles = false
        if let folder { panel.directoryURL = URL(fileURLWithPath: folder) }
        if panel.runModal() == .OK, let picked = panel.url { folder = picked.path }
    }

    /// The keys while the name does not take them.
    func key(_ event: NSEvent) -> Bool {
        switch KeyNames.of(event) {
        case InputMap.key(.back): onClosed?()
        case InputMap.key(.open): finish()
        case InputMap.key(.new): pickFolder()
        case InputMap.key(.delete) where folder != nil: folder = nil
        default: return event.modifierFlags.isDisjoint(with: [.command, .control])
        }
        return true
    }
}

/// The panel over the screen: at most 520 wide, in the look of every panel that floats over the window.
struct NewDeckPanel: View {
    /// The cells of the type the path has beside its pairs.
    private static let pathCells = 38

    @ObservedObject var model: NewDeckModel

    @FocusState private var nameFocused: Bool

    var body: some View {
        ViewThatFits(in: .vertical) {
            content
            ScrollView { content }
        }
        .frame(maxWidth: 520)
        .floatingPanel()
    }

    private var content: some View {
        VStack(alignment: .leading, spacing: 0) {
            Text(model.editing == nil ? Strings.officeNewDeck : Strings.officeEditDeck)
                .font(Theme.mono(Theme.textBody, weight: .medium))
                .foregroundStyle(Theme.ink)
            label(Strings.officeNewDeckName)
            nameField
            if let problem = model.problem { small(problem, Theme.caution).padding(.top, 6) }
            if let editing = model.editing {
                small(Strings.format(Strings.officeEditDeckCode, editing.code), Theme.quietText).padding(.top, 6)
            }
            if model.editing == nil, model.stores.count > 1 {
                label(Strings.officeNewDeckEnvironment)
                BracketChoice(
                    words: model.stores.map(\.environment), chosen: model.stores.firstIndex { $0 === model.store }, size: Theme.textBody
                ) { at in if let at { model.store = model.stores[at] } }
            }
            label(Strings.officeNewDeckFolder)
            folder
            label(Strings.officeNewDeckKind)
            BracketChoice(
                words: [Strings.officeDeckProduct, Strings.officeDeckArea], chosen: model.kind == .product ? 0 : 1, size: Theme.textBody
            ) { model.kind = $0 == 1 ? .area : .product }
            small(model.kind == .product ? Strings.officeNewDeckProductHint : Strings.officeNewDeckAreaHint, Theme.quietText).padding(.top, 10)
            label(Strings.officeNewDeckIcon)
            icons
            label(Strings.officeNewDeckColour)
            colours
        }
        .padding(EdgeInsets(top: 20, leading: 20, bottom: 20, trailing: 20))
        .fixedSize(horizontal: false, vertical: true)
    }

    private var nameField: some View {
        TextField("", text: $model.name)
            .textFieldStyle(.plain)
            .font(Theme.mono(Theme.textBody))
            .foregroundStyle(Theme.ink)
            .focused($nameFocused)
            .onSubmit { model.finish() }
            .onExitCommand { model.onClosed?() }
            .onChange(of: nameFocused) { _, now in model.typing = now }
            .onAppear { DispatchQueue.main.async { nameFocused = true } }
            .padding(.horizontal, 10)
            .padding(.vertical, 6)
            .background(Theme.background)
            .hairlineFrame()
    }

    /// The folder of the deck: its path and «N выбрать · Del убрать» beside it; without one, where the
    /// sessions start instead. While the name is typed N and Del belong to it, so only the verbs stand
    /// here, for a click (D-558). A long path keeps its end, where the name of the project is.
    private var folder: some View {
        let path = model.folder.map(Self.short)
        return VStack(alignment: .leading, spacing: 6) {
            HStack(spacing: Theme.keysPairGap) {
                small(path ?? Strings.officeNewDeckFolderNone, path == nil ? Theme.quietText : Theme.ink)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .tip(model.folder ?? "")
                KeyPairButton(action: KeyAction(KeyPair(key(.new), Strings.officeNewDeckFolderPick)) { model.pickFolder() })
                if model.folder != nil {
                    KeyPairButton(action: KeyAction(KeyPair(key(.delete), Strings.officeNewDeckFolderClear)) { model.folder = nil })
                }
            }
            if model.folder != nil { small(Strings.officeNewDeckFolderHint, Theme.quietText) }
        }
    }

    private func key(_ action: InputAction) -> String { model.typing ? "" : InputMap.key(action) }

    private static func short(_ folder: String) -> String {
        let path = (folder as NSString).abbreviatingWithTildeInPath
        return path.count <= pathCells ? path : "…" + path.suffix(pathCells - 1)
    }

    /// A label of the panel in the one style of section labels: quiet lower case (D-518).
    private func label(_ text: String) -> some View {
        OfficeLook.tiny(text, Theme.quietText).padding(.top, 14).padding(.bottom, 10)
    }

    private func small(_ text: String, _ tone: Color) -> some View {
        Text(text)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(tone)
            .fixedSize(horizontal: false, vertical: true)
    }

    /// The icons in cells of 32 by 28, as many in a row as fit: 14 in the 480 of a whole panel.
    private var icons: some View {
        LazyVGrid(columns: [GridItem(.adaptive(minimum: 32, maximum: 32), spacing: 2)], alignment: .leading, spacing: 2) {
            ForEach(OfficeDecks.icons, id: \.self) { key in
                IconChoice(key: key, chosen: key == model.icon) { model.icon = key }
            }
        }
        .padding(.bottom, 2)
    }

    private var colours: some View {
        HStack(spacing: 4) {
            ForEach(OfficeDecks.choiceColors, id: \.self) { name in
                Rectangle()
                    .fill(OfficeLook.deckColour(name))
                    .frame(width: 18, height: 18)
                    // The chosen colour carries the sign of a yes: a line around it is the focus of the keyboard.
                    .overlay {
                        if name == OfficeDecks.seenColor(model.color) {
                            SignOn(sign: .done, tone: Theme.background)
                        }
                    }
                    .contentShape(Rectangle())
                    .onTapGesture { model.color = name }
                    .tip(name)
            }
        }
        .padding(.top, 2)
        .padding(.bottom, 4)
    }
}

/// One icon of the panel: the chosen one on Raised in Ink, the others Muted and Ink under the mouse
/// (D-540).
private struct IconChoice: View {
    let key: String
    let chosen: Bool
    let pick: () -> Void

    @State private var hovering = false

    var body: some View {
        Glyph(key, .medium, chosen || hovering ? Theme.ink : Theme.muted)
            .frame(width: 32, height: 28)
            .background(chosen ? Theme.raised : .clear)
            .contentShape(Rectangle())
            .onHoverFading { hovering = $0 }
            .onTapGesture(perform: pick)
            .tip(key)
    }
}

extension View {
    /// The deck panel over a screen. A click beside the panel closes it, as a menu does. The screen
    /// under it lies under the scrim, still there and quieter.
    func deckPanel(_ panel: NewDeckModel?, close: @escaping () -> Void) -> some View {
        overlay {
            if let panel {
                ZStack(alignment: .top) {
                    Theme.scrim
                        .contentShape(Rectangle())
                        .onTapGesture(perform: close)
                    NewDeckPanel(model: panel)
                        .padding(EdgeInsets(top: 52, leading: Theme.pageGutter, bottom: 12, trailing: Theme.pageGutter))
                }
                .transition(.opacity)
            }
        }
        .animation(Motion.curve(Motion.standard, Motion.screen), value: panel != nil)
    }
}
