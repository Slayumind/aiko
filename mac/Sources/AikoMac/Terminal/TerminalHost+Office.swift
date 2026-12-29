import AikoKit
import AppKit
import SwiftUI

/// The Office inside the window (D-468, D-595): it takes the main zone, beside the column of decks,
/// and shows the Offices of all environments (D-521). The sessions run on meanwhile. The twin of
/// TerminalHost.Office.cs.
extension TerminalHost {
    /// The name and the Office folder of every environment that has one, in the order of the settings.
    var officeFolders: [(name: String, folder: String)] {
        let environments = Store.environments().environments
        if !officeFoldersForCheck.isEmpty {
            return zip(environments, officeFoldersForCheck).map { ($0.name, $1) }
        }
        return environments.compactMap { environment in environment.officeFolder.map { (environment.name, $0) } }
    }

    func officeFolder(of environment: String) -> String? { officeFolders.first { $0.name == environment }?.folder }

    /// A new window opens on the Plan while no session runs (D-549, D-607); later shows keep what the
    /// window shows. A window opened for a screen of the Office or for the settings keeps that place.
    func openOnOfficeOnce() {
        guard !shownOnce else { return }
        shownOnce = true
        let running = terminals.values.filter { $0.process.running }.count
        guard TerminalWindowModel.opensOnOffice(
            running: running, office: !officeFolders.isEmpty, placeAsked: office != nil || settings != nil) else { return }
        buildOffice(at: OfficePlace(.plan))
    }

    /// Opens the Office at a place, or moves the open one there. The settings close: one scene stands
    /// in the main zone at a time.
    func openOffice(at place: OfficePlace? = nil) {
        closeSettings()
        if let open = office {
            if let place { open.go(place) }
        } else if officeFolders.isEmpty {
            // No environment has its Office on: the branch asks the question of the checklist, in the
            // same place and words (D-601).
            openSettings(at: nil, item: .office)
            return
        } else {
            buildOffice(at: place ?? officeLeft ?? OfficePlace(.plan))
        }
        draw()
        show()
        if let officeCover { window?.makeFirstResponder(officeCover) }
    }

    /// The search of the title bar (D-555). Cmd+Shift+K opens it on the conversations (D-557).
    func openSearch() { openOffice(at: OfficePlace(.search)) }

    func openConversationSearch() { openOffice(at: OfficePlace(.search, filter: .conversations)) }

    /// Back to the same session, as it was.
    func closeOffice() {
        guard let office else { return }
        officeLeft = office.place
        office.leave()
        self.office = nil
        officeCover?.removeFromSuperview()
        officeCover = nil
        if let watch = officeMouseWatch {
            NSEvent.removeMonitor(watch)
            officeMouseWatch = nil
        }
        state.scene = nil
        state.lens = nil
        state.searching = false
        draw()
        DispatchQueue.main.async { [weak self] in self?.focusOpenTerminal() }
    }

    /// A key while the Office is open and no field takes it. The settings and the palette over it keep
    /// their own.
    func officeKey(_ event: NSEvent) -> Bool {
        guard let office, settings == nil, paletteCover == nil, !(window?.firstResponder is NSText) else { return false }
        return office.key(event)
    }

    func officeKeyUp(_ event: NSEvent) -> Bool { office?.keyUp(event) ?? false }

    // ---- the scene ----

    private func buildOffice(at place: OfficePlace) {
        let live = OfficeLive(
            limits: { [weak self] name in
                guard let self, let environment = Store.environments().environments.first(where: { $0.name == name }) else { return [] }
                return self.limitsOfAgents(environment)
            },
            sessions: { [weak self] in self?.sessionCounts ?? .none })
        let scene = OfficeScene(
            stores: officeFolders.map { OfficeStore(environment: $0.name, folder: $0.folder) }, place: place, live: live, panes: panes)
        scene.columnFolded = { [weak self] in self?.columnFolded ?? false }
        scene.columnToggle = { [weak self] in self?.toggleColumn() }
        scene.onKeys = { [weak self] keys in
            guard let self, self.office != nil, self.settings == nil else { return }
            self.state.keys = keys
        }
        scene.onPlace = { [weak self, weak scene] in if let scene { self?.officeMoved(scene) } }
        scene.onCardSession = { [weak self] in self?.startForCard($0, $1) }
        scene.onDeckSession = { [weak self] in self?.startForDeck($0, $1) }
        scene.onReleaseSession = { [weak self] in self?.startForRelease($0, $1) }
        scene.onSession = { [weak self] in self?.goToSession($0) }
        scene.sessionEnvironment = { [weak self] in self?.environmentOfOpen($0) }
        scene.sessionSign = { [weak self] id in
            guard let self, self.environmentOfOpen(id) != nil else { return nil }
            return StateSigns.ofSession(self.live(id)?.activity)
        }
        scene.findConversations = { [weak self] in self?.findConversations($0) ?? [] }
        scene.onConversation = { [weak self] id in
            self?.closeOffice()
            self?.openFound(id)
        }
        office = scene
        state.scene = scene
        scene.start()
        buildOfficeCover(scene)
    }

    /// The lit chip of the column follows the screen; the search reads the conversations again each
    /// time it opens.
    private func officeMoved(_ scene: OfficeScene) {
        state.lens = scene.lens
        state.searching = scene.place.page == .search
        if scene.place.page == .search { readConversations(scene) }
    }

