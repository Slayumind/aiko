import AikoKit
import AppKit
import UserNotifications

/// What the sessions do (D-352, D-360, D-364, D-409): the title Claude Code sets, its last hook
/// event and what the person typed make the mark and the second line of a row; the counts go to
/// the menu bar icon, the island and the Dock, and a session that starts to wait plays the sound.
/// The twin of the same part of TerminalHost.cs.
extension TerminalHost {
    /// Milliseconds since 1970, as the events count time.
    static var nowMs: Int64 { Int64(Date().timeIntervalSince1970 * 1000) }

    func wirePulse() {
        events.changed = { [weak self] id, event in self?.eventCame(id, event) }
    }

    /// Claude Code set its title. The turning mark changes every second while a turn goes on, so
    /// the list is drawn only when working or the name changed.
    func titleCame(_ id: String, _ text: String) {
        let agent = sessions.find(id).map(Self.agentOf) ?? AgentCatalog.claude
        guard let title = ClaudeTitle.parse(text, agent), titles[id] != title else { return }
        // A turn that ended may have moved the limit, also before the hooks are reviewed.
        if titles[id]?.working == true, !title.working {
            readLimits(of: id)
        }
        titles[id] = title
        if title.name != ClaudeTitle.defaultName {
            let titled = sessions.titled(id, title.name)
            if titled != sessions {
                sessions = titled
                save()
            }
        }
        draw()
    }

    /// Codex has no hook for a turn that ended on the limit, only its file: the row of the session then
    /// says it stopped on the limit, as with Claude Code. A hook that came within seconds after the
    /// record, as Stop, is the same end. The twin of TerminalHost.EndsOnTheLimit.
    func endsOnTheLimit() {
        for session in sessions.sessions where session.kind == .agent && terminals[session.id] != nil {
            guard let end = agentLimits.endOf(session.resumeId) else { continue }
            let at = Int64(end.timeIntervalSince1970 * 1000)
            if let last = lastEvents[session.id], last.kind == .outOfLimit || last.at >= at + 10_000 { continue }
            lastEvents[session.id] = TerminalEvent(kind: .outOfLimit, detail: "", at: at)
        }
    }

    private func eventCame(_ id: String, _ event: TerminalEvent) {
        guard terminals[id] != nil else { return }
        lastEvents[id] = event
        hooksRan(id)
        readLimits(of: id)
        followConversation(id, event.conversation)
        draw()
    }

    /// /clear moved the session to a new conversation: the next start comes back to that one.
    func followConversation(_ id: String, _ conversation: String) {
        let moved = sessions.moveToConversation(id, conversation)
        if moved != sessions {
            sessions = moved
            save()
        }
    }

    /// The person typed into the session: a question it asked is answered.
    func typed(_ id: String) {
        let waiting = live(id)?.activity == .waiting
        answeredAt[id] = Self.nowMs
        hooksMayBeTrusted(id)
        if waiting {
            draw()
        }
    }

    func forgetPulse(_ id: String) {
        titles[id] = nil
        lastEvents[id] = nil
        seenAt[id] = nil
        answeredAt[id] = nil
        activities[id] = nil
        exitedAt[id] = nil
        events.forget(id)
        guardAsks.forget(id)
        forgetHooks(id)
    }

    func live(_ id: String) -> LiveTerminal? {
        if let made = liveForCheck[id] {
            return made
        }
        if exitedAt[id] != nil {
            return LiveTerminal(activity: .exited, line: "")
        }
        guard terminals[id] != nil else { return nil }

        // A question of the guard holds the session until it is answered or expires: typing into
        // the terminal does not answer it, and the hook of the command that waits comes after it.
        if let ask = guardAsks.of(id) {
            let event = TerminalEvent(kind: .asksPermission, detail: TerminalEvent.short(ask.command), at: ask.askedAt)
            var waiting = LiveTerminal(activity: .waiting, line: Self.eventLine(event))
            waiting.since = ask.askedAt / 1000
            return waiting
        }

        // An agent that waits for the review of the hooks waits for the person.
        if hooksAsk[id] == .asking {
            return LiveTerminal(activity: .waiting, line: "")
        }

        let last = lastEvents[id]
        let activity = TerminalPulse.of(titles[id], last, seenAt: seenAt[id] ?? 0, answeredAt: answeredAt[id] ?? 0)
        // The end of a turn says nothing the mark does not: the line shows the time again.
        var live = LiveTerminal(activity: activity, line: TerminalPulse.says(activity, last).map(Self.eventLine) ?? "")
        // The time at the right of a row counts from the event that made the session wait (D-557).
        live.since = (last?.at ?? 0) / 1000
        return live
    }

