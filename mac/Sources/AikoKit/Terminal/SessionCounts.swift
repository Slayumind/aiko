import Foundation

/// When a change of a session plays a sound, and which one (D-375, D-409, D-584). A sound is a class
/// of its own: each colour of the signs has one, and a session plays the sound of the sign it comes
/// to when that sign wants the person: ? asks you (yellow), ~ free (green), / stopped (red). Work
/// plays nothing, and a turn the person has seen is no news. Rows: spec/cases/notices. The twin of
/// Notices.cs.
public enum Notices {
    /// The sign whose sound a change plays, or nil for none. before is nil for a terminal seen for
    /// the first time. sound: the setting of the sound. inFocus: the terminal window is on screen and
    /// has the keyboard. open: the change is in the session open in it, which the person already sees.
    public static func soundOf(
        _ before: TerminalActivity?, _ now: TerminalActivity, sound: Bool, inFocus: Bool, open: Bool
    ) -> StateSign? {
        guard sound, [.waiting, .done, .exited].contains(now), before != now, !(inFocus && open) else { return nil }
        return StateSigns.ofSession(now)
    }

    /// The file of the sound of a colour, in the resources of the app; a quiet sign has none. A sign
    /// plays the sound of its colour, so a new sign of a colour has its sound with no new code.
    public static func fileOf(_ tone: SignTone) -> String? {
        switch tone {
        case .positive: return "free.wav"
        case .caution: return "asks.wav"
        case .critical: return "stopped.wav"
        case .quiet: return nil
        }
    }

    /// Many sessions changed at once: one sound plays, the one of the most important sign.
    public static func loudest(_ signs: [StateSign?]) -> StateSign? {
        StateSigns.mostImportant(signs.compactMap { $0 })
    }
}

/// The colour of the one sign on the menu bar icon and the Dock icon (D-409, D-584): the most
/// important state among the sessions that wait for the person.
public enum BadgeKind: String, Sendable, Equatable {
    case none
    /// Red: a session stopped by itself and was not opened yet. The most important.
    case stopped
    /// Orange: an agent asks the person something.
    case waiting
    /// Green: an agent ended its turn and is ready for more. The least important.
    case done
}

/// The one sign on the icon: one circle in the colour of the most important state, with the number
/// of all the sessions that wait for the person (D-584).
public struct SessionBadge: Sendable, Equatable {
    public let kind: BadgeKind
    public let count: Int

    public static let none = SessionBadge(kind: .none, count: 0)

    /// The highest number with its own text: two digits do not fit a small icon.
    public static let most = 9

    public init(kind: BadgeKind, count: Int) {
        self.kind = kind
        self.count = count
    }

    public var text: String {
        kind == .none ? "" : count > Self.most ? "\(Self.most)+" : "\(count)"
    }

    /// While somebody waits, the number takes the whole tray icon in place of the rings (Keyline,
    /// release Cyberlution). Rows: spec/cases/notices, "tray".
    public var fillsIcon: Bool { kind != .none }
}

/// One sign with how many sessions have it.
public struct SessionMark: Sendable, Equatable {
    public let sign: StateSign
    public let count: Int

    public init(_ sign: StateSign, _ count: Int) {
        self.sign = sign
        self.count = count
    }
}

/// How many sessions wait, ended a turn, stopped and work (D-364, D-409), and the waiting session a
/// click on the mark of the island opens. A count stays until the person opens the session, like an
/// unread chat in a messenger. Rows: spec/cases/notices. The twin of SessionCounts.cs.
public struct SessionCounts: Sendable, Equatable {
    public let working: Int
    public let waiting: Int
    public let done: Int
    public let stopped: Int
    public let firstWaiting: String?

    public static let none = SessionCounts(working: 0, waiting: 0, done: 0, stopped: 0, firstWaiting: nil)

    public init(working: Int, waiting: Int, done: Int, stopped: Int, firstWaiting: String?) {
        self.working = working
        self.waiting = waiting
        self.done = done
        self.stopped = stopped
        self.firstWaiting = firstWaiting
    }

    public var isEmpty: Bool { working == 0 && waiting == 0 && done == 0 && stopped == 0 }

    /// Every sign with its number, the most important first (D-584, D-587): / stopped, ? asks you,
    /// ~ free, then * works. Chips and the island draw them in this order and hide a zero.
    public var marks: [SessionMark] {
        [SessionMark(.asksYou, waiting), SessionMark(.yourTurn, done), SessionMark(.stopped, stopped)]
            .stableSorted { StateSigns.tone($0.sign) > StateSigns.tone($1.sign) }
            + [SessionMark(.working, working)]
    }

    /// One circle (D-584): its colour is the most important state, stopped, then asks, then ready
    /// for more; its number counts every session that waits for the person, of all three.
    public var badge: SessionBadge {
        if stopped > 0 { return SessionBadge(kind: .stopped, count: waiting + stopped + done) }
        if waiting > 0 { return SessionBadge(kind: .waiting, count: waiting + done) }
        if done > 0 { return SessionBadge(kind: .done, count: done) }
        return .none
    }

    /// The running terminals in the order of the list, with what each one does. A stopped session
    /// the person has seen since it stopped comes here as idle (stoppedIsNews).
    public static func of(_ terminals: [(id: String, activity: TerminalActivity)]) -> SessionCounts {
        var working = 0
        var waiting = 0
        var done = 0
        var stopped = 0
        var first: String?
        for (id, activity) in terminals {
            switch activity {
            case .working: working += 1
            case .waiting:
                waiting += 1
                if first == nil { first = id }
            case .done: done += 1
            case .exited: stopped += 1
            default: break
            }
        }

        return SessionCounts(working: working, waiting: waiting, done: done, stopped: stopped, firstWaiting: first)
    }

    /// A stop is news until the person sees the session after it. Both times in Unix milliseconds;
    /// a session seen in the same millisecond counts as seen.
    public static func stoppedIsNews(stoppedAt: Int64, seenAt: Int64) -> Bool {
        stoppedAt > seenAt
    }
}
