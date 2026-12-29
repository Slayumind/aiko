import AikoKit
import AppKit
import Combine
import SwiftUI

/// The Office in the main zone of the window (D-595). It shows the Offices of all environments at
/// once (D-521): one store per environment, in the order of the settings, each with its own files.
/// The way back is Esc. Over every screen stands one line when the files are in trouble
/// (OfficeStore.trouble): the screens do not each say it. The twin of OfficeScene.cs.
@MainActor
final class OfficeScene: ObservableObject, DocumentHost {
    /// The stores of all environments, the first environment of the settings first.
    let stores: [OfficeStore]

    let live: OfficeLive

    /// The widths of the panels on the right of the screens (D-560).
    let panes: PaneMemory

    /// The list a name of a page opens, over the whole zone.
    let float = OfficeFloat()

    @Published private(set) var place: OfficePlace
    @Published private(set) var screen = OfficeScreen()

    /// The panel of a new deck, or of a deck that is edited, over the screen.
    @Published private(set) var deckPanel: NewDeckModel?

    /// The pointer rests on a deck of the column: its rows or divisions stay bright and the rest
    /// fades (D-595).
    @Published var lit: DeckId?

    /// Counts the drawings: the column of decks draws again with the screen.
    @Published private(set) var drawn = 0

    /// The refusal of the last change on a screen without a place of its own for words, until the
    /// next change or another screen.
    @Published private(set) var said: String?

    /// One line over the Plan after the first run, what Aiko set up (D-602). It stays while this
    /// Office is open.
    @Published var notice: String?

    /// The scales the Plan and the decks were left in, while the window lives (D-586, D-595).
    var planScale = PlanScale.day
    var deckScale = DeckScale.day

    /// Whether the left column of the window is folded, and how Cmd+B folds it: the window gives
    /// both, so every line of the Office starts with the same pair (D-595).
    var columnFolded: () -> Bool = { false }
    var columnToggle: () -> Void = {}

    /// The pairs of the screen changed, or the place did: the window draws its keys line and chips.
    var onKeys: (([KeyAction]) -> Void)?
    var onPlace: (() -> Void)?

    /// A session is to start for a card (D-481, D-497), for a deck without a first message (D-565)
    /// or for a release, and an open one is to come forward.
    var onCardSession: ((OfficeStore, Int) -> Void)?
    var onDeckSession: ((OfficeStore, String) -> Void)?
    var onReleaseSession: ((OfficeStore, Int) -> Void)?
    var onSession: ((String) -> Void)?

    /// The environment of an open session by its id, and the sign of it. Without a window around it
    /// (a check) every link counts as open, in the environment of its Office.
    var sessionEnvironment: ((String) -> String?)?
    var sessionSign: ((String) -> StateSign?)?

    /// The conversations of all environments that the search finds for a query (D-556), and the one
    /// it chose: it goes on in its own environment.
    var findConversations: (String) -> [SearchConversation] = { _ in [] }
    var onConversation: ((String) -> Void)?

    private var back: [OfficePlace] = []
    private var lensLeft = OfficePage.plan
    private var watches: [AnyCancellable] = []
    private var around = ""

    init(stores: [OfficeStore], place: OfficePlace? = nil, live: OfficeLive = OfficeLive(), panes: PaneMemory = PaneMemory()) {
        self.stores = stores
        self.live = live
        self.panes = panes
        self.place = place ?? OfficePlace(.plan)
        for store in stores {
            watches.append(store.$book.dropFirst().sink { [weak self] _ in self?.redrawSoon() })
            watches.append(store.$trouble.dropFirst().sink { [weak self] _ in self?.redrawSoon() })
            store.watchFolder()
        }
    }

    /// The first screen. Called when the window has given the scene all it knows.
    func start() { showPlace() }

    // ---- what the screens ask ----

    /// The store of an environment by its name, or the first one for a name it does not know.
    func storeOf(_ environment: String?) -> OfficeStore {
        stores.first { $0.environment == environment } ?? stores[0]
    }

    /// Whether no environment has a deck yet (D-602), or a card.
    var noDecks: Bool { OfficeDecks.noneIn(stores.map(\.office)) }
    var noCards: Bool { stores.allSatisfy(\.office.cards.isEmpty) }

    /// The signs of the sessions linked in the Office of a store.
    func signs(_ store: OfficeStore) -> SessionSigns {
        guard let sessionSign else { return [:] }
        return Dictionary(store.office.sessions.compactMap { link in sessionSign(link.session).map { (link.session, $0) } }) { first, _ in first }
    }

    /// The Offices for the boards of the Plan.
    var planOffices: [PlanOffice] { stores.map { PlanOffice($0.environment, $0.office, sessions: signs($0)) } }

    /// The deck of a code in any environment: a code is one deck in the whole Office (D-529).
    func deck(_ code: String?) -> OfficeDeck? {
        guard let code, !code.isEmpty else { return nil }
        return stores.lazy.compactMap { $0.office.findDeck(code) }.first
    }

