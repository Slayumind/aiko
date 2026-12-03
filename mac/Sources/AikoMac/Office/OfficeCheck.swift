import AikoKit
import AppKit
import SwiftUI

/// --try-office [what]: the Office in the terminal window, drawn from a copy of an Office folder,
/// the twin of --snapshot-office on Windows. AIKO_TRY_OFFICE names the folder and is required: the
/// check never opens the Office of a real environment. No session starts and terminal.json is not
/// written. The window is 1100 by 700 under its bar at a zoom of 100 %, as the Windows picture.
///
/// What: decks, newdeck, deck (AIKO_TRY_DECK, AIKO_TRY_EDIT=1 opens the pencil's panel,
/// AIKO_TRY_DRAG=<card>,<dx>,<dy> holds a card in the air), parts (the shared parts of the document
/// windows), card, release, newrelease and documents (OfficeDocumentCheck), the screens of
/// OfficeScreensCheck (focus, roadmap, archive, timing, line), or nothing for the run with the
/// mouse, which changes the copy and writes what it saw.
/// AIKO_TRY_SECONDS holds a picture on screen.
@MainActor
enum OfficeCheck {
    static func run(_ host: TerminalHost, _ what: String?) {
        let variables = ProcessInfo.processInfo.environment
        guard let folder = variables["AIKO_TRY_OFFICE"], !folder.isEmpty else {
            Log.write("self test: office FAIL AIKO_TRY_OFFICE names no Office folder")
            NSApp.terminate(nil)
            return
        }

        host.changingNothing = true
        host.officeFolderForCheck = folder
        host.sessions = TerminalSessions.fromJson(nil)
        host.model = TerminalWindowModel.opened(host.sessions, Store.environments().environments.map(\.name))
        host.zoomForCheck = 1
        host.show()
        host.applyZoom()
        host.window?.setContentSize(NSSize(width: 1100, height: 700 + TitleBarView.height))

        OfficeScreensCheck.prepare(variables)
        let deck = variables["AIKO_TRY_DECK"] ?? "AIKO"
        let seconds = Double(variables["AIKO_TRY_SECONDS"] ?? "") ?? 6
        Task { @MainActor in
            switch what {
            case "decks":
                host.openOffice()
            case "newdeck":
                host.openOffice()
                decks(host)?.openPanel()
            case "deck":
                host.openOffice(at: OfficePlace(.deck, deck: deck))
                await showDeck(host, variables)
            case "parts":
                host.openOffice()
                PartsWindow.show(over: host.window)
            case let screen? where OfficeScreensCheck.shown.contains(screen):
                await OfficeScreensCheck.show(host, screen, variables)
            case "card", "release", "newrelease":
                await OfficeDocumentCheck.show(host, what ?? "", variables)
            case "documents":
                await OfficeDocumentCheck.run(host, folder: folder)
                NSApp.terminate(nil)
                return
            default:
                await withTheMouse(host, deck: deck, folder: folder)
                NSApp.terminate(nil)
                return
            }
            Log.write("self test: office shows \(host.office.map { "\($0.place)" } ?? "nothing"), language \(Strings.language)")
            if let window = host.window {
                let box = Screens.box(window.frame)
                Log.write("self test: office window at \(box.x),\(box.y) size \(box.width)x\(box.height)")
            }
            try? await Task.sleep(for: .seconds(seconds))
            host.closeOffice()
            NSApp.terminate(nil)
        }
    }

    private static func decks(_ host: TerminalHost) -> OfficeDecksModel? {
        if case .decks(let model) = host.office?.screen { return model }
        return nil
    }

    private static func deckModel(_ host: TerminalHost) -> OfficeDeckModel? {
        if case .deck(let model) = host.office?.screen { return model }
        return nil
    }

    private static func showDeck(_ host: TerminalHost, _ variables: [String: String]) async {
        try? await Task.sleep(for: .seconds(1))
        guard let model = deckModel(host) else { return }
        if variables["AIKO_TRY_EDIT"] == "1" {
            model.openPanel()
        }
        if let held = variables["AIKO_TRY_DRAG"]?.split(separator: ",").compactMap({ Double($0) }), held.count == 3,
           let store = model.store {
            let holding = model.holdForCheck(Int(held[0]), by: CGSize(width: held[1], height: held[2]), office: store.office)
            Log.write("self test: office holds card \(Int(held[0])): \(holding)")
        }
    }

