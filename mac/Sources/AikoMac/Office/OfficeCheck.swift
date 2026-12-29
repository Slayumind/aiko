import AikoKit
import AppKit
import SwiftUI

/// --try-office [what]: the Office in the window. With nothing named, a run with the keys and the mouse
/// over a made-up Office of two environments in a temporary folder, which writes what it saw. With a
/// screen named, a picture: plan, month, column, card, release, whole, deck, months, adding, week,
/// quarter, day, spend, search, archive, newdeck, light, work. AIKO_TRY_OFFICE names copies of Office
/// folders to draw from instead of the made-up one, split by commas; AIKO_TRY_DECK a deck of them. The
/// check never opens the Office of a real environment, starts no session and writes no terminal.json.
/// AIKO_TRY_SECONDS holds a picture on screen.
@MainActor
enum OfficeCheck {
    static func run(_ host: TerminalHost, _ what: String?) {
        let variables = ProcessInfo.processInfo.environment
        let copies = (variables["AIKO_TRY_OFFICE"] ?? "").split(separator: ",").map(String.init)
        let folders = copies.isEmpty ? OfficeCheckData.make() : copies
        host.changingNothing = true
        host.officeFoldersForCheck = folders
        host.sessions = TerminalSessions.fromJson(nil)
        host.model = TerminalWindowModel.opened(host.sessions, Store.environments().environments.map(\.name))
        host.zoomForCheck = 1
        host.show()
        host.applyZoom()
        host.window?.setContentSize(NSSize(width: 1180, height: 760))

        Task { @MainActor in
            if let what {
                await show(host, what, deck: variables["AIKO_TRY_DECK"] ?? OfficeCheckData.deck)
                try? await Task.sleep(for: .seconds(Double(variables["AIKO_TRY_SECONDS"] ?? "") ?? 6))
            } else {
                await walk(host)
            }
            host.closeOffice()
            if copies.isEmpty { folders.forEach { try? FileManager.default.removeItem(atPath: $0) } }
            NSApp.terminate(nil)
        }
    }

    // ---- the pictures ----

    static func show(_ host: TerminalHost, _ what: String, deck: String) async {
        host.openOffice(at: OfficePlace(.plan))
        guard let office = host.office else {
            Log.write("self test: office FAIL no Office")
            return
        }
        let store = office.stores.first { $0.office.findDeck(deck) != nil } ?? office.stores[0]
        let environment = store.environment
        let release = OfficeReleases.roadmap(store.office, deck, OfficeStore.today).first?.number
        let card = store.office.cards.first { $0.deck == deck && $0.when == .today && !$0.done }?.number
        switch what {
        case "month": plan(office)?.rescale(.month)
        case "column": plan(office)?.select(.ofColumn(0))
        case "card": if let card { office.openCard(store, card) }
        case "release": if let release { office.go(OfficePlace(.deck, deck: deck, release: release, environment: environment)) }
        case "whole": if let release { office.openWhole(store, release) }
        case "decision":
            if let card { office.openCard(store, card) }
            office.screen.page?.openLink(store.office.findDeck(deck), CardLink(.decision, "D-12", title: "D-12"))
        case "deck": office.go(OfficePlace(.deck, deck: deck, environment: environment))
        case "months":
            office.go(OfficePlace(.deck, deck: deck, environment: environment))
            deckScreen(office)?.rescale(.month)
        case "adding":
            office.go(OfficePlace(.deck, deck: deck, environment: environment))
            deckScreen(office)?.startAdding()
        case "week", "quarter", "day", "spend":
            office.go(OfficePlace(.dashboard))
            if what == "quarter" { dash(office)?.rescale(.quarter) }
            if what == "day", let full = dash(office)?.board.columns.last(where: { $0.count > 0 }) { dash(office)?.select(.ofColumn(full.index)) }
            if what == "spend" { dash(office)?.showSpendForCheck(OfficeCheckData.spend(office)) }
        case "search", "archive":
            office.go(OfficePlace(.search))
            if what == "search" { type("ca", host) } else if let search = search(office) {
                search.select(search.found.groups.first { $0.group == .archive }?.items.first?.key)
                search.ask()
            }
        case "newdeck": office.newDeck(store)
        case "light": office.lit = DeckId(environment, deck)
        case "work":
            host.closeOffice()
            let session = host.startForCheck(in: NSTemporaryDirectory(), kind: .agent)
            if let session, let card { store.change { OfficeSessions.linkToCard($0, session, card, OfficeStore.now) } }
            try? await Task.sleep(for: .seconds(1))
            host.officeWatch?.reload()
            host.showOfficeLine()
            host.toggleWork()
        default: break
        }
        Log.write("self test: office shows \(what), language \(Strings.language)")
    }

