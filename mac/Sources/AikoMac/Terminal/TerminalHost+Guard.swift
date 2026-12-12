import AikoKit
import AppKit

/// The question of the guard in the window (D-594): which one the open session waits on, and the
/// keys that answer it. The twin of the guard parts of TerminalPanel.Guard.cs and TerminalHost.cs.
extension TerminalHost {
    /// The room between the frame of the terminal and the strip, before the zoom.
    private static let guardGap: CGFloat = 10

    func wireGuard() {
        guardAsks.changed = { [weak self] in self?.draw() }
        state.onGuardHeight = { [weak self] height in
            self?.guardHeight = height
            self?.placeGuard()
        }
    }

    /// The strip for the question of the open session, or none. A new question holds the keys from
    /// the moment it comes until it is answered or Esc gives them back.
    func showGuard(for session: TerminalSession?) {
        let ask = session.flatMap { guardAsks.of($0.id) }
        if ask?.id != state.guardStrip?.ask.id {
            guardHolds = ask != nil
        }
        let strip = ask.map { ask in
            GuardStrip(ask: ask, place: GuardWords.place(
                session?.environment ?? "", ask.folder, GuardAsks.branch(of: ask.folder)))
        }
        if strip != state.guardStrip {
            state.guardStrip = strip
        }
        placeGuard()
    }

    func placeGuard() {
        let shown = state.guardStrip != nil && state.stage == .none
        guardView?.isHidden = !shown
        guardTop?.constant = shown ? Self.guardGap * zoom : 0
        guardRoom?.constant = shown ? (guardHeight * zoom).rounded(.up) : 0
    }

    /// The keys of the question, in the one keys line at the bottom.
    static var guardKeys: String {
        SessionKeys.of(.guarding, hasSession: true, folded: false)
            .map { $0.pair.key + " " + $0.pair.verb }
            .joined(separator: " · ")
    }

    /// Y, Cmd+Y and N answer while the question holds the keys; Esc gives them back to the terminal
    /// and the question stays. They are the question's wherever the keyboard of the window is.
    func guardKey(_ event: NSEvent) -> Bool {
        guard guardHolds, state.guardStrip != nil, state.stage == .none, settings == nil, office == nil, paletteCover == nil,
              let name = Self.guardKeyName(event),
              let action = InputMap.actionOf(name, [.allowOnce, .allowSession, .refuse, .back]),
              let session = model.session(sessions) else { return false }

        guardHolds = false
        switch action {
        case .allowOnce: guardAsks.answer(session.id, allow: true)
        case .allowSession: guardAsks.answer(session.id, allow: true, forSession: true)
        case .refuse: guardAsks.answer(session.id, allow: false)
        default: focusOpenTerminal()
        }
        return true
    }

    /// The key as InputMap writes it: the place of the key decides, so Y answers with a Russian
    /// layout too. Nil with Shift, Option or Control: those are not keys of the question.
    private static func guardKeyName(_ event: NSEvent) -> String? {
        let flags = event.modifierFlags.intersection([.command, .shift, .option, .control])
        guard flags.isEmpty || flags == .command else { return nil }
        guard let key = event.keyCode == 53 ? "Esc" : keyName(event) else { return nil }
        return flags.isEmpty ? key : InputMap.mod + "+" + key
    }
}
