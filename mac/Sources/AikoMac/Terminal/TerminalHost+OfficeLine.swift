import AikoKit
import AppKit
import Combine
import SwiftUI

/// The release or card a session works on: its name at the right of the terminal's top line (D-497,
/// D-498), and its page in the panel at the right of the terminal (D-590). While the window is open it
/// watches the Office of the chosen environment, so the count of done cards follows the agent; with
/// the window closed nothing watches. The twin of TerminalHost.OfficeLine.cs and
/// TerminalPanel.Work.cs.
extension TerminalHost {
    /// The line of the chosen session on the frame of the terminal, or none.
    func showOfficeLine() {
        state.onOfficeLineOpen = { [weak self] in self?.toggleWork() }
        guard let session = model.session(sessions), session.kind == .claude, let store = watchedOffice(),
              let line = OfficeSessions.line(store.office, session.id) else {
            state.onOfficeLineUnlink = nil
            state.officeLine = nil
            keepWork()
            return
        }

        // The cross unlinks the session whose line it stands on, even if the choice moves meanwhile.
        let shownId = session.id
        state.onOfficeLineUnlink = { [weak self] in self?.unlinkOfficeLine(shownId) }
        state.officeLine = (line, store.office.findDeck(line.deck))
        keepWork()
    }

    /// The window closed: nothing watches the Office any more.
    func stopOfficeLine() {
        officeWatchChange = nil
        officeWatch?.leave()
        officeWatch = nil
        state.officeLine = nil
        closeWork()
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

        guard let folder = officeFolder(of: model.environment) else {
            stopOfficeLine()
            return nil
        }

        stopOfficeLine()
        let store = OfficeStore(environment: model.environment, folder: folder)
        store.watchFolder()
        officeWatch = store
        officeWatchChange = store.$book.dropFirst().sink { [weak self] _ in
            // After the change is in: the publisher speaks before the value is set.
            DispatchQueue.main.async {
                self?.showOfficeLine()
                self?.state.workPage?.refresh()
            }
        }

        let open = Set(sessions.sessions.filter { !$0.closed }.map(\.id))
        if !changingNothing, store.office.sessions.contains(where: { !open.contains($0.session) }) {
            store.change { OfficeResult(OfficeSessions.keepOnly($0, open)) }
        }
        return store
    }

    private func unlinkOfficeLine(_ sessionId: String) {
        guard let store = officeWatch else { return }
        store.change { OfficeResult(OfficeSessions.unlink($0, sessionId)) }
    }

    // ---- the panel of the work (D-590) ----

    /// A click on the line opens its release or card in the panel, and a second click takes it away;
    /// the session stays where it is.
    func toggleWork() {
        if state.workPage != nil {
            closeWork()
            focusOpenTerminal()
            return
        }
        guard let line = state.officeLine?.line, let store = officeWatch, let session = model.session(sessions) else { return }
        let work = SessionWork(host: self, store: store)
        self.work = work
        workSession = session.id
        if let release = line.release {
            work.openRelease(store, release)
        } else if let card = line.card {
            work.openCard(store, card)
        }
    }

    /// The page goes into the panel and takes the keys; another page of the same work takes its place.
    func showWork(_ page: DocumentPage) {
        page.onClose = { [weak self] in
            DispatchQueue.main.async {
                self?.closeWork()
                self?.focusOpenTerminal()
            }
        }
        page.onKeys = { [weak self] in self?.showKeys() }
        let first = state.workPage == nil
        state.workPage = page
        placeWork(slide: first)
        if first { watchWorkMouse() }
        if let workView { window?.makeFirstResponder(workView) }
        showKeys()
    }

    func closeWork() {
        guard state.workPage != nil else { return }
        if workInKeys { window?.makeFirstResponder(nil) }
        state.workPage = nil
        work = nil
        workSession = nil
        if let watch = workMouseWatch { NSEvent.removeMonitor(watch) }
        workMouseWatch = nil
        placeWork(slide: true)
        showKeys()
    }

    /// The page goes away when the session or its environment changes, or the session is no longer linked.
    private func keepWork() {
        guard state.workPage != nil else { return }
        if let store = officeWatch, store === work?.store,
           OfficeSessions.panelStays(store.office, worked: workSession, open: model.session(sessions)?.id) {
            return
        }
        let hadKeys = workInKeys
        closeWork()
        if hadKeys { focusOpenTerminal() }
    }

    /// Whether the keys are in the panel: the keys line shows the pairs of the page then.
    var workInKeys: Bool {
        guard let workView, state.workPage != nil, let view = window?.firstResponder as? NSView else { return false }
        return view.isDescendant(of: workView)
    }

