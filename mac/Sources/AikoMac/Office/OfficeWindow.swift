import AikoKit
import AppKit
import SwiftUI

/// What an Office window shows: a card, a release (a goal of an area too) or a new release. One
/// new release is made at a time.
enum OfficeDocument: Hashable {
    case card(Int)
    case release(Int)
    case newRelease
}

/// The window of one card or one release: a document in one column (D-479, D-481, D-515). The twin
/// of OfficeWindow.cs. It stands over the terminal window, has no minimize and no zoom, and closes by
/// the cross of its bar or Esc: a minimized one would be a hidden window, and Aiko keeps a window
/// only while it is needed. It goes when the Office closes, and when what it shows is gone, here or
/// by an agent. One window per card or release; opening it again brings it forward.
@MainActor
final class OfficeWindow: InkCaretWindow, NSWindowDelegate {
    private struct Key: Hashable {
        let scene: ObjectIdentifier
        let document: OfficeDocument
    }

    private static var shown: [Key: OfficeWindow] = [:]

    private let key: Key
    private weak var scene: OfficeScene?

    /// What the page has open: its question, the list of a chip and the refusal it says.
    let page = OfficeDocumentState()

    /// The new release before it is made; nil in the window of a card or a release.
    let draft: NewReleaseDraft?

    private init(scene: OfficeScene, document: OfficeDocument, deck: String?, owner: NSWindow?) {
        key = Key(scene: ObjectIdentifier(scene), document: document)
        self.scene = scene
        draft = document == .newRelease ? NewReleaseDraft(deck: deck) : nil
        super.init(
            contentRect: NSRect(x: 0, y: 0, width: 640, height: 680),
            styleMask: [.titled, .closable, .resizable, .fullSizeContentView],
            backing: .buffered, defer: false)
        isReleasedWhenClosed = false
        delegate = self
        minSize = NSSize(width: 420, height: 320)
        titlebarAppearsTransparent = true
        titleVisibility = .hidden
        backgroundColor = Theme.nsBackground
        // The bar of the page has its own cross, as on Windows; the buttons of the system go.
        for button in [NSWindow.ButtonType.closeButton, .miniaturizeButton, .zoomButton] {
            standardWindowButton(button)?.isHidden = true
        }

        // The window draws no frame of the system, so its edge is the line of the floating panels.
        // The page starts at the top edge: its bar stands where the title bar of the system would.
        contentView = NSHostingView(rootView: OfficeDocumentPage(
            scene: scene, store: scene.store, state: page, draft: draft, document: document
        ) { [weak self] in
            self?.close()
        } create: { [weak self] in
            self?.createRelease()
        } titled: { [weak self] words in
            self?.title = words
        }.hairlineFrame().ignoresSafeArea())
        centre(over: owner)
    }

    /// Opens the window of a card or a release, or brings the open one forward.
    static func open(_ document: OfficeDocument, scene: OfficeScene, owner: NSWindow?) {
        open(document, deck: nil, scene: scene, owner: owner)
    }

    /// Opens the window of a new release in a deck, or in a deck chosen in the window when there is
    /// none: the "+" of the roadmap comes here through OfficeScene.newRelease(deck:).
    static func newRelease(deck: String?, scene: OfficeScene, owner: NSWindow?) {
        open(.newRelease, deck: deck, scene: scene, owner: owner)
    }

    private static func open(_ document: OfficeDocument, deck: String?, scene: OfficeScene, owner: NSWindow?) {
        let key = Key(scene: ObjectIdentifier(scene), document: document)
        let window = shown[key] ?? OfficeWindow(scene: scene, document: document, deck: deck, owner: owner)
        shown[key] = window
        window.makeKeyAndOrderFront(nil)
    }

    /// The open window of a document, for a self check.
    static func shown(_ document: OfficeDocument, of scene: OfficeScene) -> OfficeWindow? {
        shown[Key(scene: ObjectIdentifier(scene), document: document)]
    }

    /// Create of a new release: the release is made and its own window takes the place of this one.
    func createRelease() {
        guard let scene, let draft, let number = draft.create(scene.store, page) else { return }
        close()
        scene.openRelease(number)
    }

    /// The Office closed: its windows go with it.
    static func closeAll(of scene: OfficeScene) {
        for (key, window) in shown where key.scene == ObjectIdentifier(scene) {
            window.close()
        }
    }

    /// Esc closes the question or the list of the page first, then the window.
    override func cancelOperation(_ sender: Any?) {
        if !page.escape() {
            close()
        }
    }

    func windowWillClose(_ notification: Notification) {
        Self.shown[key] = nil
    }

    private func centre(over owner: NSWindow?) {
        guard let owner else {
            center()
            return
        }
        let room = owner.frame
        setFrameOrigin(NSPoint(x: room.midX - frame.width / 2, y: room.midY - frame.height / 2))
    }
}

/// The page of the window for what it shows. The title of the window follows the title of the card
/// or the name of the release; a card or a release that is gone closes it.
private struct OfficeDocumentPage: View {
    let scene: OfficeScene
    @ObservedObject var store: OfficeStore
    let state: OfficeDocumentState
    let draft: NewReleaseDraft?
    let document: OfficeDocument
    let close: () -> Void
    let create: () -> Void
    let titled: (String) -> Void

    var body: some View {
        page
            .onAppear { follow(store.office) }
            .onChange(of: store.book) { follow(store.office) }
    }

    @ViewBuilder
    private var page: some View {
        switch document {
        case .card(let number):
            OfficeCardPage(store: store, state: state, scene: scene, number: number, close: close)
        case .release(let number):
            OfficeReleasePage(store: store, state: state, scene: scene, number: number, close: close)
        case .newRelease:
            if let draft {
                OfficeNewReleasePage(store: store, state: state, draft: draft, create: create, close: close)
            }
        }
    }

    private func follow(_ office: OfficeData) {
        switch document {
        case .card(let number):
            guard let card = office.findCard(number) else { return close() }
            titled(card.title)
        case .release(let number):
            guard let release = office.findRelease(number) else { return close() }
            titled(release.name)
        case .newRelease:
            titled(office.findDeck(draft?.deck)?.kind == .area ? Strings.officeNewGoal : Strings.officeNewRelease)
        }
    }
}