    /// The colour of a deck in a bar or a chart. «Другое» has barTrack, a grey that no deck gets: muted
    /// is one of the thirteen colours, so the rest looked like a deck of that colour.
    func barColour(_ code: String?) -> Color {
        guard let code, !code.isEmpty else { return Theme.barTrack }
        return OfficeLook.deckColour(deck(code)?.color)
    }

    /// The name of a deck; the cards without a deck are «Другое».
    func deckName(_ code: String?) -> String {
        guard let code, !code.isEmpty else { return Strings.planOther }
        return deck(code)?.name ?? code
    }

    /// The limit of an environment, as its chip shows it; nil without numbers.
    func limit(_ environment: String) -> LimitBadge? {
        LimitBadge.nearest(live.limits(environment), Date())
    }

    /// The lens the Office came through to the screen that is open: a release opened whole keeps the
    /// chip of the Plan or the dashboard lit (D-595); a deck and the search light none.
    var lens: OfficePage? {
        switch place.page {
        case .plan, .dashboard: place.page
        case .release: lensLeft
        default: nil
        }
    }

    // ---- the way ----

    var canGoBack: Bool { !back.isEmpty }

    func go(_ next: OfficePlace) {
        guard next != place else {
            // The person may have selected something else there since: the card asked for opens again.
            if next.shows(screen.selected) { redraw() } else { showPlace() }
            return
        }
        back.append(place)
        place = next
        showPlace()
    }

    func goBack() {
        guard let last = back.popLast() else { return }
        place = last
        showPlace()
    }

    /// A card opens on its deck, selected, with the card in the panel (D-579).
    func openCard(_ store: OfficeStore, _ number: Int) { go(.of(store.office, store.environment, .card, number)) }

    /// A release or a goal opens on its deck the same way, unless the screen shows it in place
    /// (D-586).
    func openRelease(_ store: OfficeStore, _ number: Int) {
        if !screen.selectRelease(store, number) {
            go(.of(store.office, store.environment, .release, number))
        }
    }

    func follow(_ from: DocumentPage, _ page: DocumentPage) { screen.follow(page) }

    /// Enter on a selected release (D-595): the release whole in the main zone, Esc back.
    func openWhole(_ store: OfficeStore, _ release: Int) {
        go(OfficePlace(.release, release: release, environment: store.environment))
    }

    func environment(ofSession id: String) -> String? {
        guard let sessionEnvironment else {
            return stores.first { $0.office.sessions.contains { $0.session == id } }?.environment
        }
        return sessionEnvironment(id)
    }

    /// Cmd+Enter on a card or a release, on every screen: the open session that works on it comes
    /// forward in its own environment, or a new one starts (D-570); never a second one.
    func enterSession(_ store: OfficeStore, _ kind: WorkKind, _ number: Int) {
        if let link = sessionOf(store, kind, number) {
            onSession?(link.session)
        } else if kind == .card {
            onCardSession?(store, number)
        } else {
            onReleaseSession?(store, number)
        }
    }

    // ---- the deck panel ----

    /// A new deck in an environment, the others to choose from: the «+» at its name in the column.
    func newDeck(_ store: OfficeStore) { openDeckPanel(NewDeckModel(stores: [store] + stores.filter { $0 !== store })) }

    func editDeck(_ store: OfficeStore, _ deck: OfficeDeck) { openDeckPanel(NewDeckModel(stores: [store], editing: deck)) }

    private func openDeckPanel(_ panel: NewDeckModel) {
        guard deckPanel == nil else { return }
        panel.onClosed = { [weak self] in self?.closeDeckPanel() }
        deckPanel = panel
        showKeys()
    }

    func closeDeckPanel() {
        deckPanel = nil
        showKeys()
    }

    // ---- changes ----

    /// One change by the person on a screen without a place of its own for words (the plan, the
    /// search): a refusal is said in the line over the screen until the next change.
    @discardableResult
    func change(_ store: OfficeStore, _ change: (OfficeData) -> OfficeResult) -> OfficeResult {
        let result = store.change(change)
        said = OfficeLook.refusal(result)
        return result
    }

    /// The same for a change that moves cards between the Office and its archive.
    @discardableResult
    func changeBook(_ store: OfficeStore, _ change: (OfficeBook) -> OfficeBookResult) -> OfficeBookResult {
        let result = store.changeBook(change)
        said = OfficeLook.refusal(result)
        return result
    }

    /// The words over the screen: with two environments a trouble names the one whose files it is
    /// about. Without trouble, the refusal of the last change.
    var trouble: String? {
        guard let troubled = stores.first(where: { $0.trouble != nil }), let words = troubled.trouble else { return said }
        return stores.count > 1 ? troubled.environment + ": " + words : words
    }

    // ---- the keys ----

    /// The pairs of a screen as a keys line, the pair of the column last; with no deck yet also the
    /// pair of the first one.
    func keys(_ pairs: [KeyPair], _ act: (KeyPair) -> KeyAction) -> [KeyAction] {
        withColumn((noDecks ? [newDeckKey] : []) + pairs.map(act))
    }

    /// The keys line of a page: the pair of the column last, and only the answers while it asks.
    func keysOf(_ page: DocumentPage) -> [KeyAction] {
        page.deleting ? page.keyActions : withColumn(page.keyActions)
    }

