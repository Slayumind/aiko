import AikoKit
import AppKit

/// The question of the guard in the window (D-594): which one the open session waits on, and the
/// keys that answer it. The twin of the guard parts of TerminalPanel.Guard.cs and TerminalHost.cs.
extension TerminalHost {
    /// The room between the frame of the terminal and the strip, before the zoom.
    private static let guardGap: CGFloat = 14

    func wireGuard() {
        guardAsks.changed = { [weak self] in self?.draw() }
    }

    func guardGrew(_ height: CGFloat) {
        guardHeight = height
        placeGuard()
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
        let shown = (state.problemStrip != nil || state.guardStrip != nil || state.hooksStrip != nil) && state.stage == .none
        guardView?.isHidden = !shown
        guardTop?.constant = shown ? Self.guardGap * zoom : 0
        guardRoom?.constant = shown ? (guardHeight * zoom).rounded(.up) : 0
    }

    /// Y, Cmd+Y and N answer while the question holds the keys; Esc gives them back to the terminal
    /// and the question stays. They are the question's wherever the keyboard of the window is.
    func guardKey(_ event: NSEvent) -> Bool {
        guard guardHolds, state.guardStrip != nil, state.stage == .none, settings == nil, office == nil, paletteCover == nil,
              let name = KeyNames.of(event),
              let action = InputMap.actionOf(name, [.allowOnce, .allowSession, .refuse, .back]) else { return false }
        answerGuard(action)
        return true
    }

    /// A key or a pair of the keys line answered the question of the open session.
    func answerGuard(_ action: InputAction) {
        guard let session = model.session(sessions) else { return }
        guardHolds = false
        switch action {
        case .allowOnce: guardAsks.answer(session.id, allow: true)
        case .allowSession: guardAsks.answer(session.id, allow: true, forSession: true)
        case .refuse: guardAsks.answer(session.id, allow: false)
        default: focusOpenTerminal()
        }
    }
}
