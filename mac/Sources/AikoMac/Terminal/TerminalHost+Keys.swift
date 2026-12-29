import AikoKit
import AppKit
import SwiftTerm

/// The keys of the window, the twin of TerminalHost.Keys.cs: the core's table says what a key does
/// (TerminalKeys), this part does it. On the Mac the key of Aiko is Cmd where Windows has Ctrl
/// (D-425); copy and paste stay with the terminal and the Edit menu, as in every Mac app.
extension TerminalHost {
    /// Listens to the keys while the window is the key window. A key the table does not take goes on
    /// to the terminal or the field that has it.
    func watchKeys() {
        guard keyWatch == nil else { return }
        keyWatch = NSEvent.addLocalMonitorForEvents(matching: [.keyDown, .keyUp]) { [weak self] event in
            let taken = MainActor.assumeIsolated { () -> Bool in
                guard let self, event.window === self.window else { return false }
                return event.type == .keyUp ? self.keyReleased(event) : self.keyDown(event)
            }
            return taken ? nil : event
        }
    }

    /// The questions first, then the page in place of a terminal, the Office, and the window.
    func keyDown(_ event: NSEvent) -> Bool {
        guardKey(event) || questionKey(event) || hooksKey(event) || closingKey(event) || settingsKey(event) || mainKey(event) || officeKey(event) || workKey(event) || renameKey(event) || keyPressed(event)
    }

    /// A key while a question before a delete or a close is open (OpenQuestion): the held key and Esc
    /// answer it, the keys of macOS keep their way, and every other key changes nothing.
    private func questionKey(_ event: NSEvent) -> Bool {
        guard OpenQuestion.holds(window) else { return false }
        // A dictation that goes on is stopped with its key also now; a new one waits.
        if voice?.listens == true, KeyNames.of(event) == InputMap.key(.dictate) {
            editor.pressVoice()
            return true
        }
        guard OpenQuestion.passes(event) else {
            OpenQuestion.show(in: window)
            return true
        }
        guard OpenQuestion.answers(KeyNames.of(event)) else { return false }

        // A field with the caret gives the keys up: Space and Esc would be letters there.
        if window?.firstResponder is NSText {
            window?.makeFirstResponder(state.workPage?.deleting == true ? workView : nil)
        }
        _ = closingKey(event) || settingsKey(event) || mainKey(event) || officeKey(event) || workKey(event)
        return true
    }

    /// A key while a page stands in place of a terminal, or its program ended: its pair runs (D-609).
    private func mainKey(_ event: NSEvent) -> Bool {
        guard office == nil, settings == nil, paletteCover == nil, !(window?.firstResponder is NSText) else { return false }
        return KeyActions.press(event, in: state.mainActions)
    }

    /// The end of a hold: of closing a session or of stopping them all.
    func keyReleased(_ event: NSEvent) -> Bool {
        if state.closing != nil, KeyNames.of(event) == InputMap.key(.hold) {
            state.closeHold.release()
            return true
        }
        if settings?.keys.keyUp(event) == true || officeKeyUp(event) || workKeyUp(event) { return true }
        return office == nil && settings == nil && KeyActions.release(event, in: state.mainActions)
    }

    /// A key without Cmd that the window takes before the program: F2 (D-557), unless the program needs it.
    private func renameKey(_ event: NSEvent) -> Bool {
        guard office == nil, paletteCover == nil, let name = KeyNames.of(event),
              TerminalKeys.plain(name, keyState(of: name)) == .rename else { return false }
        startRename(model.sessionId)
        return true
    }

    /// A key pressed with Cmd (and Shift), as if the person did it: for --try-terminal.
    func pressForCheck(_ keyCode: UInt16, shift: Bool) -> Bool {
        var flags: NSEvent.ModifierFlags = [.command]
        if shift { flags.insert(.shift) }
        guard let event = NSEvent.keyEvent(
            with: .keyDown, location: .zero, modifierFlags: flags, timestamp: 0,
            windowNumber: window?.windowNumber ?? 0, context: nil, characters: "", charactersIgnoringModifiers: "",
            isARepeat: false, keyCode: keyCode) else { return false }
        return keyPressed(event)
    }

