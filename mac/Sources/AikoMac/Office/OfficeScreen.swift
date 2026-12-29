import AikoKit
import AppKit
import SwiftUI

/// One screen of the Office. It draws itself from the stores of the scene, and again when the Office
/// of any environment changes, by the window or by an agent. The twin of OfficeView in
/// OfficeScene.cs.
@MainActor
class OfficeScreen: ObservableObject {
    private(set) weak var scene: OfficeScene?

    /// The card or the release in the panel, in place of a window (D-579): the page of the selected,
    /// kept while the same one stays selected so a field keeps its text and the red strip its
    /// question; or the page of a new release R opened.
    @Published private(set) var page: DocumentPage?

    /// The page of a new release, until the selection changes or Esc.
    private var draft: ReleasePage?

    /// The pages opened one from another by the names in their words (D-644), the last on top. They
    /// stand over the page of the selected, and go when something else is selected.
    private var followed: [DocumentPage] = []
    private var followedFrom: OfficeWork?
    private var under: DocumentPage?

    init(scene: OfficeScene? = nil) { self.scene = scene }

    /// The weight of each deck on the lens of the screen; nil for a screen that weighs nothing, as a
    /// deck or the search (D-595).
    var weights: [DeckId: String]? { nil }

    /// The card or the release selected on the screen, which Cmd+Enter goes into.
    var selected: OfficeWork? { nil }

    /// The keys line of the screen.
    var keyActions: [KeyAction] { [] }

    /// Draws the screen again from the stores.
    func refresh() { changed() }

    func clearSelection() {}

    /// ↑ (−1) or ↓ (+1): the neighbour row of the screen is selected (D-585), from the screen or from
    /// the page in the panel.
    func step(_ step: Int) {}

    /// A release asked for from the panel of a card: a screen that shows releases selects it in place
    /// and answers true; the others let the scene open its deck.
    func selectRelease(_ store: OfficeStore, _ number: Int) -> Bool { false }

    /// Whether a session works on the selected already, nil with no card or release selected.
    var sessionRuns: Bool? {
        guard let scene, let work = selected else { return nil }
        return scene.sessionOf(work.store, work.kind, work.number) != nil
    }

    /// What the screen shows changed: its page, its picture and its pairs.
    func changed() {
        objectWillChange.send()
        showPage()
        // The first drawing is told by the scene itself, when the screen is in its place.
        if scene?.screen === self { scene?.showKeys() }
    }

    /// Cmd+Enter: into the session of the selected card or release. False with nothing selected.
    @discardableResult
    func enterSession() -> Bool {
        guard let work = selected else { return false }
        scene?.enterSession(work.store, work.kind, work.number)
        return true
    }

    /// Enter on a selected release: it opens whole in the main zone (D-595).
    func openWhole() {
        guard let work = selected, work.kind == .release else { return }
        scene?.openWhole(work.store, work.number)
    }

    /// R: a new release of a deck in the panel, where a release opens (D-579).
    func newRelease(_ store: OfficeStore, _ deck: String?) {
        guard let scene else { return }
        clearSelection()
        draft = wired(ReleasePage(host: scene, store: store, number: nil, deck: deck)) { [weak self] in
            self?.draft = nil
            self?.changed()
        }
        changed()
    }

    func search() { scene?.go(OfficePlace(.search)) }

    // ---- the keys ----

    /// The page in the panel first, then the arrows, then the pairs of the line: what it offers runs,
    /// nothing else (D-609).
    func key(_ event: NSEvent) -> Bool {
        if pageKey(event) { return true }
        switch KeyNames.ofPair(event) {
        case InputMap.key(.pick):
            step(KeyNames.step(event))
            return true
        case InputMap.key(.step) where selected != nil:
            move(KeyNames.step(event))
            return true
        default:
            return KeyActions.press(event, in: keyActions)
        }
    }

    func keyUp(_ event: NSEvent) -> Bool { page?.keyUp(event) ?? false }

    /// A key for the page: Esc closes its question, then clears the selection; the other keys of its
    /// pairs run them.
    private func pageKey(_ event: NSEvent) -> Bool {
        guard let page else { return false }
        switch KeyNames.of(event) {
        case InputMap.key(.back):
            if !page.closeQuestion() { page.close() }
            return true
        case InputMap.key(.open) where page is ReleasePage && selected?.kind == .release:
            openWhole()
            return true
        default:
            return page.key(event)
        }
    }