    private static func plan(_ office: OfficeScene) -> PlanScreen? { office.screen as? PlanScreen }
    private static func deckScreen(_ office: OfficeScene) -> DeckScreen? { office.screen as? DeckScreen }
    private static func dash(_ office: OfficeScene) -> DashScreen? { office.screen as? DashScreen }
    private static func search(_ office: OfficeScene) -> SearchScreen? { office.screen as? SearchScreen }

    // ---- the run ----

    private static func walk(_ host: TerminalHost) async {
        host.openOffice(at: OfficePlace(.plan))
        guard let office = host.office, let home = office.stores.first else {
            check("the Office opens", false)
            return
        }
        await beat()
        await planByKeys(host, office, home)
        await planByMouse(host, office, home)
        await deckByKeys(host, office, home)
        await cardByKeys(host, office, home)
        await linksByMouse(host, office, home)
        await releaseByKeys(host, office, home)
        await searchByKeys(host, office, home)
        await lenses(host, office)
    }

    private static func planByKeys(_ host: TerminalHost, _ office: OfficeScene, _ home: OfficeStore) async {
        guard let plan = plan(office) else { return check("the Plan is the first screen", false) }
        check("the Plan is the first screen, its lens is lit", host.state.lens == .plan && plan.scale == .day)
        check("cards of both environments stand on it", Set(plan.board.rows.map(\.key.environment)).count == office.stores.count)
        check("the keys line ends with the pair of the column", host.state.keys.last?.pair.key == InputMap.key(.togglePanel))
        press("↓", host)
        guard let first = plan.selected else { return check("↓ selects the first card", false) }
        check("↓ selects the first card, its page comes in the panel", (plan.page as? CardPage)?.number == first.number)
        let before = first.store.office.findCard(first.number)?.when
        press("Shift+→", host)
        check("Shift+→ moves it one step", before == .today && first.store.office.findCard(first.number)?.when == .tomorrow)
        press("Shift+←", host)
        check("Shift+← brings it back", first.store.office.findCard(first.number)?.when == .today)
        press("Esc", host)
        await beat()
        check("Esc clears the selection and takes the panel away", plan.pick == nil && plan.page == nil)
        press("Tab", host)
        check("Tab turns to the months", plan.scale == .month && !plan.board.rows.isEmpty)
        press("R", host)
        await beat()
        check("R opens a new release in the panel", (plan.page as? ReleasePage)?.number == nil && plan.page != nil)
        press("Esc", host)
        await beat()
        check("Esc takes it away", plan.page == nil)
        press("Tab", host)
    }

    /// A row dragged by the mouse from today into tomorrow.
    private static func planByMouse(_ host: TerminalHost, _ office: OfficeScene, _ home: OfficeStore) async {
        await beat()
        guard let plan = plan(office), let row = plan.board.columns[0].rows.first(where: { !$0.done }),
              let id = plan.board.rows.firstIndex(where: { $0.key == row.key }),
              let from = plan.drag.middle(of: id, lines: plan.lines), let to = plan.drag.columns[1], let room = host.window?.contentView else {
            return check("a row of today stands where the mouse can take it", false)
        }
        // The space of the drag counts from the top of the window, the mouse from its bottom.
        let start = NSPoint(x: plan.drag.origin.x + from.x, y: room.bounds.height - plan.drag.origin.y - from.y)
        await drag(host, from: start, by: CGSize(width: to.midX - from.x, height: 12))
        check("a row dragged into tomorrow takes that day",
              office.storeOf(row.key.environment).office.findCard(row.key.number)?.when == .tomorrow)
        await click(host, at: start)
        check("a press that does not move selects a row", plan.pick != nil)
        await click(host, at: NSPoint(x: start.x + to.midX - from.x, y: 60))
        check("a click on empty space clears the selection", plan.pick == nil)
    }

