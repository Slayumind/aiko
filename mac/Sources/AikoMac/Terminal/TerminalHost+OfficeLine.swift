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
        guard let session = model.session(sessions), session.kind == .claude, let store = watchedOffice(),
              let line = OfficeSessions.line(store.office, session.id) else {
            state.onOfficeLineUnlink = nil
            state.officeLine = nil
            return
        }

        // The cross unlinks the session whose line it stands on, even if the choice moves meanwhile.
        let shownId = session.id
        state.onOfficeLineUnlink = { [weak self] in self?.unlinkOfficeLine(shownId) }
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

    /// The Office of the chosen environment, watched while the window is open. A link of a session
    /// that is no longer in the list goes when the watch starts.
    ///
    /// The open watch is taken first: this runs on every new number of the limits, and
    /// environments.json is read only when the environment of the window changed.
    private func watchedOffice() -> OfficeStore? {
        if let open = officeWatch, open.environment == model.environment {
            return open
        }

        let environment = Store.environments().environments.first { $0.name == model.environment }
        guard let folder = officeFolderForCheck ?? environment?.officeFolder else {
            stopOfficeLine()
            return nil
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

    private func unlinkOfficeLine(_ sessionId: String) {
        guard let store = officeWatch else { return }
        store.change { OfficeResult(OfficeSessions.unlink($0, sessionId)) }
    }
}