    func withColumn(_ actions: [KeyAction]) -> [KeyAction] {
        actions + [KeyAction(PaneWidths.toggle(folded: columnFolded())) { [weak self] in self?.columnToggle() }]
    }

    var newDeckKey: KeyAction {
        KeyAction(OfficeDecks.newDeckPair) { [weak self] in self.map { $0.newDeck($0.stores[0]) } }
    }

    /// The keys line of the screen; while the panel of a deck is open, its pairs alone (as on Windows).
    func showKeys() { onKeys?(deckPanel?.keyActions ?? screen.keyActions) }

    /// A key of the keyboard while no field takes it. Esc goes back a screen; on the first screen it
    /// stays: the Office is a branch, and the agents are Cmd+1 away (D-595).
    func key(_ event: NSEvent) -> Bool {
        if let deckPanel { return deckPanel.key(event) }
        if float.anchor != nil, KeyNames.of(event) == InputMap.key(.back) {
            float.close()
            return true
        }
        if noDecks, KeyNames.of(event) == InputMap.key(.new) {
            newDeck(stores[0])
            return true
        }
        if screen.key(event) { return true }
        if KeyNames.of(event) == InputMap.key(.back) {
            goBack()
            return true
        }
        // A plain key the screen has no use for makes no sound; the keys of the window go on.
        return event.modifierFlags.isDisjoint(with: [.command, .control, .option])
    }

    func keyUp(_ event: NSEvent) -> Bool {
        guard deckPanel == nil else { return false }
        return screen.keyUp(event)
    }

    // ---- drawing ----

    /// The sessions or the limits of the window changed: a screen draws again when one of what it
    /// says of them changed (D-578).
    func windowChanged() {
        if around != aroundNow() { redraw() }
    }

    /// The conversations were read again: the screen finds once more.
    func conversationsRead() { redraw() }

    /// The window closed with the Office in it: it stays for the next show, but nothing watches its
    /// folders. Shown again, it reads what agents changed meanwhile.
    func pause() { stores.forEach { $0.leave() } }

    func resume() {
        for store in stores {
            store.watchFolder()
            store.reload()
        }
    }

    /// The scene goes off screen: the watch of every folder goes with it.
    func leave() {
        watches = []
        pause()
    }

    private func aroundNow() -> String {
        let signs = stores.flatMap { store in store.office.sessions.map { "\($0.session)=\(sessionSign?($0.session)?.rawValue ?? "")" } }
        let limits = stores.map { limit($0.environment).map { "\($0.agent)\($0.percent)" } ?? "" }
        let sessions = live.sessions()
        return (signs + limits + ["\(sessions.waiting)", sessions.firstWaiting ?? ""]).joined(separator: ",")
    }

    /// After the change is in: the publisher speaks before the value is set.
    private func redrawSoon() {
        DispatchQueue.main.async { [weak self] in self?.redraw() }
    }

    private func redraw() {
        around = aroundNow()
        screen.refresh()
        drawn += 1
        showKeys()
    }

    private func showPlace() {
        said = nil
        float.close()
        if place.page == .plan || place.page == .dashboard { lensLeft = place.page }
        around = aroundNow()
        screen = switch place.page {
        case .plan: PlanScreen(scene: self)
        case .deck: DeckScreen(scene: self, place: place)
        case .release: ReleaseScreen(scene: self, place: place)
        case .dashboard: DashScreen(scene: self)
        case .search: SearchScreen(scene: self, only: place.filter)
        }
        screen.refresh()
        drawn += 1
        showKeys()
        onPlace?()
    }
}

/// The Office on screen. The old screen fades over the new one, as on Windows.
struct OfficeSceneView: View {
    @ObservedObject var scene: OfficeScene

    var body: some View {
        VStack(spacing: 0) {
            if let words = scene.trouble {
                SmallText(words, Theme.caution)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .padding(EdgeInsets(top: 8, leading: Theme.pageGutter, bottom: 8, trailing: Theme.pageGutter))
                Rule()
            }
            ZStack {
                OfficeScreenView(screen: scene.screen, scene: scene)
                    .id(ObjectIdentifier(scene.screen))
                    .transition(.opacity)
            }
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
            .animation(Motion.curve(Motion.standard, Motion.screen), value: scene.place)
        }
        .background(Theme.background)
        .deckPanel(scene.deckPanel, close: { scene.closeDeckPanel() })
        .officeFloatLayer(scene.float)
    }
}

/// The view of one screen. It keeps its own screen while it fades out under the next one.
private struct OfficeScreenView: View {
    let screen: OfficeScreen
    let scene: OfficeScene

    var body: some View {
        Group {
            switch screen {
            case let plan as PlanScreen: PlanScreenView(screen: plan, scene: scene)
            case let deck as DeckScreen: DeckScreenView(screen: deck, scene: scene)
            case let release as ReleaseScreen: ReleaseScreenView(screen: release)
            case let dash as DashScreen: DashScreenView(screen: dash, scene: scene)
            case let search as SearchScreen: SearchScreenView(screen: search, scene: scene)
            default: Color.clear
            }
        }
        .background(Theme.background)
    }
}