    /// Esc answers a question of the page first, then takes the panel away; a field of the page keeps
    /// its own keys; every other key goes to the page, as on a screen of the Office.
    func workKey(_ event: NSEvent) -> Bool {
        guard office == nil, settings == nil, paletteCover == nil, workInKeys, !(window?.firstResponder is NSText),
              let page = state.workPage else { return false }
        if KeyNames.of(event) == InputMap.key(.back) {
            if !page.closeQuestion() { page.close() }
            return true
        }
        return page.key(event)
    }

    func workKeyUp(_ event: NSEvent) -> Bool { workInKeys && state.workPage?.keyUp(event) == true }

    /// The panel slides to its width or goes away; its inside keeps its width, so it is cut, not
    /// squeezed.
    func placeWork(slide: Bool) {
        guard let workRoom else { return }
        let shown = state.workPage != nil && settings == nil
        let width = (panes.shown(.work, window: windowWidth) * zoom).rounded()
        workInner?.constant = width
        workDivider?.isHidden = !shown
        move(workRoom, to: shown ? width : 0, slide: slide)
    }

    func workDividerView() -> PaneDivider {
        PaneDivider(
            panelOnRight: true,
            startWidth: { [weak self] in self.map { $0.panes.shown(.work, window: $0.windowWidth) } ?? 0 },
            dragged: { [weak self] width, dropped in self?.dragWork(width, dropped) },
            reset: { [weak self] in
                self?.panes.reset(.work)
                self?.placeWork(slide: false)
            })
    }

    /// Let go far to the right, the panel goes away as Esc takes it: a page has nothing to fold to.
    private func dragWork(_ width: CGFloat, _ dropped: Bool) {
        let drop = PaneWidths.dropped(width, window: windowWidth)
        guard dropped else {
            workInner?.constant = (CGFloat(drop.width) * zoom).rounded()
            workRoom?.constant = (CGFloat(drop.width) * zoom).rounded()
            return
        }
        if drop.folded {
            closeWork()
            focusOpenTerminal()
        } else {
            panes.keep(.work, drop.width)
            placeWork(slide: false)
        }
    }

    /// A press in the panel gives it the keys, a press on the terminal takes them back: the keys line
    /// follows.
    private func watchWorkMouse() {
        workMouseWatch = NSEvent.addLocalMonitorForEvents(matching: .leftMouseDown) { [weak self] event in
            MainActor.assumeIsolated {
                guard let self, event.window === self.window else { return }
                let inside = self.workView.map { $0.bounds.contains($0.convert(event.locationInWindow, from: nil)) } ?? false
                DispatchQueue.main.async {
                    if inside, !self.workInKeys, let workView = self.workView { self.window?.makeFirstResponder(workView) }
                    self.showKeys()
                }
            }
            return event
        }
    }
}

/// The host of the card or release page at the right of a session's terminal (D-590). A card or a
/// release asked for from the page opens in the same panel; a link to a deck leaves for the Office;
/// Cmd+Enter goes into the session of the card or release, as on every screen (D-570). The twin of
/// SessionWork.cs.
@MainActor
final class SessionWork: DocumentHost {
    let store: OfficeStore
    private weak var host: TerminalHost?

    init(host: TerminalHost, store: OfficeStore) {
        self.host = host
        self.store = store
    }

    var stores: [OfficeStore] { [store] }

    func environment(ofSession id: String) -> String? { host?.environmentOfOpen(id) }

    func go(_ place: OfficePlace) {
        host?.closeWork()
        host?.openOffice(at: place)
    }

    func openCard(_ store: OfficeStore, _ number: Int) { host?.showWork(CardPage(host: self, store: store, number: number)) }

    func openRelease(_ store: OfficeStore, _ number: Int) { host?.showWork(ReleasePage(host: self, store: store, number: number)) }

    /// The page it was opened from comes back with what closed it before: it may be a followed one too.
    func follow(_ from: DocumentPage, _ page: DocumentPage) {
        let back = from.onClose
        page.followed = true
        host?.showWork(page)
        page.onClose = { [weak self] in
            DispatchQueue.main.async {
                from.refresh()
                self?.host?.showWork(from)
                from.onClose = back
            }
        }
    }

    func enterSession(_ store: OfficeStore, _ kind: WorkKind, _ number: Int) {
        if let link = sessionOf(store, kind, number) {
            host?.goToSession(link.session)
        } else if kind == .card {
            host?.startForCard(store, number)
        } else {
            host?.startForRelease(store, number)
        }
    }
}

/// The page of the work in its panel: a hairline at the left, and the page scrolls.
struct WorkPanelView: View {
    @ObservedObject var state: TerminalState
    @StateObject private var float = OfficeFloat()

    var body: some View {
        ZStack {
            if let page = state.workPage {
                ScrollView { DocumentPageView(page: page) }
                    .id(ObjectIdentifier(page))
                    .officeFloatLayer(float)
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
        .background(Theme.background)
        .overlay(alignment: .leading) { Rule(down: true) }
    }
}