    private static func deckByKeys(_ host: TerminalHost, _ office: OfficeScene, _ home: OfficeStore) async {
        office.go(OfficePlace(.deck, deck: OfficeCheckData.deck, environment: home.environment))
        guard let deck = deckScreen(office) else { return check("a deck opens", false) }
        check("a deck has five columns and no lens is lit", deck.board?.columns.count == 5 && host.state.lens == nil)
        // In the narrowest window Later stands past the edge.
        let wide = host.window?.contentView?.bounds.size ?? .zero
        host.window?.setContentSize(NSSize(width: 480, height: wide.height))
        host.followWidth()
        await beat()
        press("N", host)
        await beat()
        await beat()
        let field = host.window?.firstResponder as? NSText
        check("N opens the field of a new card, and it has the keys", deck.adding && field != nil)
        check("the field is in sight in a narrow window", field.map { $0.visibleRect.width > 0 && $0.visibleRect.width >= $0.bounds.width - 1 } ?? false)
        host.window?.setContentSize(wide)
        host.followWidth()
        deck.add("A card of the check")
        await beat()
        check("the card is made in Later", home.office.cards.last.map { $0.title == "A card of the check" && $0.when == .later } ?? false)
        deck.stopAdding()
        host.window?.makeFirstResponder(host.officeCover)
        press("Tab", host)
        check("Tab turns the deck to its months", deck.scale == .month && deck.months.count == 4)
        press("Tab", host)
        press("E", host)
        check("E opens the panel of the deck", office.deckPanel?.editing?.code == OfficeCheckData.deck)
        office.closeDeckPanel()
        press("Esc", host)
        check("Esc goes back a screen", office.place.page == .plan)
    }

    private static func cardByKeys(_ host: TerminalHost, _ office: OfficeScene, _ home: OfficeStore) async {
        guard let card = home.office.cards.first(where: { Checklist.open($0.description) > 0 }) else {
            return check("a card has a checklist", false)
        }
        office.openCard(home, card.number)
        guard let page = office.screen.page as? CardPage else { return check("a card opens on its deck", false) }
        check("a card opens on its deck, selected", office.place.page == .deck && page.number == card.number)
        press("D", host)
        check("D is closed while the checklist is open", home.office.findCard(card.number)?.done == false)
        Checklist.items(card.description).filter { !$0.done }.forEach(page.tick)
        press("D", host)
        check("with every item ticked D marks it done", home.office.findCard(card.number)?.done == true)
        await beat()
        press("Del", host)
        check("Del asks with the red strip", page.strip != nil)
        press("Space", host)
        release("Space", host)
        await beat()
        check("a short press of Space deletes nothing", home.office.findCard(card.number) != nil && page.strip != nil)
        press("Esc", host)
        check("Esc takes the strip away", page.strip == nil)
        press("Esc", host)
        await beat()
        press("Esc", host)
    }

    /// The names in the words of a card open what they name in the same panel, and Esc brings the card
    /// back (D-644).
    private static func linksByMouse(_ host: TerminalHost, _ office: OfficeScene, _ home: OfficeStore) async {
        let cards = home.office.cards.filter { $0.deck == OfficeCheckData.deck && !$0.done }
        guard cards.count > 1 else { return check("a deck has two open cards", false) }
        let (card, other) = (cards[0], cards[1])
        let line = "Long words that go before the name, so it stands on a line of its own: \(OfficeRefs.of(other)) and more"
        home.change { OfficeCards.edit($0, card.number, description: "- [ ] " + line) }
        LinkedText.shownForCheck = [:]
        defer { LinkedText.shownForCheck = nil }
        office.openCard(home, card.number)
        await beat()
        let pieces = CardLinks.split(line, home.office, card: card.number, .none)
        guard let frame = LinkedText.shownForCheck?[line], let room = host.window?.contentView else {
            return check("the words of the checklist stand in the panel", false)
        }
        let places = LinkPlaces()
        guard let name = places.middle(of: 1, pieces, width: frame.width) else { return check("a name has its place", false) }
        check("the words wrap as they are measured", abs(places.height - frame.height) < 1.5)
        let point = { (at: CGPoint) in NSPoint(x: frame.minX + at.x, y: room.bounds.height - frame.minY - at.y) }
        await click(host, at: point(name))
        check("a click on a name opens its card in the panel", (office.screen.page as? CardPage)?.number == other.number)
        check("and ticks nothing", home.office.findCard(card.number).map { Checklist.open($0.description) } == 1)
        check("the card says who names it", CardLinks.mentions(home.office, other.number).contains { $0.number == card.number })
        press("Esc", host)
        await beat()
        check("Esc brings the first card back", (office.screen.page as? CardPage)?.number == card.number)
        await click(host, at: point(CGPoint(x: 8, y: 8)))
        check("a click beside the name ticks the line", home.office.findCard(card.number).map { Checklist.open($0.description) } == 0)
        press("Esc", host)
        await beat()
        press("Esc", host)
    }

