import AikoKit
import AppKit
import SwiftUI

/// The left column and the keys line of the window from two branches (D-557, D-589, D-595): folding
/// the column, its width, the question of closing and the new name of a session, and what each pair
/// of the keys line does. The twin of TerminalPanel.Keys.cs, TerminalPanel.SessionList.cs and
/// TerminalHost.Keys.cs.
extension TerminalHost {
    func wireColumn() {
        state.onBranch = { [weak self] branch in self?.toBranch(branch) }
        state.onAskRename = { [weak self] id in self?.startRename(id) }
        state.onRenamed = { [weak self] id, name in self?.finishRename(id, name) }
        state.onResume = { [weak self] in self?.resume() }
    }

    /// Cmd+1 and Cmd+2, and the chips of the branches.
    func toBranch(_ branch: WindowBranch) {
        if branch == .agents {
            closeSettings()
            closeOffice()
        } else {
            openOffice()
        }
    }

    // ---- the column ----

    /// Whether the column is folded now: by Cmd+B, or by a narrow window until Cmd+B opens it.
    var columnFolded: Bool { narrow ? !narrowShown : model.listFolded }

    var windowWidth: CGFloat { (window?.contentView?.bounds.width ?? 0) / zoom }

    /// Cmd+B: the column folds away or comes back, on every screen of both branches (D-558, D-595).
    func toggleColumn() {
        guard settings == nil else { return }
        if narrow {
            narrowShown.toggle()
        } else {
            model = model.toggledList()
        }
        placeColumn(slide: true)
        draw()
        office?.showKeys()
    }

    /// The column slides to its width or folds away; its inside keeps its width, so it is cut, not
    /// squeezed.
    func placeColumn(slide: Bool) {
        let folded = columnFolded
        if state.columnFolded != folded { state.columnFolded = folded }
        columnDivider?.isHidden = folded || settings != nil
        let width = (panes.shown(.sessions, window: windowWidth) * zoom).rounded()
        zoomedSizes?.list.constant = width
        if let columnRoom { move(columnRoom, to: folded ? 0 : width, slide: slide) }
    }

    /// The room of a side panel goes to a width, at once or sliding over the time of a screen.
    func move(_ room: NSLayoutConstraint, to width: CGFloat, slide: Bool) {
        guard room.constant != width else { return }
        guard slide, !Motion.reduceMotion else {
            room.constant = width
            return
        }
        NSAnimationContext.runAnimationGroup { context in
            context.duration = Motion.screen
            context.timingFunction = Motion.timing(Motion.standard)
            context.allowsImplicitAnimation = true
            room.animator().constant = width
            window?.contentView?.layoutSubtreeIfNeeded()
        }
    }

    func columnDividerView() -> PaneDivider {
        PaneDivider(
            panelOnRight: false,
            startWidth: { [weak self] in self.map { $0.panes.shown(.sessions, window: $0.windowWidth) } ?? 0 },
            dragged: { [weak self] width, dropped in self?.dragColumn(width, dropped) },
            reset: { [weak self] in
                self?.panes.reset(.sessions)
                self?.placeColumn(slide: false)
            })
    }

    /// The line of the column was dragged; let go far to the left, the column folds as Cmd+B does.
    private func dragColumn(_ width: CGFloat, _ dropped: Bool) {
        let drop = PaneWidths.dropped(width, window: windowWidth)
        guard dropped else {
            let shown = (CGFloat(drop.width) * zoom).rounded()
            if !drop.folded { zoomedSizes?.list.constant = shown }
            columnRoom?.constant = shown
            return
        }
        if drop.folded {
            toggleColumn()
        } else {
            panes.keep(.sessions, drop.width)
            placeColumn(slide: false)
        }
    }

    // ---- the keys line ----

    /// The pairs of the keys line for what the list is busy with now.
    func showKeys() {
        if settings != nil {
            state.keys = settingsKeys
            return
        }
        if let office {
            office.showKeys()
            return
        }
        // The question before the agents stop stands in place of the page: only its answers.
        if case .ask = state.stage {
            state.keys = state.mainActions
            return
        }
        let session = model.session(sessions)
        let hasSession = session != nil && state.stage == .none
        // The question of the guard comes first: the agent stands until it is answered (D-594).
        let mode: ListMode = state.guardStrip != nil && state.stage == .none ? .guarding
            : state.closing != nil ? .closing : state.renaming != nil ? .renaming
            : state.stage != .none ? .browse : hooksHold ? .hooks : problem != nil ? .notStarted : .browse
        // While the keys are in the panel of the work, its page says the pairs (D-590).
        if mode != .guarding, workInKeys, let page = state.workPage {
            state.keys = page.keyActions
            return
        }
        let pairs = SessionKeys.of(
            mode, hasSession: hasSession, folded: columnFolded, input: SessionKeys.inputOf(session?.kind, runs: hasSession && !stopped, fullScreen: programHasScreen),
            agentsRename: programHasScreen || session.map { $0.kind == .agent && Self.agentOf($0).ownKeys.contains(InputMap.key(.rename)) } ?? false)
        // What can be done about a session with no program stands first.
        let first = mode == .notStarted ? state.mainActions : []
        if state.keys.map(\.pair) != first.map(\.pair) + pairs.map(\.pair) {
            state.keys = first + pairs.map { key -> KeyAction in
                let run: @MainActor () -> Void = { [weak self] in self?.run(key.action) }
                let release: @MainActor () -> Void = { [weak self] in self?.state.closeHold.release() }
                return KeyAction(key.pair, run, release: key.pair.holds ? release : nil)
            }
        }
    }

