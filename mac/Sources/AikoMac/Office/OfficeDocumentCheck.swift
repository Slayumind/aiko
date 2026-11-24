import AikoKit
import AppKit
import SwiftUI

/// --try-office card | release | newrelease | documents: the windows of a card and a release over
/// the Office, drawn from the copy in AIKO_TRY_OFFICE, the twin of --snapshot-office-card and
/// --snapshot-office-release on Windows. The window is 640 by 680, as there.
///
/// card: AIKO_TRY_CARD (385 by default); release: AIKO_TRY_RELEASE (44); newrelease: AIKO_TRY_DECK
/// gives its deck, none to choose it. AIKO_TRY_ASK=1 asks the question before a delete. documents is
/// the run with the mouse: it presses the actions of the bars, changes the copy as an agent would,
/// and writes what it saw.
@MainActor
enum OfficeDocumentCheck {
    static func show(_ host: TerminalHost, _ what: String, _ variables: [String: String]) async {
        host.openOffice()
        guard let scene = host.office else { return }
        let document: OfficeDocument
        switch what {
        case "card": document = .card(Int(variables["AIKO_TRY_CARD"] ?? "") ?? 385)
        case "release": document = .release(Int(variables["AIKO_TRY_RELEASE"] ?? "") ?? 44)
        default: document = .newRelease
        }

        if document == .newRelease {
            let deck = variables["AIKO_TRY_DECK"] ?? ""
            OfficeWindow.newRelease(deck: deck.isEmpty ? nil : deck, scene: scene, owner: host.window)
        } else {
            OfficeWindow.open(document, scene: scene, owner: host.window)
        }
        try? await Task.sleep(for: .milliseconds(600))
        guard let window = OfficeWindow.shown(document, of: scene) else {
            Log.write("self test: office FAIL no window for \(document)")
            return
        }
        if variables["AIKO_TRY_ASK"] == "1" {
            if case .card = document { press(window, action: 4, of: 5) } else { press(window, action: 3, of: 4) }
        }
        if document == .newRelease {
            // The name field has the keyboard from the start: its caret is Ink, not the blue of
            // the system.
            let caret = (window.firstResponder as? NSTextView)?.insertionPointColor.usingColorSpace(.sRGB)
            check("the caret of a field is Ink", caret != nil && caret == Theme.nsInk.usingColorSpace(.sRGB))
        }
        let box = Screens.box(window.frame)
        Log.write("self test: office document at \(box.x),\(box.y) size \(box.width)x\(box.height)")
    }

    // ---- the run with the mouse ----

    static func run(_ host: TerminalHost, folder: String) async {
        host.openOffice()
        guard let scene = host.office else { return }
        await card(host, scene, folder)
        await release(host, scene, folder)
        await newRelease(host, scene)
        host.closeOffice()
        check("the windows go when the Office closes", !NSApp.windows.contains { $0 is OfficeWindow && $0.isVisible })
    }

    private static func card(_ host: TerminalHost, _ scene: OfficeScene, _ folder: String) async {
        let store = scene.store
        guard let card = store.office.cards.first(where: { $0.status != .done && Checklist.open($0.description) > 0 }) else {
            check("the copy has an open card with an open checklist", false)
            return
        }
        let number = card.number
        scene.openCard(number)
        try? await Task.sleep(for: .milliseconds(600))
        guard let window = OfficeWindow.shown(.card(number), of: scene) else {
            check("a card opens in its window", false)
            return
        }
        check("the title of the window is the title of the card", window.title == card.title)

        await click(window, action: 0, of: 5)
        check("done is blocked while the checklist is open (D-480)", store.office.findCard(number)?.status == card.status)

        await click(window, action: 1, of: 5)
        check("the focus action puts the card into Today", store.office.findCard(number)?.focus?.list == .today)
        await click(window, action: 1, of: 5)
        check("pressed again, it takes the card out of focus", store.office.findCard(number)?.focus == nil)

        await asAgent(folder, store) { office in
            Checklist.items(office.findCard(number)?.description ?? "").reduce(OfficeResult(office)) { result, item in
                OfficeCards.setChecklistItem(result.office, number, item.index, true)
            }
        }
        check("the window follows an agent: the checklist is closed", Checklist.open(store.office.findCard(number)?.description ?? "x") == 0)
        await click(window, action: 0, of: 5)
        check("with the checklist closed, done is done", store.office.findCard(number)?.status == .done)
        await click(window, action: 0, of: 5)
        check("pressed again, done goes back to To do", store.office.findCard(number)?.status == .todo)

        // Done chosen in the status list while an item is open: the page says why not.
        window.page.change(store) { OfficeCards.addChecklistItem($0, number, "One more") }
        window.page.change(store) { OfficeCards.place($0, number, .done, OfficeStore.now, actor: .owner) }
        check("a refused done is said under the chips", window.page.said == Strings.format(Strings.officeDoneRefused, 1))

        await click(window, action: 4, of: 5)
        check("delete asks first", window.page.question != nil)
        window.cancelOperation(nil)
        check("Esc closes the question, not the window", window.page.question == nil && window.isVisible)

        await asAgent(folder, store) { OfficeCards.edit($0, number, title: "Renamed by an agent") }
        check("the title of the window follows the card", window.title == "Renamed by an agent")

        await click(window, action: 3, of: 5)
        check("archive takes the card out and closes its window",
              store.office.findCard(number) == nil && store.book.archive.cards.contains { $0.number == number } && !window.isVisible)

        // A card that an agent deletes closes its window.
        guard let other = store.office.cards.first(where: { $0.status != .done }) else { return }
        scene.openCard(other.number)
        try? await Task.sleep(for: .milliseconds(600))
        let second = OfficeWindow.shown(.card(other.number), of: scene)
        await asAgent(folder, store) { OfficeCards.delete($0, other.number, .owner) }
        check("a card deleted by an agent closes its window", second.map { !$0.isVisible } ?? false)
    }

