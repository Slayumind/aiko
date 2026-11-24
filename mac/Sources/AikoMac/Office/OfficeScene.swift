import AikoKit
import SwiftUI

/// The screens of the Office (D-468, D-473).
enum OfficePage: Hashable {
    /// The register of all decks: the first screen (D-475).
    case decks

    /// One deck: three columns of statuses, cards grouped by releases (D-477).
    case deck

    /// Today, Tomorrow and later this week (D-492).
    case focus

    /// This month, next month and later (D-482).
    case roadmap

    /// The archive of all decks of the environment (D-485).
    case archive
}

/// Where the Office is: a screen, the deck of the Deck screen, and the release to show first.
struct OfficePlace: Hashable {
    let page: OfficePage
    var deck: String?
    var release: Int?

    init(_ page: OfficePage, deck: String? = nil, release: Int? = nil) {
        self.page = page
        self.deck = deck
        self.release = release
    }
}

/// The model of the screen on show. A screen that has a panel or a field open closes it on Esc
/// before Esc goes back a screen.
enum OfficeScreen {
    case decks(OfficeDecksModel)
    case deck(OfficeDeckModel)

    /// Focus, roadmap and archive: only their bar for now (stage M2-3 of AIKO-577).
    case bare(OfficePage)
}

/// The Office inside the terminal window, on the place of the list and the terminal, as the
/// settings are (D-468). The twin of OfficeScene.cs: the screens with their way back, and what the
/// screens ask the window to do. The way out is the lit Office button, a pill or Esc.
@MainActor
final class OfficeScene: ObservableObject {
    let store: OfficeStore

    @Published private(set) var place: OfficePlace
    @Published private(set) var screen: OfficeScreen

    private var back: [OfficePlace] = []

    /// A card is to be opened in its own window (D-479).
    var onCardAsked: ((Int) -> Void)?

    /// A release or a goal is to be opened in its own window (D-515).
    var onReleaseAsked: ((Int) -> Void)?

    /// A new release is to be made in its own window, in a deck or in one chosen there (D-515).
    var onNewReleaseAsked: ((String?) -> Void)?

    /// A session is to start for a card (D-481) or for a release (D-515).
    var onSessionAsked: ((Int) -> Void)?
    var onReleaseSessionAsked: ((Int) -> Void)?

    init(store: OfficeStore, place: OfficePlace = OfficePlace(.decks)) {
        self.store = store
        self.place = place
        screen = .bare(place.page)
        screen = makeScreen(place)
        store.watchFolder()
    }

    var canGoBack: Bool { !back.isEmpty }

    func go(_ next: OfficePlace) {
        guard next != place else { return }
        back.append(place)
        show(next)
    }

    func goBack() {
        if let previous = back.popLast() {
            show(previous)
        }
    }

    /// Esc: what the screen has open closes first, then the screen goes back. False on the first
    /// screen with nothing open: then Esc leaves the Office.
    func escape() -> Bool {
        let closed: Bool
        switch screen {
        case .decks(let model): closed = model.escape()
        case .deck(let model): closed = model.escape()
        case .bare: closed = false
        }

        if closed {
            return true
        }

        guard canGoBack else { return false }
        goBack()
        return true
    }

    func openCard(_ number: Int) {
        onCardAsked?(number)
    }

    func openRelease(_ number: Int) {
        onReleaseAsked?(number)
    }

    /// The window of a new release: the "+" of the roadmap gives its deck, or nil to choose one.
    func newRelease(deck: String?) {
        onNewReleaseAsked?(deck)
    }

    func startSession(_ card: Int) {
        onSessionAsked?(card)
    }

    func startReleaseSession(_ release: Int) {
        onReleaseSessionAsked?(release)
    }

    /// The scene goes off screen: the watch of the folder goes with it.
    func leave() {
        store.leave()
    }

    private func show(_ next: OfficePlace) {
        place = next
        screen = makeScreen(next)
    }

    private func makeScreen(_ place: OfficePlace) -> OfficeScreen {
        switch place.page {
        case .decks: return .decks(OfficeDecksModel(scene: self))
        case .deck: return .deck(OfficeDeckModel(scene: self, deck: place.deck ?? "", release: place.release))
        default: return .bare(place.page)
        }
    }
}

/// The Office on screen: the screen of the place, faded in as on Windows.
struct OfficeSceneView: View {
    @ObservedObject var scene: OfficeScene

    var body: some View {
        Group {
            switch scene.screen {
            case .decks(let model): OfficeDecksView(model: model, store: scene.store)
            case .deck(let model): OfficeDeckView(model: model, store: scene.store)
            case .bare(let page): OfficeBareView(scene: scene, page: page)
            }
        }
        .id(scene.place)
        .transition(.opacity)
        .animation(Motion.curve(Motion.standard, Motion.expand), value: scene.place)
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .background(Theme.background)
    }
}

/// A screen of the Office that stage M2-3 brings: for now its bar, so the way to it and back is
/// there already.
private struct OfficeBareView: View {
    let scene: OfficeScene
    let page: OfficePage

    var body: some View {
        VStack(spacing: 0) {
            OfficeBar {
                OfficeCrumb(scene: scene, icon: { Glyph(icon, .medium, Theme.ink) }, name: name)
            } actions: {}
            Spacer()
        }
    }

    private var icon: String {
        switch page {
        case .focus: return "location-crosshairs"
        case .roadmap: return "flag"
        default: return "box"
        }
    }

    private var name: String {
        switch page {
        case .focus: return Strings.officeFocus
        case .roadmap: return Strings.officeRoadmap
        default: return Strings.archiveTitle
        }
    }
}
