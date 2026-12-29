import AikoKit
import AppKit

/// The review of the hooks of Aiko in an agent that asks for it (D-649). Aiko does not read the files
/// of the agent: the agent says itself whether the person let them run (AgentHooks), and so does the
/// first hook that comes from a session. The list of sessions keeps that for the folder of the account.
///
/// The twin of TerminalHost.Hooks.cs and of the keys in TerminalPanel.Hooks.cs.
extension TerminalHost {
    /// The hooks stay quiet this long after the last key before the agent is asked again.
    private static let afterKeys: Duration = .seconds(1)

    /// A session starts. With hooks that never ran in this folder the agent is asked first, so a
    /// person who let them run sees no strip.
    func askHooks(_ id: String, _ review: HooksAbout) {
        hooksAbout[id] = review
        hooksAsk[id] = HooksAsk.none
        if sessions.asksHooks(review.account, review.text) {
            checkHooks(id, after: .zero, orAsk: true)
        }
    }

    /// A hook came, so every session of that folder has nothing left to ask.
    func hooksRan(_ id: String) {
        guard let about = hooksAbout[id] else { return }
        let ran = sessions.hooksRan(about.account, about.text)
        if ran != sessions {
            sessions = ran
            save()
        }
        for (other, its) in hooksAbout where its.account == about.account && its.text == about.text {
            hooksAsk[other] = HooksAsk.none
        }
    }

    /// The person may have let the hooks run in the agent just now: the strip goes without a message.
    func hooksMayBeTrusted(_ id: String) {
        if hooksAsk[id] == .asking || hooksAsk[id] == .opened {
            checkHooks(id, after: Self.afterKeys, orAsk: false)
        }
    }

    private func checkHooks(_ id: String, after wait: Duration, orAsk: Bool) {
        hooksChecks[id]?.cancel()
        hooksChecks[id] = Task { @MainActor [weak self] in
            try? await Task.sleep(for: wait)
            guard !Task.isCancelled, let about = self?.hooksAbout[id] else { return }
            let trusted = await AgentHooks.trusted(
                about.agent, account: about.account, folder: about.folder, hooks: about.arguments)
            guard !Task.isCancelled, let self, !self.quitting, self.terminals[id] != nil,
                  self.sessions.asksHooks(about.account, about.text) else { return }
            if trusted {
                self.hooksRan(id)
            } else if orAsk {
                self.hooksAsk[id] = .asking
            } else {
                return
            }
            self.draw()
        }
    }

    func forgetHooks(_ id: String) {
        hooksChecks.removeValue(forKey: id)?.cancel()
        hooksAbout[id] = nil
        hooksAsk[id] = nil
    }

    /// The strip of the open session, by where its review stands. It holds the keys from the moment it
    /// comes until Enter or Esc.
    func showHooks(for session: TerminalSession?) {
        let ask = session.flatMap { hooksAsk[$0.id] } ?? .none
        let strip = session.flatMap { ask == .none ? nil : HooksStrip(session: $0.id, ask: ask, agent: Self.agentOf($0).name) }
        if strip != state.hooksStrip {
            state.hooksStrip = strip
            hooksHold = ask == .asking
        }
    }

    /// Enter and Esc answer the strip while it holds the keys, before the terminal sees them.
    func hooksKey(_ event: NSEvent) -> Bool {
        guard hooksHold, state.hooksStrip != nil, state.guardStrip == nil, state.stage == .none, settings == nil,
              office == nil, paletteCover == nil, let name = KeyNames.of(event),
              let action = InputMap.actionOf(name, [.open, .back]) else { return false }
        answerHooks(show: action == .open)
        return true
    }

    /// Aiko never presses Enter in the agent: in a new folder it may be asking something else.
    func answerHooks(show: Bool) {
        guard let session = model.session(sessions) else { return }
        hooksHold = false
        hooksAsk[session.id] = show ? .opened : .later
        if show {
            openTerminal()?.send(txt: HooksWords.command)
        }
        draw()
    }

    static func agentOf(_ session: TerminalSession) -> AgentDescription {
        AgentCatalog.find(session.agent) ?? AgentCatalog.claude
    }

    /// The agent that runs in the session; nil for a shell.
    static func agentIn(_ session: TerminalSession) -> AgentDescription? {
        session.kind == .shell ? nil : agentOf(session)
    }
}

/// What the review of one session is about: the agent, the folder of its account, the folder it runs
/// in and the arguments that bring the hooks.
struct HooksAbout {
    let agent: AgentDescription
    let account: String
    let folder: String
    let arguments: [String]

    var text: String { arguments.joined(separator: "\n") }
}
