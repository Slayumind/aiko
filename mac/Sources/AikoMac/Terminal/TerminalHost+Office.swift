import AikoKit
import AppKit
import SwiftUI

/// The Office inside the terminal window (D-468): it comes on the place of the list and the
/// terminal, as the settings do, and shows the Office of the chosen environment. The sessions run on
/// meanwhile. The twin of TerminalHost.Office.cs.
extension TerminalHost {
    /// Opens the Office of the chosen environment at a place, or moves the open one there. The
    /// settings close: one scene stands on the place of the terminal at a time.
    func openOffice(at place: OfficePlace? = nil) {
        closeSettings()
        let environment = Store.environments().environments.first { $0.name == model.environment }
        guard let folder = officeFolderForCheck ?? environment?.officeFolder else { return }

        if let open = office, open.store.environment == model.environment {
            if let place { open.go(place) }
        } else {
            let scene = OfficeScene(
                store: OfficeStore(environment: model.environment, folder: folder),
                place: place ?? office?.place ?? OfficePlace(.decks))
            leaveOffice()
            scene.onCardAsked = { [weak self, weak scene] number in
                guard let scene else { return }
                OfficeWindow.open(.card(number), scene: scene, owner: self?.window)
            }
            scene.onReleaseAsked = { [weak self, weak scene] number in
                guard let scene else { return }
                OfficeWindow.open(.release(number), scene: scene, owner: self?.window)
            }
            scene.onNewReleaseAsked = { [weak self, weak scene] deck in
                guard let scene else { return }
                OfficeWindow.newRelease(deck: deck, scene: scene, owner: self?.window)
            }
            scene.onPlanDayAsked = { [weak self] in self?.planDay(in: folder) }
            scene.onSessionAsked = { [weak self, weak scene] number in
                guard let scene else { return }
                self?.startForCard(scene.store, number)
            }
            scene.onReleaseSessionAsked = { [weak self, weak scene] number in
                guard let scene else { return }
                self?.startForRelease(scene.store, number)
            }
            office = scene
            buildOfficeCover()
        }

        show()
        if let cover = officeCover {
            window?.makeFirstResponder(cover)
        }
    }

    /// Back to the same session, as it was.
    func closeOffice() {
        guard office != nil else { return }
        leaveOffice()
        draw()
    }

    /// The Office button opens the Office and closes it again.
    func toggleOffice() {
        if office == nil {
            openOffice()
        } else {
            closeOffice()
        }
    }

    /// A session plans the day with the agent in the Office folder (D-484); the Office closes so
    /// the session is seen.
    private func planDay(in folder: String) {
        closeOffice()
        start(in: folder, kind: .claude, prompt: Strings.officePlanDayPrompt)
    }

    /// Esc goes back a screen in the Office, and from its first screen back to the session. True
    /// when the key was taken.
    func officeKey(_ event: NSEvent) -> Bool {
        guard let office, event.keyCode == 53,
              event.modifierFlags.intersection(.deviceIndependentFlagsMask).isDisjoint(with: [.command, .option, .control])
        else { return false }

        if !office.escape() {
            closeOffice()
        }
        return true
    }

    /// A session for a card starts in the first folder of its deck, or in the Office folder when
    /// the deck has none, and is linked to the card at once (D-481).
    private func startForCard(_ store: OfficeStore, _ number: Int) {
        guard let card = store.office.findCard(number) else { return }
        let folder = OfficeDocuments.sessionFolder(store.office, deck: card.deck, officeFolder: store.folder)
        closeOffice()
        let session = start(in: folder, kind: .claude)
        store.change { OfficeSessions.linkToCard($0, session, number, OfficeStore.now) }
        officeWatch?.reload()
        showOfficeLine()
    }

    /// A session for a release starts where a session for its cards would, and its first message
    /// asks the agent to take the next card of the release (D-497, D-515).
    private func startForRelease(_ store: OfficeStore, _ number: Int) {
        guard let release = store.office.findRelease(number) else { return }
        let folder = OfficeDocuments.sessionFolder(store.office, deck: release.deck, officeFolder: store.folder)
        let code = store.office.findDeck(release.deck)?.code ?? release.deck
        closeOffice()
        let session = start(in: folder, kind: .claude, prompt: Strings.format(Strings.officeReleaseSessionPrompt, release.name, code))
        store.change { OfficeSessions.linkToRelease($0, session, number, OfficeStore.now) }
        officeWatch?.reload()
        showOfficeLine()
    }

    private func leaveOffice() {
        guard let scene = office else { return }
        scene.leave()
        OfficeWindow.closeAll(of: scene)
        office = nil
        officeCover?.removeFromSuperview()
        officeCover = nil
        if let watch = officeMouseWatch {
            NSEvent.removeMonitor(watch)
            officeMouseWatch = nil
        }
        state.officeOpen = false
    }

    /// The scene over the list and the terminal, under the title bar.
    private func buildOfficeCover() {
        guard let office, let window, let root = window.contentView, let bar else { return }
        let cover = zoomed(OfficeSceneView(scene: office))
        cover.translatesAutoresizingMaskIntoConstraints = false
        root.addSubview(cover, positioned: .below, relativeTo: bar)
        NSLayoutConstraint.activate([
            cover.leadingAnchor.constraint(equalTo: root.leadingAnchor),
            cover.trailingAnchor.constraint(equalTo: root.trailingAnchor),
            cover.topAnchor.constraint(equalTo: bar.bottomAnchor),
            cover.bottomAnchor.constraint(equalTo: root.bottomAnchor),
        ])
        officeCover = cover
        state.officeOpen = true

        // The side button "back" of a mouse goes back a screen, as in a browser.
        officeMouseWatch = NSEvent.addLocalMonitorForEvents(matching: .otherMouseDown) { [weak self] event in
            let taken = MainActor.assumeIsolated { () -> Bool in
                guard let self, event.window === self.window, event.buttonNumber == 3,
                      let office = self.office, office.canGoBack else { return false }
                office.goBack()
                return true
            }
            return taken ? nil : event
        }
    }
}
