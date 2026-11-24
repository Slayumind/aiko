import AikoKit
import AppKit
import Combine

/// The release or card a session works on, at the right of the terminal's top line (D-497, D-498).
/// While the window is open it watches the Office of the chosen environment, so the count of done
/// cards follows the agent; with the window closed nothing watches. The twin of
/// TerminalHost.OfficeLine.cs.
extension TerminalHost {
    /// The line of the chosen session on the frame of the terminal, or none.
    func showOfficeLine() {
        state.onOfficeLineOpen = { [weak self] in self?.openOfficeLine() }
        state.onOfficeLineUnlink = { [weak self] in self?.unlinkOfficeLine() }
        guard let session = model.session(sessions), session.kind == .claude, let store = watchedOffice(),
              let line = OfficeSessions.line(store.office, session.id) else {
            state.officeLine = nil
            return
        }

        state.officeLine = (line, store.office.findDeck(line.deck))
    }

    /// The window closed: nothing watches the Office any more, and the windows the line opened go.
    func stopOfficeLine() {
        if let scene = lineScene {
            OfficeWindow.closeAll(of: scene)
            scene.leave()
        }
        lineScene = nil
        officeWatchChange = nil
        officeWatch?.leave()
        officeWatch = nil
        state.officeLine = nil
    }

    /// The new session of a card or a release works on it from its first message (D-481, D-497).
    /// The session is linked in the Office of the chosen environment.
    func linkNewSession(_ session: String, _ link: (OfficeData, String) -> OfficeResult) {
        watchedOffice()?.change { link($0, session) }
        showOfficeLine()
    }

    /// A session for a card starts in the first folder of its deck, or in the Office folder when the
    /// deck has none, and works on the card (D-481).
    func startForCard(_ store: OfficeStore, _ number: Int) {
        guard let card = store.office.findCard(number) else { return }
        let folder = store.office.findDeck(card.deck)?.folders.first ?? store.folder
        closeOffice()
        let session = start(in: folder, kind: .claude)
        linkNewSession(session) { OfficeSessions.linkToCard($0, $1, number, OfficeStore.now) }
    }

    /// A session for a release starts where a session for its cards would, and its first message
    /// asks the agent to take the next card of the release (D-497, D-515).
    func startForRelease(_ store: OfficeStore, _ number: Int) {
        guard let release = store.office.findRelease(number) else { return }
        let deck = store.office.findDeck(release.deck)
        let folder = deck?.folders.first ?? store.folder
        let prompt = Strings.format(Strings.officeReleaseSessionPrompt, release.name, deck?.code ?? release.deck)
        closeOffice()
        let session = start(in: folder, kind: .claude, prompt: prompt)
        linkNewSession(session) { OfficeSessions.linkToRelease($0, $1, number, OfficeStore.now) }
    }

    /// The Office of the chosen environment, watched while the window is open. A link of a session
    /// that is no longer in the list goes when the watch starts.
    private func watchedOffice() -> OfficeStore? {
        let environment = Store.environments().environments.first { $0.name == model.environment }
        guard let folder = officeFolderForCheck ?? environment?.officeFolder else {
            stopOfficeLine()
            return nil
        }

        if let open = officeWatch, open.environment == model.environment {
            return open
        }

        stopOfficeLine()
        let store = OfficeStore(environment: model.environment, folder: folder)
        store.watchFolder()
        officeWatch = store
        officeWatchChange = store.$book.dropFirst().sink { [weak self] _ in
            // After the change is in: the publisher speaks before the value is set.
            DispatchQueue.main.async { self?.showOfficeLine() }
        }

        let open = Set(sessions.sessions.filter { !$0.closed }.map(\.id))
        if !changingNothing, store.office.sessions.contains(where: { !open.contains($0.session) }) {
            store.change { OfficeResult(OfficeSessions.keepOnly($0, open)) }
        }
        return store
    }

    /// A release opens in its window, a lone card in its own; over the session, without leaving it.
    private func openOfficeLine() {
        guard let line = state.officeLine?.line, let store = officeWatch else { return }
        let scene = office ?? lineScene ?? {
            let made = OfficeScene(store: OfficeStore(environment: store.environment, folder: store.folder))
            lineScene = made
            return made
        }()
        if let release = line.release {
            OfficeWindow.open(.release(release), scene: scene, owner: window)
        } else if let card = line.card {
            OfficeWindow.open(.card(card), scene: scene, owner: window)
        }
    }

    private func unlinkOfficeLine() {
        guard let session = model.session(sessions), let store = officeWatch else { return }
        store.change { OfficeResult(OfficeSessions.unlink($0, session.id)) }
    }
}