    // ---- the run with the mouse ----

    private static func withTheMouse(_ host: TerminalHost, deck: String, folder: String) async {
        host.openOffice()
        check("the Office opens on the deck list", host.state.office == .decks && host.office?.place == OfficePlace(.decks))

        host.office?.go(OfficePlace(.deck, deck: deck))
        try? await Task.sleep(for: .seconds(1))
        guard let model = deckModel(host), let store = model.store,
              let card = OfficeBoard.rows(store.office, deck, .backlog, OfficeStore.today).compactMap(\.card).dropFirst().first
        else {
            check("the deck \(deck) has a second card in its backlog", false)
            return
        }

        // Lifted a little up over its own column: no change, and no crash (the Windows bug). A move
        // down passes the card under it at once, which has closed up into its place, as on Windows.
        let order = OfficeCards.column(store.office, card.deck, .backlog).map(\.number)
        await drag(host, model, card.number, by: CGSize(width: 0, height: -10))
        check("a card let go where it stood stays in its place",
              OfficeCards.column(store.office, card.deck, .backlog).map(\.number) == order && model.drag == nil)

        let column = model.places.columns[.backlog]?.width ?? 0
        await drag(host, model, card.number, by: CGSize(width: column, height: 20))
        check("a card dragged to the next column lands there",
              store.office.findCard(card.number)?.status == .todo && model.note == nil)

        await click(host, model, card.number)
        check("a click on a card opens its window, and only a click",
              NSApp.windows.filter { $0 is OfficeWindow && $0.isVisible }.count == 1)
        NSApp.windows.first { $0 is OfficeWindow }?.cancelOperation(nil)
        try? await Task.sleep(for: .milliseconds(300))
        check("Esc closes the card window", !NSApp.windows.contains { $0 is OfficeWindow && $0.isVisible })
        host.window?.makeKeyAndOrderFront(nil)

        model.openPanel()
        _ = press(host, escape: true)
        check("Esc closes the deck panel first", model.panel == nil && host.office?.place.page == .deck)
        _ = press(host, escape: true)
        check("Esc goes back to the deck list", host.office?.place == OfficePlace(.decks))
        _ = press(host, escape: true)
        check("Esc on the first screen goes back to the sessions", host.office == nil && host.state.office == nil)

        host.openOffice()
        host.pickEnvironment(host.model.environment)
        check("the tab of an environment goes back to the sessions (D-514)", host.office == nil)

        host.openOffice()
        let before = host.office?.store.office.cards.count ?? 0
        _ = try? OfficeDisk.change(folder, OfficeStore.today) { book, _ in
            let added = OfficeCards.add(book.office, deck, "Written by an agent", OfficeStore.now, .owner)
            return (OfficeBook(added.office, book.archive), added)
        }
        let heard = await until(3) { (host.office?.store.office.cards.count ?? 0) == before + 1 }
        check("a change written into the folder shows at once", heard)
        await OfficeScreensCheck.withTheMouse(host, folder: folder)
        host.closeOffice()
    }

    /// Presses the card in its middle with the mouse, moves it in steps and lets go.
    private static func drag(_ host: TerminalHost, _ model: OfficeDeckModel, _ number: Int, by: CGSize) async {
        guard let start = point(host, model, number) else { return }
        send(host, .leftMouseDown, start)
        for step in 1...12 {
            try? await Task.sleep(for: .milliseconds(30))
            let part = CGFloat(step) / 12
            send(host, .leftMouseDragged, NSPoint(x: start.x + by.width * part, y: start.y - by.height * part))
        }
        try? await Task.sleep(for: .milliseconds(60))
        send(host, .leftMouseUp, NSPoint(x: start.x + by.width, y: start.y - by.height))
        try? await Task.sleep(for: .milliseconds(800))
    }

    private static func click(_ host: TerminalHost, _ model: OfficeDeckModel, _ number: Int) async {
        guard let at = point(host, model, number) else { return }
        send(host, .leftMouseDown, at)
        send(host, .leftMouseUp, at)
        try? await Task.sleep(for: .milliseconds(600))
    }

