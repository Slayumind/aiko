import AikoKit
import AppKit
import SwiftUI

/// A card or a release in the panel at the right of a screen (mock-go, D-579): «Aiko · card» on top,
/// then the document; the panel scrolls it. The page has no keys line of its own: the screen shows
/// its pairs in the one keys line of the window (keyActions) and hands it its keys (key). ↑↓ go back
/// to the screen, which selects the neighbour row (onStep, D-585). Del puts the red strip at the top
/// of the page (D-552); held Space or the held red pair deletes, Esc takes the strip away. The core
/// says which pairs the line has (DocumentKeys); the page runs them. The twin of
/// OfficeDocumentPage.cs.
@MainActor
class DocumentPage: ObservableObject {
    /// A strip with its hold: the red one of a delete, or the green one of a held step.
    struct Strip {
        let hold: HoldModel
        let words: String
        let name: String
        var caption = Strings.holdStripCaption
        var ready = false
    }

    private(set) weak var host: DocumentHost?

    /// The store of the environment the card or the release lives in.
    var store: OfficeStore

    @Published private(set) var strip: Strip?

    /// The green strip of a held step, the ship of a release, while the key is down (D-591).
    @Published private(set) var held: Strip?

    /// Why the last change was refused, until the next one.
    @Published var said: String?

    /// E: counts the times the title was asked to take the keys.
    @Published private(set) var titleAsked = 0

    /// The page has nothing to show any more, or Esc closed it: the screen clears the selection.
    var onClose: (() -> Void)?
    /// The pairs of the page changed: the screen draws its keys line again.
    var onKeys: (() -> Void)?
    var onStep: ((Int) -> Void)?
    var onMove: ((Int) -> Void)?

    /// The page was opened from the words of another one (D-644): Esc goes back to it.
    var followed = false

    /// The page stands whole in the main zone, with no list beside it (D-595).
    var whole = false

    private var moment: Timer?

    init(host: DocumentHost, store: OfficeStore) {
        self.host = host
        self.store = store
    }

    // ---- what a page says ----

    /// «Aiko · карточка».
    var place: String { "" }

    /// The pairs of the keys line now, from the core.
    var keys: [DocumentKey] { [] }

    /// The card or the release of the page, for a screen that moves it along its row; nil for a page of
    /// something else.
    var work: OfficeWork? { nil }

    private var pairs: [DocumentKey] { whole ? DocumentKeys.whole(keys) : followed ? DocumentKeys.followed(keys) : keys }

    /// The words of the red strip and the name drawn in ink in them, or nil when nothing can go.
    var deleteWords: (words: String, name: String)? { nil }

    /// The caption, the words and the name of the green strip of a held step; nil for a page without
    /// one.
    var heldWords: (caption: String, words: String, name: String)? { nil }

    /// Whether the page is still the one of these: a screen keeps its page while the same card or
    /// release stays selected.
    func shows(_ store: OfficeStore, _ number: Int?) -> Bool { false }

    /// Runs an action of the page: the session, done or ship, the deck, a comment.
    func run(_ action: DocumentAction) {}

    func deleteForever() {}

    /// A key of the page itself, not of the keys line: F puts the cards of a release into today.
    func ownKey(_ name: String) -> Bool { false }

    /// Draws the page again from the store.
    func refresh() { changed() }

    func changed() {
        objectWillChange.send()
        onKeys?()
    }

    // ---- the keys ----

    var deleting: Bool { strip != nil }

    var keyActions: [KeyAction] {
        pairs.map { key in
            let release: @MainActor () -> Void = { [weak self] in self?.releaseHolds() }
            return KeyAction(key.pair, { [weak self] in if key.open { self?.start(key.action) } }, release: key.pair.holds ? release : nil)
        }
    }

    func close() { onClose?() }

    /// Esc takes the red strip away first.
    func closeQuestion() -> Bool {
        guard strip != nil else { return false }
        cancelDelete()
        return true
    }

    /// A key while no field of the page takes it. The arrows repeat as a list does; a held key of
    /// another pair does nothing twice.
    func key(_ event: NSEvent) -> Bool {
        guard let name = KeyNames.ofPair(event) else { return false }
        if ownKey(name) { return true }
        if name == InputMap.key(.hold) {
            guard let action = keys.first(where: { $0.pair.holds && $0.open })?.action else { return false }
            if !event.isARepeat { start(action) }
            return true
        }
        guard let action = DocumentKeys.actionOf(pairs, name) else { return false }
        switch action {
        case .neighbor: onStep?(KeyNames.step(event))
        case .step: onMove?(KeyNames.step(event))
        default: if !event.isARepeat { start(action) }
        }
        return true
    }

    /// Space went up: a hold that has not lasted its time ends with nothing done.
    func keyUp(_ event: NSEvent) -> Bool {
        guard KeyNames.of(event) == InputMap.key(.hold), strip != nil || held != nil else { return false }
        releaseHolds()
        return true
    }