    private static func releaseByKeys(_ host: TerminalHost, _ office: OfficeScene, _ home: OfficeStore) async {
        guard let ready = home.office.releases.first(where: { !$0.shipped && !$0.criteria.isEmpty }) else {
            return check("a release has criteria", false)
        }
        office.openWhole(home, ready.number)
        check("a release opens whole", office.place.page == .release)
        press("Space", host)
        try? await Task.sleep(for: .seconds(0.8))
        release("Space", host)
        check("held Space ships nothing while a criterion is open", home.office.findRelease(ready.number)?.shipped == false)
        ready.criteria.filter { !$0.done }.forEach { criterion in
            home.change { OfficeReleases.tick($0, ready.number, criterion.id, true, .owner) }
        }
        await beat()
        press("Space", host)
        try? await Task.sleep(for: .seconds(0.8))
        release("Space", host)
        check("with every criterion ticked held Space ships it", home.office.findRelease(ready.number)?.shipped == true)
        press("Esc", host)
        check("Esc goes back", office.place.page != .release)
    }

    private static func searchByKeys(_ host: TerminalHost, _ office: OfficeScene, _ home: OfficeStore) async {
        host.openSearch()
        guard let search = search(office) else { return check("the search opens", false) }
        check("the search opens and its button is lit", host.state.searching)
        type("card", host)
        check("letters go into the query", search.query == "card" && search.found.count > 0)
        press("Del", host)
        check("Backspace edits it", search.query == "car")
        press("Esc", host)
        check("Esc empties the query", search.query.isEmpty)
        guard let archived = search.found.groups.first(where: { $0.group == .archive })?.items.first else {
            return check("the archive has a card", false)
        }
        search.select(archived.key)
        press("R", host)
        await beat()
        check("R returns a card of the archive", office.storeOf(archived.key.environment).office.findCard(archived.key.number) != nil && search.returned != nil)
        press("Esc", host)
        press("Esc", host)
        check("the last Esc goes back a screen", office.place.page != .search)
    }

    private static func lenses(_ host: TerminalHost, _ office: OfficeScene) async {
        office.go(OfficePlace(.dashboard))
        guard let dash = dash(office) else { return check("the dashboard opens", false) }
        check("the dashboard has the seven days of the week, its lens is lit", dash.board.columns.count == 7 && host.state.lens == .dashboard)
        press("Tab", host)
        check("Tab turns it to the months", dash.scale == .quarter && dash.board.columns.count == 3)
        dash.showSpendForCheck(OfficeCheckData.spend(office))
        check("Spend has its cuts", !dash.spendView.isEmpty && dash.weights?.isEmpty == false)
        press("Cmd+1", host)
        await beat()
        check("Cmd+1 goes to the agents", host.office == nil && host.state.scene == nil)
        press("Cmd+2", host)
        check("Cmd+2 comes back to the same screen", host.office?.place.page == .dashboard)
    }

    // ---- the keys and the mouse ----

