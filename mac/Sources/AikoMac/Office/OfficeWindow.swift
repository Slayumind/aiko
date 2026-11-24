import AikoKit
import AppKit
import SwiftUI

/// What an Office window shows: a card or a release (a goal of an area too).
enum OfficeDocument: Hashable {
    case card(Int)
    case release(Int)
}

/// The window of one card or one release: a document in one column (D-479, D-481, D-515). The twin
/// of OfficeWindow.cs. It stands over the terminal window, has no minimize and no zoom, and closes by
/// the cross of its bar or Esc: a minimized one would be a hidden window, and Aiko keeps a window
/// only while it is needed. It goes when the Office closes, and when what it shows is gone, here or
/// by an agent. One window per card or release; opening it again brings it forward.
@MainActor
final class OfficeWindow: NSWindow, NSWindowDelegate {
    private struct Key: Hashable {
        let scene: ObjectIdentifier
        let document: OfficeDocument
    }

    private static var shown: [Key: OfficeWindow] = [:]

    private let key: Key

    private init(scene: OfficeScene, document: OfficeDocument, owner: NSWindow?) {
        key = Key(scene: ObjectIdentifier(scene), document: document)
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
        contentView = NSHostingView(rootView: OfficeDocumentPage(store: scene.store, document: document) { [weak self] in
            self?.close()
        } titled: { [weak self] words in
            self?.title = words
        }.hairlineFrame())
        centre(over: owner)
    }

    /// Opens the window of a card or a release, or brings the open one forward.
    static func open(_ document: OfficeDocument, scene: OfficeScene, owner: NSWindow?) {
        let key = Key(scene: ObjectIdentifier(scene), document: document)
        let window = shown[key] ?? OfficeWindow(scene: scene, document: document, owner: owner)
        shown[key] = window
        window.makeKeyAndOrderFront(nil)
    }

    /// The Office closed: its windows go with it.
    static func closeAll(of scene: OfficeScene) {
        for (key, window) in shown where key.scene == ObjectIdentifier(scene) {
            window.close()
        }
    }

    /// Esc closes the window.
    override func cancelOperation(_ sender: Any?) {
        close()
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

/// The page of a card or a release. Stage M2-2 of AIKO-577 brings what it holds; for now it has
/// its bar: the deck icon and the title, and the cross. It closes itself when what it shows is
/// gone.
private struct OfficeDocumentPage: View {
    @ObservedObject var store: OfficeStore
    let document: OfficeDocument
    let close: () -> Void
    let titled: (String) -> Void

    var body: some View {
        let office = store.office
        VStack(spacing: 0) {
            OfficeBar {
                HStack(spacing: 8) {
                    OfficeLook.deckIcon(office.findDeck(deck(office)), .medium)
                    Text(title(office) ?? "")
                        .font(Theme.mono(Theme.textBody, weight: .medium))
                        .foregroundStyle(Theme.ink)
                        .lineLimit(1)
                        .truncationMode(.tail)
                }
            } actions: {
                OfficeAction(icon: "cross", tip: Strings.officeCardCloseTip, action: close)
            }
            Spacer()
        }
        .background(Theme.background)
        .onAppear { follow(office) }
        .onChange(of: store.book) { follow(store.office) }
    }

    /// The title of the window follows the title of the card; a card that is gone closes it.
    private func follow(_ office: OfficeData) {
        guard let words = title(office) else {
            close()
            return
        }
        titled(words)
    }

    private func title(_ office: OfficeData) -> String? {
        switch document {
        case .card(let number): return office.findCard(number)?.title
        case .release(let number): return office.findRelease(number)?.name
        }
    }

    private func deck(_ office: OfficeData) -> String? {
        switch document {
        case .card(let number): return office.findCard(number)?.deck
        case .release(let number): return office.findRelease(number)?.deck
        }
    }
}
