import Foundation

/// Why the chosen session has no terminal (D-421): each one says so and offers its way out.
/// The twin of StartProblem in TerminalWindowModel.cs.
public enum StartProblem: String, Sendable, Equatable {
    /// Claude Code is not on this computer: start again once it is installed.
    case noClaude
    /// The folder of the session is gone from the disk: the session can only leave the list.
    case folderGone
    /// The system refused to start the program, with an error code in the log: start again.
    case failed
}

/// What the part of the window to the right of the list shows.
public enum MainView: Sendable, Equatable {
    /// The environment has no session in the list: one sentence and a button.
    case noSessions

    /// The real terminal of the chosen session (D-349).
    case terminal
}

/// What is chosen in the window of the terminal: the tab of an environment and a session of it
/// (D-292, D-293).
///
/// The twin of TerminalWindowModel.cs.
public struct TerminalWindowModel: Sendable, Equatable {
    public let environment: String
    public let sessionId: String?

    /// Cmd+B folded the list of sessions away: the terminal takes the whole width (D-558). Only
    /// this window remembers it; a new window opens with the list.
    public let listFolded: Bool

    public init(environment: String, sessionId: String?, listFolded: Bool = false) {
        self.environment = environment
        self.sessionId = sessionId
        self.listFolded = listFolded
    }

    /// Cmd+B: the list folds away, or comes back. The chosen session stays.
    public func toggledList() -> TerminalWindowModel {
        TerminalWindowModel(environment: environment, sessionId: sessionId, listFolded: !listFolded)
    }

    /// The environment the window stands on got another name; the session stays.
    public func renamed(_ environment: String) -> TerminalWindowModel { moved(environment, sessionId) }

    /// Another place in the window with the list as it is.
    private func moved(_ environment: String, _ sessionId: String?) -> TerminalWindowModel {
        TerminalWindowModel(environment: environment, sessionId: sessionId, listFolded: listFolded)
    }

    /// The window as it opens: on the session that was open last, or on the first environment.
    /// With no environment yet, as on the first run, it stands on none.
    public static func opened(_ sessions: TerminalSessions, _ environments: [String]) -> TerminalWindowModel {
        let last = sessions.lastId.flatMap { sessions.find($0) }
        let environment = last.map(\.environment).flatMap { environments.contains($0) ? $0 : nil } ?? environments.first ?? ""
        return TerminalWindowModel(environment: environment, sessionId: sessions.toOpen(environment)?.id)
    }

    /// A new window opens on the Plan of the Office while no session runs (D-549, D-607): there is
    /// no conversation to come back to, and the plan of the day is what the owner opens it for. Without an Office it opens on the sessions. A window opened
    /// for a screen of the Office or for the settings shows what was asked for.
    public static func opensOnOffice(running: Int, office: Bool, placeAsked: Bool) -> Bool {
        running == 0 && office && !placeAsked
    }

    public func view(_ sessions: TerminalSessions) -> MainView {
        session(sessions) != nil ? .terminal : .noSessions
    }

    /// The chosen session, when it is still in the list of the chosen environment.
    public func session(_ sessions: TerminalSessions) -> TerminalSession? {
        guard let id = sessionId, let session = sessions.find(id), !session.closed, session.environment == environment
        else {
            return nil
        }
        return session
    }

    /// Another tab.
    public func toEnvironment(_ name: String, _ sessions: TerminalSessions) -> TerminalWindowModel {
        name == environment ? self : moved(name, sessions.toOpen(name)?.id)
    }

    /// A click on a row. A session of another environment, a closed one or an unknown one changes nothing.
    public func toSession(_ id: String, _ sessions: TerminalSessions) -> TerminalWindowModel {
        guard let session = sessions.find(id), !session.closed, session.environment == environment else {
            return self
        }
        return moved(environment, id)
    }

    /// Ctrl+Tab and Ctrl+Shift+Tab (D-353): the next or the previous session of the environment in
    /// the order of the list, round at the ends. With no session chosen the first or the last.
    /// pinned is the folder the list shows first, the Office of the environment; bound are its
    /// project folders, as the list groups them.
    public func toNeighbour(
        _ step: Int, _ sessions: TerminalSessions, pinned: String? = nil, bound: [String] = []
    ) -> TerminalWindowModel {
        let order = sessions.groups(environment, pinned: pinned, bound: bound).flatMap(\.sessions).map(\.id)
        guard !order.isEmpty else {
            return self
        }

        let at = sessionId.flatMap { order.firstIndex(of: $0) }
        let next = at.map { (($0 + step) % order.count + order.count) % order.count } ?? (step > 0 ? 0 : order.count - 1)
        return moved(environment, order[next])
    }

    /// After the list has changed: a session was made, closed or the file was read again. The
    /// window stays on its session when it can; otherwise it takes the one the list opens on.
    public func after(_ sessions: TerminalSessions) -> TerminalWindowModel {
        session(sessions) != nil ? self : moved(environment, sessions.toOpen(environment)?.id)
    }
}