    private static func release(_ host: TerminalHost, _ scene: OfficeScene, _ folder: String) async {
        let store = scene.store
        guard let release = store.office.releases.first(where: { !$0.shipped && $0.criteria.contains { !$0.done } }) else {
            check("the copy has a release with an open criterion", false)
            return
        }
        let number = release.number
        scene.openRelease(number)
        try? await Task.sleep(for: .milliseconds(600))
        guard let window = OfficeWindow.shown(.release(number), of: scene) else {
            check("a release opens in its window", false)
            return
        }
        check("the title of the window is the name of the release", window.title == release.name)

        await click(window, action: 0, of: 4)
        check("ship is blocked while a criterion is open (D-515)", store.office.findRelease(number)?.shipped == false)

        await click(window, action: 1, of: 4)
        let open = store.office.cards.filter { $0.release == number && $0.status != .done }
        check("the focus action puts the open cards of the release into Today",
              !open.isEmpty && open.allSatisfy { $0.focus?.list == .today })

        // Delete keeps the cards in the deck, without a release.
        let cards = store.office.cards.filter { $0.release == number }.map(\.number)
        await click(window, action: 3, of: 4)
        check("delete of a release asks first", window.page.question != nil)
        window.page.question?.answered()
        try? await Task.sleep(for: .milliseconds(400))
        check("a deleted release closes its window and keeps its cards (D-515)",
              store.office.findRelease(number) == nil && !window.isVisible
                  && cards.allSatisfy { card in store.office.findCard(card).map { $0.release == nil } ?? false })

        // Another release with every criterion ticked by an agent ships.
        guard let next = store.office.releases.first(where: { !$0.shipped && !$0.criteria.isEmpty }) else { return }
        scene.openRelease(next.number)
        try? await Task.sleep(for: .milliseconds(600))
        guard let shipping = OfficeWindow.shown(.release(next.number), of: scene) else { return }
        await asAgent(folder, store) { office in
            next.criteria.reduce(OfficeResult(office)) { result, criterion in
                OfficeReleases.tick(result.office, next.number, criterion.id, true, .owner)
            }
        }
        await click(shipping, action: 0, of: 4)
        check("with every criterion ticked, ship ships", store.office.findRelease(next.number)?.shipped == true)
        shipping.cancelOperation(nil)
    }

    private static func newRelease(_ host: TerminalHost, _ scene: OfficeScene) async {
        let store = scene.store
        OfficeWindow.newRelease(deck: nil, scene: scene, owner: host.window)
        try? await Task.sleep(for: .milliseconds(600))
        guard let window = OfficeWindow.shown(.newRelease, of: scene), let draft = window.draft else {
            check("the window of a new release opens", false)
            return
        }

        draft.name = "Checked: New Release"
        draft.criteria = ["One", "Two"]
        window.createRelease()
        check("Create without a deck is refused and said", window.isVisible && window.page.said == Strings.officeReleaseNoDeck)

        let releases = store.office.releases.count
        draft.deck = store.office.decks.first?.code
        window.createRelease()
        try? await Task.sleep(for: .milliseconds(600))
        let made = store.office.releases.last
        check("Create makes the release in later with its criteria",
              store.office.releases.count == releases + 1 && made?.name == "Checked: New Release" && made?.month == nil
                  && made?.criteria.map(\.text) == ["One", "Two"])
        check("and opens its own window in place of this one",
              !window.isVisible && made.flatMap { OfficeWindow.shown(.release($0.number), of: scene) }?.isVisible == true)
    }

    // ---- the parts of the run ----

    /// A change written into the folder, as an agent in a session would; it waits until the window
    /// has heard it.
    private static func asAgent(_ folder: String, _ store: OfficeStore, _ change: @escaping (OfficeData) -> OfficeResult) async {
        let before = store.book
        _ = try? OfficeDisk.change(folder, OfficeStore.today) { book, _ in
            let changed = change(book.office)
            return (OfficeBook(changed.office, book.archive), changed)
        }
        let end = Date().addingTimeInterval(3)
        while store.book == before && Date() < end {
            try? await Task.sleep(for: .milliseconds(150))
        }
        try? await Task.sleep(for: .milliseconds(300))
    }

    /// Presses an action of the bar, counted from the first of all: done or ship is 0. The actions
    /// stand ActionBar wide at the right, before the line (9) and the cross.
    private static func click(_ window: OfficeWindow, action: Int, of all: Int) async {
        press(window, action: action, of: all)
        try? await Task.sleep(for: .milliseconds(500))
    }

    private static func press(_ window: OfficeWindow, action: Int, of all: Int) {
        guard let content = window.contentView else { return }
        let side = Theme.actionBar
        let x = content.bounds.width - side - 9 - CGFloat(all - action) * side + side / 2
        let point = NSPoint(x: x, y: content.bounds.height - DocumentBar<EmptyView>.height / 2)
        for type in [NSEvent.EventType.leftMouseDown, .leftMouseUp] {
            if let event = NSEvent.mouseEvent(
                with: type, location: point, modifierFlags: [], timestamp: ProcessInfo.processInfo.systemUptime,
                windowNumber: window.windowNumber, context: nil, eventNumber: 0, clickCount: 1, pressure: 1) {
                window.sendEvent(event)
            }
        }
    }

    private static func check(_ what: String, _ ok: Bool) {
        Log.write("self test: office \(ok ? "ok" : "FAIL") \(what)")
    }
}