    /// The second line of a row (D-352): what the session did last, in the words of the person.
    static func eventLine(_ last: TerminalEvent) -> String {
        let format: String = switch last.kind {
        case .thinking: Strings.terminalEventThinking
        case .reading: Strings.terminalEventReading
        case .editing: Strings.terminalEventEditing
        case .running: Strings.terminalEventRunning
        case .searching: Strings.terminalEventSearching
        case .browsing: Strings.terminalEventBrowsing
        case .delegating: Strings.terminalEventDelegating
        case .using: Strings.terminalEventUsing
        case .asksPermission: Strings.terminalEventAsksPermission
        case .asksQuestion: Strings.terminalEventAsksQuestion
        case .failed: Strings.terminalEventFailed
        default: Strings.terminalEventOutOfLimit
        }

        // A format without its detail drops the colon too: "running" rather than "running: ".
        return !last.detail.isEmpty || !format.contains("{0}")
            ? Strings.format(format, last.detail)
            : format.replacingOccurrences(of: ": {0}", with: "").replacingOccurrences(of: " {0}", with: "")
    }

    /// The open session in a window in focus is seen: a turn that ends there is no news.
    func markSeen() {
        guard let window, window.isVisible, window.isKeyWindow, !window.isMiniaturized,
              let open = model.session(sessions) else { return }
        seenAt[open.id] = Self.nowMs
    }

    /// What changed in the sessions since the last drawing: the counts, and the sound of the sign a
    /// session came to (D-409, D-584). Everything that changes a session draws the window, so this is
    /// the one place to look.
    func notice() {
        let counts = SessionCounts.of(Set(terminals.keys).union(liveForCheck.keys).compactMap { id in counted(id).map { (id: id, activity: $0) } })
        if counts != sessionCounts {
            sessionCounts = counts
            showDockBadge(counts.badge)
            onSessionsChanged?(counts)
        }

        var signs: [StateSign?] = []
        let sound = Store.settings().notifySound
        let inFocus = window?.isKeyWindow == true && window?.isVisible == true
        let open = model.session(sessions)?.id
        for id in terminals.keys {
            guard let now = live(id)?.activity else { continue }
            let before = activities[id]
            activities[id] = now
            signs.append(Notices.soundOf(before, now, sound: sound, inFocus: inFocus, open: id == open))
        }
        if let loudest = Notices.loudest(signs) {
            onSound?(loudest)
        }
    }

    /// What a session counts as: a stop the person has seen since is no longer news.
    private func counted(_ id: String) -> TerminalActivity? {
        let activity = live(id)?.activity
        if activity == .exited, !SessionCounts.stoppedIsNews(stoppedAt: exitedAt[id] ?? 0, seenAt: seenAt[id] ?? 0) {
            return .idle
        }
        return activity
    }

    /// The number on the icon in the Dock while the window is open, as on the button of the taskbar
    /// (D-425). macOS shows it only for an app allowed to badge its icon, so the first sign asks
    /// (D-426); the colour is the one of the system, the number is of all who wait (D-584).
    private func showDockBadge(_ badge: SessionBadge) {
        let label = badge.kind == .none ? nil : badge.text
        if label != nil && !changingNothing && !askedToBadge {
            askedToBadge = true
            UNUserNotificationCenter.current().requestAuthorization(options: [.badge]) { _, _ in }
        }
        NSApp.dockTile.badgeLabel = label
    }

    /// A click on the mark of "waits" on the island: the window comes forward on its session.
    func openSession(_ id: String) {
        show()
        guard let session = sessions.find(id) else { return }
        model = model.toEnvironment(session.environment, sessions).toSession(id, sessions)
        draw()
    }
}