    /// True when the key was taken.
    private func keyPressed(_ event: NSEvent) -> Bool {
        let flags = event.modifierFlags.intersection(.deviceIndependentFlagsMask)
        let shift = flags.contains(.shift)

        // Cmd+Tab belongs to macOS, so the next session is Ctrl+Tab, as the tabs of Safari are.
        if flags.contains(.control), !flags.contains(.command), event.keyCode == 48 {
            return run(TerminalKeys.action("Tab", shift: shift, keyState()))
        }

        guard flags.contains(.command), !flags.contains(.control), !flags.contains(.option),
              let name = Self.keyName(event) else { return false }

        let action = TerminalKeys.action(name, shift: shift, keyState())
        return run(action)
    }

    private func keyState(of key: String = "") -> TerminalKeyState {
        let inTerminal = window?.firstResponder is TerminalView
        let session = model.session(sessions)
        return TerminalKeyState(
            settingsOpen: settings != nil,
            claudeSession: session?.kind == .agent,
            inTerminal: inTerminal,
            hasSelection: false,
            agentsKey: session.map { $0.kind == .agent && Self.agentOf($0).ownKeys.contains(key) } ?? false,
            fullScreen: programHasScreen)
    }

    /// Does what the table said. Copy and paste go through the Edit menu, as in every Mac app: the
    /// terminal and the editor take a pasted picture or file there. The search in the output comes
    /// to the Mac with the blocks of the command line.
    private func run(_ action: TerminalKeyAction) -> Bool {
        switch action {
        case .toggleSettings:
            toggleSettings()
        case .zoomIn:
            zoom(WindowZoom.larger)
        case .zoomOut:
            zoom(WindowZoom.smaller)
        case .zoomReset:
            zoom { _ in WindowZoom.defaultZoom }
        case .newSession:
            pickFolderQuickly()
        case .palette:
            openConversationSearch()
        case .nextSession:
            goRound(1)
        case .previousSession:
            goRound(-1)
        case .compose:
            editor.compose()
        case .voice:
            // Voice always writes into the field of the open session (D-320).
            editor.pressVoice()
        case .find:
            return openFind()
        case .none, .copy, .paste:
            return false
        case .agents:
            toBranch(.agents)
        case .office:
            toBranch(.office)
        case .toggleList:
            toggleColumn()
        case .closeSession:
            askClose()
        case .rename:
            startRename(model.sessionId)
        }
        return true
    }

    /// The name of a key in the table of the core: a letter, a digit, Comma, Plus, Minus or Space.
    /// The place of the key decides, not the letter it types: with a Russian layout Cmd+Shift+T
    /// types a Cyrillic letter, and the key must still open a new session, as on Windows.
    static func keyName(_ event: NSEvent) -> String? {
        keyNames[event.keyCode]
    }

    /// The key codes of the ANSI layout that the table names.
    private static let keyNames: [UInt16: String] = [
        0: "A", 11: "B", 8: "C", 2: "D", 14: "E", 3: "F", 5: "G", 4: "H", 34: "I", 38: "J", 40: "K",
        37: "L", 46: "M", 45: "N", 31: "O", 35: "P", 12: "Q", 15: "R", 1: "S", 17: "T", 32: "U",
        9: "V", 13: "W", 7: "X", 16: "Y", 6: "Z",
        29: "0", 18: "1", 19: "2", 20: "3", 21: "4", 23: "5", 22: "6", 26: "7", 28: "8", 25: "9",
        43: "Comma", 24: "Plus", 69: "Plus", 27: "Minus", 78: "Minus", 82: "0", 49: "Space", 36: "Enter", 76: "Enter",
    ]

    private func goRound(_ step: Int) {
        let shown = Store.environments().environments.first { $0.name == model.environment }
        let next = model.toNeighbour(
            step, sessions, pinned: officeFolder(of: model.environment), bound: shown?.projectFolders ?? [])
        guard next.sessionId != nil, next != model else { return }
        model = next
        draw()
    }

    /// One step of the zoom, saved at once: the window and the terminal follow it.
    private func zoom(_ step: (Int) -> Int) {
        var settings = Store.settings()
        let next = step(WindowZoom.read(settings.windowZoom))
        guard next != settings.windowZoom else { return }
        settings.windowZoom = next
        Store.saveSettings(settings)
        applyZoom()
    }

    /// The font of the terminal at the zoom of the settings: as large as the text of the window, the
    /// twin of WindowZoom.TerminalPoints on Windows, which counts in the points of Windows.
    static func terminalFont() -> NSFont {
        Theme.monoFont(Theme.textBody * CGFloat(WindowZoom.scale(Store.settings().windowZoom)))
    }
}