    private func start(_ action: DocumentAction) {
        switch action {
        case .delete: askDelete()
        case .deleteForever: strip?.hold.press()
        case .ship: holdStep(action)
        case .edit: titleAsked += 1
        case .cancel where strip != nil: cancelDelete()
        case .close: close()
        case .neighbor: onStep?(1)
        case .step: onMove?(1)
        default: run(action)
        }
    }

    /// The red strip over the page, with the words of the core (Del).
    func askDelete() {
        guard strip == nil, let asked = deleteWords else { return }
        let hold = HoldModel()
        hold.confirmed = { [weak self] in
            self?.cancelDelete()
            self?.deleteForever()
        }
        strip = Strip(hold: hold, words: asked.words, name: asked.name)
        onKeys?()
    }

    private func cancelDelete() {
        strip?.hold.release()
        strip = nil
        onKeys?()
    }

    /// Space went down on a step that is held, not pressed: the green strip shows over the page and
    /// fills; held its time, the step is done (D-591).
    private func holdStep(_ action: DocumentAction) {
        guard held == nil, strip == nil, let asked = heldWords else { return }
        let hold = HoldModel()
        hold.confirmed = { [weak self] in
            self?.held = nil
            self?.run(action)
        }
        held = Strip(hold: hold, words: asked.words, name: asked.name, caption: asked.caption, ready: true)
        hold.press()
    }

    /// The key or the mouse let go: the red strip empties, and a held step that has not lasted its
    /// time goes away with nothing done.
    private func releaseHolds() {
        strip?.hold.release()
        if let held {
            held.hold.release()
            self.held = nil
        }
    }

    // ---- for the pages ----

    /// A name in the words of the page was clicked (D-644): a card or a decision opens in this panel,
    /// a file in the editor.
    func openLink(_ deck: OfficeDeck?, _ link: CardLink) {
        guard let host else { return }
        switch link.kind {
        case .card:
            if let number = Int(link.target) { host.follow(self, CardPage(host: host, store: store, number: number)) }
        case .decision:
            host.follow(self, DecisionPage(host: host, store: store, deck: deck, id: link.target))
        case .file:
            ShellLinks.open(link.line.map { "\(link.target):\($0)" } ?? link.target, folder: "")
        }
    }

    /// One change by the person. A refusal is said under the properties until the next change.
    @discardableResult
    func change(goal: Bool = false, _ change: (OfficeData) -> OfficeResult) -> OfficeResult {
        said = nil
        let result = store.change(change)
        said = OfficeLook.refusal(result, goal: goal)
        return result
    }

    /// The open session that works on this now, in words; empty without one.
    func sessionWords(_ link: SessionLink?) -> (text: String, runs: Bool) {
        guard let link, let environment = host?.environment(ofSession: link.session) else { return ("", false) }
        let running = TimeInterval(OfficeStore.now.ticks - link.since.ticks) / TimeInterval(OfficeMoment.ticksPerSecond)
        return (DocumentKeys.session(environment, running), true)
    }

    /// The moment of done or ship (mock-judge, mock-rw2): the divisions of a bar light up one by one.
    /// Many go faster (FillMoment). Without motion they are lit at once. show draws the bar with so
    /// many lit. Gives back the moment, for its sound. The count follows the clock, not the ticks, so
    /// a late tick catches up and the light stays with the sound.
    @discardableResult
    func lightOneByOne(_ count: Int, _ show: @escaping @MainActor (Int) -> Void) -> FillMoment {
        moment?.invalidate()
        let usual = Motion.screen * 1000
        guard !Motion.reduceMotion, count > 0 else {
            show(count)
            return .still(usual)
        }
        let fill = FillMoment(count: count, usualStepMs: usual)
        var lit = 0
        show(lit)
        let start = ProcessInfo.processInfo.systemUptime
        let timer = Timer(timeInterval: fill.stepMs / 1000, repeats: true) { [weak self] _ in
            MainActor.assumeIsolated {
                let now = fill.litAt((ProcessInfo.processInfo.systemUptime - start) * 1000)
                if now > lit {
                    lit = now
                    show(lit)
                }
                if lit >= count { self?.moment?.invalidate() }
            }
        }
        moment = timer
        RunLoop.main.add(timer, forMode: .common)
        return fill
    }
}

/// The page in its panel, or whole in the main zone.
struct DocumentPageView: View {
    @ObservedObject var page: DocumentPage

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            SmallText(page.place, Theme.quietText)
            if let strip = page.held ?? page.strip {
                HoldStrip(hold: strip.hold, words: strip.words, names: [strip.name], caption: strip.caption, ready: strip.ready)
                    .padding(.top, 12)
                    .padding(.bottom, 4)
            }
            Group {
                switch page {
                case let card as CardPage: CardPageView(page: card)
                case let release as ReleasePage: ReleasePageView(page: release)
                case let decision as DecisionPage: DecisionPageView(page: decision)
                default: EmptyView()
                }
            }
            .padding(.top, 12)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(.horizontal, Theme.panelSide)
        .padding(.vertical, Theme.panelTop)
    }
}