    /// A key as the keyboard sends it, named as in the input map.
    private static func event(_ name: String, _ type: NSEvent.EventType, _ host: TerminalHost) -> NSEvent? {
        var parts = name.split(separator: "+").map(String.init)
        guard let window = host.window, let plain = parts.popLast(),
              let code = KeyNames.plain.filter({ $0.value == plain }).keys.min() else { return nil }
        var flags: NSEvent.ModifierFlags = []
        if parts.contains("Cmd") { flags.insert(.command) }
        if parts.contains("Shift") { flags.insert(.shift) }
        let letters = plain.count == 1 ? plain.lowercased() : ""
        return NSEvent.keyEvent(
            with: type, location: .zero, modifierFlags: flags, timestamp: ProcessInfo.processInfo.systemUptime,
            windowNumber: window.windowNumber, context: nil, characters: letters, charactersIgnoringModifiers: letters, isARepeat: false,
            keyCode: code)
    }

    static func press(_ name: String, _ host: TerminalHost) {
        guard let event = event(name, .keyDown, host) else { return }
        // A field that has the keys hears them itself, as from the keyboard.
        if !host.keyDown(event) { NSApp.postEvent(event, atStart: false) }
    }

    static func release(_ name: String, _ host: TerminalHost) {
        if let event = event(name, .keyUp, host) { _ = host.keyReleased(event) }
    }

    private static func type(_ text: String, _ host: TerminalHost) {
        text.uppercased().forEach { press(String($0), host) }
    }

    private static func mouse(_ host: TerminalHost, _ type: NSEvent.EventType, _ point: NSPoint) {
        guard let window = host.window, let event = NSEvent.mouseEvent(
            with: type, location: point, modifierFlags: [], timestamp: ProcessInfo.processInfo.systemUptime,
            windowNumber: window.windowNumber, context: nil, eventNumber: 0, clickCount: 1, pressure: 1) else { return }
        window.sendEvent(event)
    }

    private static func click(_ host: TerminalHost, at point: NSPoint) async {
        mouse(host, .leftMouseDown, point)
        try? await Task.sleep(for: .milliseconds(60))
        mouse(host, .leftMouseUp, point)
        await beat()
    }

    private static func drag(_ host: TerminalHost, from start: NSPoint, by: CGSize) async {
        mouse(host, .leftMouseDown, start)
        for step in 1...12 {
            try? await Task.sleep(for: .milliseconds(30))
            let part = CGFloat(step) / 12
            // The window counts from the bottom, so down is a smaller y.
            mouse(host, .leftMouseDragged, NSPoint(x: start.x + by.width * part, y: start.y - by.height * part))
        }
        try? await Task.sleep(for: .milliseconds(60))
        mouse(host, .leftMouseUp, NSPoint(x: start.x + by.width, y: start.y - by.height))
        try? await Task.sleep(for: .milliseconds(700))
    }

    private static func beat() async { try? await Task.sleep(for: .milliseconds(350)) }

    private static func check(_ what: String, _ ok: Bool) {
        Log.write("self test: office \(ok ? "ok" : "FAIL") \(what)")
    }
}

/// A made-up Office of two environments for the check and its pictures, with made-up names.
@MainActor
enum OfficeCheckData {
    static let deck = "GPA"

    /// Two Office folders in the temporary folder: decks, releases, cards on every place of the row,
    /// and an archived card.
    static func make() -> [String] {
        let folders = ["home", "work"].map { name in
            (NSTemporaryDirectory() as NSString).appendingPathComponent("aiko-try-office-\(name)-\(ProcessInfo.processInfo.processIdentifier)")
        }
        fill(OfficeStore(environment: "Personal", folder: folders[0]), [
            (deck, "Garden Planner App", "leaf", "green", .product), ("CGM", "Card Game", "dice", "violet", .product),
            ("HOM", "Home", "home", "sky", .area),
        ])
        fill(OfficeStore(environment: "Work", folder: folders[1]), [("KOD", "Kodiaks", "rocket", "coral", .product), ("OPS", "Team", "users", "lime", .area)])
        return folders
    }