    /// The pairs while a page is in the panel, and the pair of the column; a release in the panel
    /// also opens whole with Enter (D-595). A page that asks has only its answers. Nil without a page.
    var pageKeys: [KeyAction]? {
        guard let page, let scene else { return nil }
        if page.deleting { return page.keyActions }
        var actions = page.keyActions
        if page is ReleasePage, selected?.kind == .release {
            // In place of the Enter of the page itself: «to the deck» of a shipped release or a reached
            // goal is on the whole page.
            actions.removeAll { $0.pair.key == InputMap.key(.open) }
            actions.insert(KeyAction(InputMap.pair(.open, Strings.keysWhole)) { [weak self] in self?.openWhole() }, at: min(1, actions.count))
        }
        return scene.withColumn(actions)
    }

    /// One step along its row: of the selected from the screen, of its own card or release from the page
    /// (D-588). The change refuses at an end of the row and for a done card; the selection stays on
    /// what moved.
    func move(_ direction: Int, _ moved: OfficeWork? = nil) {
        guard let work = moved ?? selected else { return }
        scene?.change(work.store) { office in
            work.kind == .card
                ? OfficeDay.step(office, work.number, direction, OfficeStore.now)
                : OfficePlan.step(office, .month, work.number, direction, OfficeStore.now)
        }
    }

    // ---- the page ----

    private func showPage() {
        guard let scene else { return }
        guard let work = selected else {
            (followed, under) = ([], nil)
            page = draft
            return
        }
        draft = nil
        if let top = followed.last, work.same(followedFrom) {
            page = top
            top.refresh()
            return
        }
        followed = []
        if let under {
            page = under
            self.under = nil
        }
        if let page, page.shows(work.store, work.number), (page is CardPage) == (work.kind == .card) {
            page.refresh()
            return
        }
        let made: DocumentPage = work.kind == .card
            ? CardPage(host: scene, store: work.store, number: work.number)
            : ReleasePage(host: scene, store: work.store, number: work.number)
        page = wired(made) { [weak self] in self?.clearSelection() }
    }

    /// A page opened from the words of the one in the panel; closed, it gives the place back.
    func follow(_ next: DocumentPage) {
        if followed.isEmpty { (under, followedFrom) = (page, selected) }
        next.followed = true
        followed.append(wired(next) { [weak self, weak next] in
            guard let self, let top = self.followed.last, top === next else { return }
            self.followed.removeLast()
            self.changed()
        })
        changed()
    }

    /// The page asks to close while it draws itself (its card was archived by an agent): the screen
    /// clears after the drawing is over.
    private func wired<Page: DocumentPage>(_ page: Page, close: @escaping @MainActor () -> Void) -> Page {
        page.onClose = { DispatchQueue.main.async { MainActor.assumeIsolated(close) } }
        page.onKeys = { [weak self] in self?.scene?.showKeys() }
        page.onStep = { [weak self] in self?.step($0) }
        page.onMove = { [weak self, weak page] in self?.move($0, page?.work) }
        return page
    }
}

/// A screen with its panel on the right: the page of the selected card or release, or what the
/// screen itself says of the selection.
struct ScreenSplit<Screen: OfficeScreen, Stage: View, Panel: View>: View {
    @ObservedObject var screen: Screen
    let pane: Pane
    let memory: PaneMemory
    /// Whether the screen has words of its own for the panel while no page stands in it.
    let says: Bool
    var panelId: AnyHashable = 0
    /// Whether the panel takes the whole width of the stage, with its saved width (StageSplit).
    var panelOnly: (CGFloat, Double?) -> Bool = { _, _ in false }
    @ViewBuilder let stage: () -> Stage
    @ViewBuilder let panel: () -> Panel

    var body: some View {
        StageSplit(
            pane: pane, memory: memory, shown: screen.page != nil || says,
            panelId: screen.page.map { AnyHashable(ObjectIdentifier($0)) } ?? panelId,
            dismissed: { screen.page?.close() ?? screen.clearSelection() }, panelOnly: panelOnly, stage: stage
        ) {
            if let page = screen.page {
                DocumentPageView(page: page)
            } else {
                VStack(alignment: .leading, spacing: 0) { panel() }
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .padding(.horizontal, Theme.panelSide)
                    .padding(.vertical, Theme.panelTop)
            }
        }
    }
}