    /// The scene over the main zone, between the column and the keys line.
    private func buildOfficeCover(_ office: OfficeScene) {
        guard let window, let root = window.contentView, let bar, let keysHost else { return }
        let cover = zoomed(OfficeSceneView(scene: office))
        cover.translatesAutoresizingMaskIntoConstraints = false
        root.addSubview(cover, positioned: .below, relativeTo: bar)
        NSLayoutConstraint.activate([
            cover.leadingAnchor.constraint(equalTo: stage.leadingAnchor),
            cover.trailingAnchor.constraint(equalTo: root.trailingAnchor),
            cover.topAnchor.constraint(equalTo: bar.bottomAnchor),
            cover.bottomAnchor.constraint(equalTo: keysHost.topAnchor),
        ])
        officeCover = cover

        // The side button "back" of a mouse goes back a screen, as in a browser.
        officeMouseWatch = NSEvent.addLocalMonitorForEvents(matching: .otherMouseDown) { [weak self] event in
            let taken = MainActor.assumeIsolated { () -> Bool in
                guard let self, event.window === self.window, event.buttonNumber == 3, !OpenQuestion.holds(self.window),
                      let office = self.office, office.canGoBack else { return false }
                office.goBack()
                return true
            }
            return taken ? nil : event
        }
    }

    // ---- sessions of the Office ----

    func environmentOfOpen(_ id: String) -> String? {
        sessions.find(id).flatMap { $0.closed ? nil : $0.environment }
    }

    /// The session of a card or a release comes forward, in its environment, and no second one starts.
    func goToSession(_ id: String) {
        guard let environment = environmentOfOpen(id) else { return }
        closeOffice()
        model = model.toEnvironment(environment, sessions).toSession(id, sessions)
        draw()
    }

    /// A session for a card starts in the plan mode: the agent reads the card and proposes a plan
    /// first (D-564).
    func startForCard(_ store: OfficeStore, _ number: Int) {
        guard let card = store.office.findCard(number) else { return }
        let session = startForOffice(store, card.deck, planning: true)
        store.change { OfficeSessions.linkToCard($0, session, number, OfficeStore.now) }
        officeLinked()
    }

    /// Cmd+Enter on a deck: with no first message and no plan mode, for a task the owner says himself
    /// (D-565).
    private func startForDeck(_ store: OfficeStore, _ deck: String) { _ = startForOffice(store, deck, planning: false) }

    /// A session for a release: its first message asks the agent to take the next card of the release
    /// (D-497, D-515).
    func startForRelease(_ store: OfficeStore, _ number: Int) {
        guard let release = store.office.findRelease(number) else { return }
        let code = store.office.findDeck(release.deck)?.code ?? release.deck
        let session = startForOffice(
            store, release.deck, prompt: Strings.format(Strings.officeReleaseSessionPrompt, release.name, code), planning: true)
        store.change { OfficeSessions.linkToRelease($0, session, number, OfficeStore.now) }
        officeLinked()
    }

    private func officeLinked() {
        officeWatch?.reload()
        showOfficeLine()
    }

    /// Every session the Office starts: in the first folder of the deck, or in the Office folder when
    /// the deck has none (D-481), and in the environment of that Office, whichever one was open
    /// (D-570). The window leaves the Office for the session.
    private func startForOffice(_ store: OfficeStore, _ deck: String?, prompt: String = "", planning: Bool) -> String {
        let folder = OfficeDocuments.sessionFolder(store.office, deck: deck, officeFolder: store.folder)
        closeOffice()
        model = model.toEnvironment(store.environment, sessions)
        return start(in: folder, kind: .agent, prompt: prompt, planning: planning)
    }

    // ---- the conversations of the search ----

    /// The conversations Claude Code keeps in the folders of the environments, read in the background
    /// (D-353): the search finds the sessions of Aiko at once and the rest as soon as they are read.
    private func readConversations(_ scene: OfficeScene) {
        let folders = Store.environments().environments.map { environment in
            (environment: environment.name,
             config: environment.configDirectories.first ?? ClaudeConfigFolder.resolve(.macOS, nil, Store.home))
        }
        let shelf = shelf
        Task { @MainActor [weak self, weak scene] in
            let read = await shelf.load(folders)
            self?.conversations = read
            scene?.conversationsRead()
        }
    }

    /// What the session search finds for the search of the Office, open sessions with the sign of their
    /// row (`?` when the agent asked), closed ones and the ones started outside Aiko asleep.
    private func findConversations(_ query: String) -> [SearchConversation] {
        let found = SessionSearch.find(sessions, conversations, query: query)
        let rows = Store.environments().environments
            .flatMap { SessionRows.of(sessions, $0.name, live: { [weak self] in self?.live($0) }) }
            .flatMap(\.rows)
        let asleep = StateSigns.ofSession(nil)
        return found.open.map { hit in
            SearchConversation(hit, rows.first { $0.id == hit.id }.map { SessionRows.sign($0) } ?? asleep)
        } + (found.closed + found.outside).map { SearchConversation($0, asleep) }
    }

    /// A conversation the search chose: a session of the list opens, a closed one comes back, and a
    /// conversation started outside Aiko joins the list and continues with --resume.
    func openFound(_ found: String) {
        let now = Self.now()

        // A conversation a session went on in opens that session, never a second one beside it.
        let id = sessions.ownerOfConversation(found)?.id ?? found
        if sessions.find(id) != nil {
            sessions = sessions.reopen(id, now: now)
        } else if let conversation = conversations.first(where: { $0.id == id }) {
            sessions = sessions.found(conversation, now: now)
        }

        guard let session = sessions.find(id) else { return }
        save()
        model = model.toEnvironment(session.environment, sessions).toSession(id, sessions)
        draw()
    }
}