    private static func fill(_ store: OfficeStore, _ decks: [(String, String, String, String, DeckKind)]) {
        try? FileManager.default.createDirectory(atPath: store.folder, withIntermediateDirectories: true)
        let now = OfficeStore.now
        for (code, name, icon, color, kind) in decks {
            var deck = OfficeDeck(code: code, name: name)
            deck.icon = icon
            deck.color = color
            deck.kind = kind
            if code == Self.deck { deck.folders = [project(in: store.folder)] }
            store.change { OfficeCards.addDeck($0, deck, .owner) }
            let release = store.change {
                OfficeReleases.add($0, code, name + " for spring", "A visitor plans the season alone and comes back for it.",
                                   ["The season is planned in one evening", "The plan works without a network", "A friend sees the plan by a link"], .owner)
            }.number
            let later = store.change { OfficeReleases.add($0, code, name + ", the next step", "", ["One thing more"], .owner) }.number
            if let release { store.change { OfficeReleases.plan($0, release, .thisMonth, OfficeStore.today, .owner) } }
            if let later { store.change { OfficeReleases.plan($0, later, .nextMonth, OfficeStore.today, .owner) } }
            let titles: [(String, Horizon, Int?)] = [
                ("Draw the card of a plant", .today, release), ("Choose the colours of the beds", .today, nil),
                ("Move the plan to a phone card by card", .tomorrow, release), ("Write the words of the first screen", .week, later),
                ("Ask three gardeners about the card", .later, nil), ("Count the seeds that are left", .later, later),
                ("Keep the plan between two visits", .done, release), ("Name the app", .done, nil),
            ]
            for (title, when, release) in titles {
                let number = store.change {
                    OfficeCards.add($0, code, title, now, .owner, description: "What it gives.\n- [x] The idea is clear\n- [ ] The card is drawn", release: release)
                }.number
                // The first card serves a criterion of its release, so its page names both.
                if let number, let release, title == titles[0].0, let first = store.office.findRelease(release)?.criteria.first {
                    store.change { OfficeCards.setRelease($0, number, release, .owner, criterion: first.id) }
                }
                if let number { store.change { OfficeCards.move($0, number, when == .done ? .today : when, now) } }
                if let number, when == .done {
                    store.change { OfficeCards.setChecklistItem($0, number, Checklist.items($0.findCard(number)?.description ?? "").last?.index ?? 0, true) }
                    store.change { OfficeCards.done($0, number, now) }
                }
            }
            if let old = store.change({ OfficeCards.add($0, code, "An old card of \(name)", now, .owner) }).number {
                store.change { OfficeCards.comment($0, old, "Not needed any more.", "agent", now) }
                store.changeBook { OfficeArchiving.archive($0, [old], now, .owner) }
            }
        }
        store.leave()
    }

    /// A project with a log of decisions, for the page of one. It goes away with the Office around it.
    private static func project(in office: String) -> String {
        let folder = (office as NSString).appendingPathComponent("project")
        try? FileManager.default.createDirectory(atPath: folder, withIntermediateDirectories: true)
        let log = """
        ## D-12 · 2026-11-18 · A bed keeps its colour all year

        The colour tells the bed, not the season: a visitor finds the same bed in March and in September.

        - The legend shows every colour once.
        - Two beds that touch never have one colour.

        **Replaces.** The colours by season.
        """
        try? log.write(toFile: (folder as NSString).appendingPathComponent("DECISIONS.md"), atomically: true, encoding: .utf8)
        return folder
    }

    private static func iso(_ day: DateOnly) -> String { String(format: "%04d-%02d-%02d", day.year, day.month, day.day) }

    /// Counters of a week of the decks of an Office.
    static func spend(_ office: OfficeScene) -> [SpendCount] {
        let today = OfficeStore.today
        return (0..<7).flatMap { back in
            office.stores.flatMap { store in
                store.office.decks.enumerated().map { at, deck in
                    SpendCount(
                        day: iso(today.addingDays(-back)), environment: store.environment, deck: deck.code, release: store.office.releases.first?.number,
                        skill: at == 0 ? "office" : nil, agent: at == 1 ? "explore" : nil, model: "claude-opus-5-5", input: Int64(20_000 * (at + 1)),
                        cacheWrite: 80_000, cacheRead: Int64(900_000 * (at + 1)), output: Int64(60_000 * (7 - back)))
                }
            }
        }
    }
}
