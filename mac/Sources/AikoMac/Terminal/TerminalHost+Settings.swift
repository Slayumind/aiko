import AikoKit
import AppKit
import SwiftUI

/// The settings inside the terminal window (D-374): they come on the place of the list and the
/// terminal, at a page when one is asked for, and go back to the same session as it was. The
/// sessions run on meanwhile. The twin of TerminalHost.Settings.cs.
extension TerminalHost {
    /// Opens the settings, or moves the open ones to the page and the item asked for.
    @discardableResult
    func openSettings(at page: SettingsPage?, item: ChecklistItem? = nil) -> SettingsState {
        if let open = settings {
            if let page { open.show(page) }
            if let item { open.openChecklist(at: item) }
            show()
            return open
        }

        closeOffice()
        let state = SettingsState(page: page)
        // AIKO_TRY_FIRST_RUN=1 shows the first run on a Mac that is set up, for --try-wizard.
        state.firstRun = !Store.environments().hasEnvironments
            || ProcessInfo.processInfo.environment["AIKO_TRY_FIRST_RUN"] == "1"
        state.onFirstRunFinished = { [weak self] note in self?.finishFirstRun(note: note) }
        state.onClose = { [weak self] in self?.closeSettings() }
        state.onKeys = { [weak self] in self?.showKeys() }
        state.onOfficeAccepted = { [weak self] in self?.openOffice(at: OfficePlace(.plan)) }
        state.onQuit = { [weak self] in self?.onQuitAsked?() }
        state.askBeforeStopping = { [weak self] reason, step in
            guard let self else { return step() }
            self.askBefore(reason, step)
        }
        state.askBeforeRemovingEnvironment = { [weak self] name, step in
            guard let self else { return step() }
            self.askToRemoveEnvironment(name, step)
        }
        state.onChanged = { [weak self] in
            self?.followEnvironments()
            self?.voice?.use(Store.settings())
            self?.onSettingsChanged?()
            self?.applyZoom()
            self?.draw()
        }
        // Every word on screen was picked when its view was made, so the panel is built again.
        state.onReopen = { [weak self] in self?.buildSettingsPanel() }
        if let item { state.openChecklist(at: item) }
        settings = state

        show()
        buildSettingsPanel()
        return state
    }

    /// Back to the same session, as it was. What was typed on the page is applied on the way out.
    func closeSettings() {
        guard let state = settings else { return }
        state.leave()
        settings = nil
        fieldWatch = nil
        settingsCover?.removeFromSuperview()
        settingsCover = nil
        self.state.settingsOpen = false
        self.state.openedSettings = nil
        self.state.firstRun = false
        placeColumn(slide: false)
        placeWork(slide: false)
        draw()
    }

    /// The first run wrote the environments: the terminal takes the window, and it counts as the
    /// one time the window opened by itself (D-350).
    ///
    /// The note of the checklist is said once (D-602): the window opens on the Office, its Plan, with
    /// the note in one line over it. Without an Office the settings open on the first environment with
    /// it, as after any checklist.
    func finishFirstRun(note: String = "") {
        closeSettings()
        var app = Store.settings()
        app.terminalShown = true
        Store.saveSettings(app)
        followEnvironments()
        model = TerminalWindowModel.opened(sessions, Store.environments().environments.map(\.name))
        onSettingsChanged?()
        draw()
        guard !note.isEmpty else { return }
        openOfficeOrSettings(note)
    }

    private func openOfficeOrSettings(_ note: String) {
        if officeFolders.isEmpty {
            openSettings(at: nil).showNoteOnFirstEnvironment(note)
        } else {
            openOffice(at: OfficePlace(.plan))
            office?.notice = note
        }
    }

    /// The field somebody types in now, or nil. A text that can only be selected is no field.
    private var openField: OpenField? {
        guard let text = window?.firstResponder as? NSText, text.isEditable else { return nil }
        return OpenField(empty: text.string.isEmpty)
    }

    /// The pairs of the keys line while the settings are open.
    var settingsKeys: [KeyAction] { settings?.line(openField) ?? [] }

    /// A key while the settings are open: the page takes its own, and Esc closes them.
    func settingsKey(_ event: NSEvent) -> Bool {
        guard let settings, paletteCover == nil else { return false }
        return settings.keyDown(event, openField)
    }

    /// The gear opens the settings and closes them again.
    func toggleSettings() {
        // The first run has nothing behind it to go back to: Finish is the way out (D-394).
        if settings?.firstRun == true { return }

        if settings == nil {
            openSettings(at: nil)
        } else {
            closeSettings()
        }
    }

    /// The panel over the list and the terminal, under the title bar.
    func buildSettingsPanel() {
        guard let state = settings, let window, let root = window.contentView, let bar, let keysHost else { return }
        settingsCover?.removeFromSuperview()

        let panel = zoomed(SettingsPanelView(state: state, listWidth: Self.listWidth))
        panel.translatesAutoresizingMaskIntoConstraints = false
        root.addSubview(panel, positioned: .below, relativeTo: bar)
        NSLayoutConstraint.activate([
            panel.leadingAnchor.constraint(equalTo: root.leadingAnchor),
            panel.trailingAnchor.constraint(equalTo: root.trailingAnchor),
            panel.topAnchor.constraint(equalTo: bar.bottomAnchor),
            panel.bottomAnchor.constraint(equalTo: keysHost.topAnchor),
        ])
        settingsCover = panel
        self.state.settingsOpen = true
        self.state.openedSettings = state
        self.state.firstRun = state.firstRun
        placeColumn(slide: false)
        placeWork(slide: false)

        // The keys go to the panel, so no key reaches a terminal under it; a field that takes or leaves
        // the keyboard changes the line.
        window.makeFirstResponder(panel.host)
        fieldWatch = window.observe(\.firstResponder) { [weak self] _, _ in
            DispatchQueue.main.async { self?.showKeys() }
        }
        showKeys()
    }
}