    /// The middle of a card in the window, which counts from the bottom.
    private static func point(_ host: TerminalHost, _ model: OfficeDeckModel, _ number: Int) -> NSPoint? {
        guard let height = host.window?.contentView?.bounds.height, let store = model.store else { return nil }
        let rows = model.columns(store.office)
        for (status, column) in rows {
            guard let row = column.first(where: { $0.card?.number == number }),
                  let frame = model.places.rows[status]?[row.id] else { continue }
            return NSPoint(x: model.places.origin.x + frame.midX, y: height - model.places.origin.y - frame.midY)
        }
        return nil
    }

    private static func send(_ host: TerminalHost, _ type: NSEvent.EventType, _ point: NSPoint) {
        guard let window = host.window, let event = NSEvent.mouseEvent(
            with: type, location: point, modifierFlags: [], timestamp: ProcessInfo.processInfo.systemUptime,
            windowNumber: window.windowNumber, context: nil, eventNumber: 0, clickCount: 1, pressure: 1) else { return }
        window.sendEvent(event)
    }

    private static func press(_ host: TerminalHost, escape: Bool) -> Bool {
        guard let event = NSEvent.keyEvent(
            with: .keyDown, location: .zero, modifierFlags: [], timestamp: 0, windowNumber: host.window?.windowNumber ?? 0,
            context: nil, characters: "\u{1b}", charactersIgnoringModifiers: "\u{1b}", isARepeat: false, keyCode: 53)
        else { return false }
        return host.officeKey(event)
    }

    private static func check(_ what: String, _ ok: Bool) {
        Log.write("self test: office \(ok ? "ok" : "FAIL") \(what)")
    }

    private static func until(_ seconds: Double, _ done: @MainActor () -> Bool) async -> Bool {
        let end = Date().addingTimeInterval(seconds)
        while Date() < end {
            if done() { return true }
            try? await Task.sleep(for: .milliseconds(150))
        }
        return done()
    }
}

/// A window with the shared parts of the document windows, for a picture: chips with the list of
/// one open, ticked lines, the field of a new line, a bare field and the question before a delete.
@MainActor
private enum PartsWindow {
    static func show(over owner: NSWindow?) {
        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 640, height: 520),
            styleMask: [.titled, .closable, .fullSizeContentView], backing: .buffered, defer: false)
        window.isReleasedWhenClosed = false
        window.titlebarAppearsTransparent = true
        window.backgroundColor = Theme.nsBackground
        window.contentView = NSHostingView(rootView: PartsPage())
        if let owner {
            window.setFrameOrigin(NSPoint(x: owner.frame.midX - 320, y: owner.frame.midY - 260))
        }
        window.makeKeyAndOrderFront(nil)
    }
}

private struct PartsPage: View {
    @StateObject private var float = OfficeFloat()
    @State private var asking = true

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            BareField(saved: "Move the Office to the Mac", size: Theme.textTitle, weight: .medium) { _ in }
            HStack(spacing: 8) {
                PropertyChip(key: Strings.officeChipStatus, value: Strings.officeStatusBacklog, choices: { choices })
                PropertyChip(key: Strings.officeChipType, value: Strings.officeTypeTask)
                PropertyChip(key: Strings.officeChipRelease, value: Strings.officeChipNoRelease, quiet: true, icon: "flag")
            }
            TickRow(done: true, text: "Store and scene", removeTip: Strings.officeChecklistDelete, tick: {}, remove: {})
            TickRow(done: false, text: "Card window", removeTip: Strings.officeChecklistDelete, tick: {}, remove: {})
            NewTickRow(hint: Strings.officeChecklistNew) { _ in }
            Spacer()
        }
        .padding(EdgeInsets(top: 40, leading: 20, bottom: 20, trailing: 20))
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
        .background(Theme.background)
        .officeQuestion(asking ? OfficeQuestion(
            title: Strings.officeCardDeleteTitle, body: Strings.officeCardDeleteBody, yes: Strings.officeDelete,
            answered: { asking = false }) : nil) { asking = false }
        .officeFloatLayer(float)
        .onAppear {
            float.show(under: CGRect(x: 20, y: 78, width: 120, height: 18), choices)
        }
    }

    private var choices: [OfficeChoice] {
        [
            OfficeChoice(text: Strings.officeStatusBacklog, chosen: true) {},
            OfficeChoice(text: Strings.officeStatusTodo, chosen: false) {},
            OfficeChoice(text: Strings.officeMenuOpen, chosen: nil) {},
        ]
    }
}