    /// A pair of the keys line was clicked: the same as its key (D-557).
    private func run(_ action: SessionKeyAction) {
        switch action {
        case .toggleList: toggleColumn()
        case .new: pickFolderQuickly()
        case .close: askClose()
        case .rename: startRename(model.sessionId)
        case .find: openConversationSearch()
        case .save: state.renaming.map { finishRename($0, state.newName) }
        case .cancel: state.renaming.map { finishRename($0, nil) }
        case .holdClose: state.closeHold.press()
        case .keep: dropQuestion()
        case .voice: editor.pressVoice()
        case .compose: editor.compose()
        case .askCommand: editor.begin("# ")
        case .findInOutput: _ = openFind()
        case .allowOnce: answerGuard(.allowOnce)
        case .allowSession: answerGuard(.allowSession)
        case .refuse: answerGuard(.refuse)
        case .later: answerGuard(.back)
        case .showHooks: answerHooks(show: true)
        case .hooksLater: answerHooks(show: false)
        }
    }

    /// The pairs of the page in place of a terminal, and of a session whose program ended or did not start.
    func showMainActions() {
        switch state.stage {
        case .none:
            if let problem {
                state.mainActions = MainKeys.notStarted(problem).map { pair in KeyAction(pair) { [weak self] in self?.solve(pair, problem) } }
            } else {
                state.mainActions = stopped ? [KeyAction(MainKeys.resume) { [weak self] in self?.resume() }] : []
            }
        case .noSessions:
            state.mainActions = []
        case .ask(let question):
            let pairs = MainKeys.stop(question)
            let hold = HoldModel()
            hold.confirmed = { [weak self] in self?.answer(true) }
            state.stopHold = hold
            state.mainActions = [
                KeyAction(pairs[0], { hold.press() }, release: { hold.release() }),
                KeyAction(pairs[1]) { [weak self] in self?.answer(false) },
            ]
        }
    }

    private func solve(_ pair: KeyPair, _ problem: StartProblem) {
        switch InputMap.actionOf(pair.key, [.open, .openFile]) {
        case .openFile where problem == .failed: NSWorkspace.shared.open(URL(fileURLWithPath: Log.filePath))
        case .openFile: URL(string: installPage).map { _ = NSWorkspace.shared.open($0) }
        default: retry()
        }
    }

    // ---- closing a session (D-557) ----

    /// Cmd+Shift+W or the red pair: the row of the chosen session turns red and asks. Only Space
    /// held for half a second (D-589), or the mouse held on the red pair, closes it.
    func askClose() {
        guard let id = model.session(sessions)?.id, state.stage == .none, state.renaming == nil, state.closing != id else { return }
        let hold = HoldModel()
        hold.confirmed = { [weak self] in
            self?.state.closing = nil
            self?.closeSession(id)
        }
        state.closeHold = hold
        state.closing = id
        showKeys()
    }

    /// Esc or the pair «keep»: the session stays and the row is plain again.
    func dropQuestion() {
        guard state.closing != nil else { return }
        state.closeHold.release()
        state.closing = nil
        showKeys()
    }

    /// While a row asks, Space down starts the hold; Esc takes the question back. The other keys wait
    /// for the answer (questionKey).
    func closingKey(_ event: NSEvent) -> Bool {
        guard state.closing != nil, office == nil, settings == nil, paletteCover == nil else { return false }
        switch KeyNames.of(event) {
        case InputMap.key(.hold):
            state.closeHold.press()
            return true
        case InputMap.key(.back):
            dropQuestion()
            return true
        default:
            return false
        }
    }

    // ---- the name of a session ----

    /// F2, the pair or a double click: the name becomes a field in its row. A folded column comes
    /// out first, so the field can take the keys.
    func startRename(_ id: String?) {
        guard let id, state.renaming == nil, state.closing == nil, office == nil else { return }
        if columnFolded { toggleColumn() }
        state.newName = sessions.find(id)?.name ?? ""
        state.renaming = id
        showKeys()
    }

    /// Enter or leaving the field keeps the new name, Esc keeps the old one. An empty name changes
    /// nothing (TerminalSessions.rename).
    func finishRename(_ id: String, _ name: String?) {
        guard state.renaming == id else { return }
        state.renaming = nil
        if let name, name != sessions.find(id)?.name {
            sessions = sessions.rename(id, name)
            save()
        }
        draw()
    }
}

/// The keys line along the bottom of the window.
struct KeysLineHost: View {
    @ObservedObject var state: TerminalState

    var body: some View {
        if let settings = state.openedSettings, !settings.firstRun {
            SettingsKeysLine(actions: state.keys, settings: settings)
        } else {
            KeysLine(actions: state.keys)
        }
    }
}

/// The keys line of the settings: «Saved» stands at its right end for a moment after a change.
private struct SettingsKeysLine: View {
    let actions: [KeyAction]
    @ObservedObject var settings: SettingsState

    var body: some View {
        KeysLine(actions: actions) { SavedMark(shown: settings.saved, change: settings.changes) }
    }
}
