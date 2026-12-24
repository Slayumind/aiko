import Foundation

/// How a pair of the keys line looks (DESIGN, «Строка клавиш»). The twin of KeyTone in KeyPairs.cs.
public enum KeyTone: String, Sendable, Equatable {
    /// The key muted, the verb quiet.
    case normal = "Normal"
    /// The action is ready now: key and verb in ink.
    case ready = "Ready"
    /// The action cannot be done yet: the pair at 45 % and its verb says how much is left.
    case closed = "Closed"
    /// Delete and close: red always, so the danger shows before the press (D-552).
    case danger = "Danger"
}

/// One pair of the keys line at the bottom of a screen or a window: the key and one or two words
/// of what it does. A pair is also a button: a click does what the key does. A pair that holds
/// confirms only while the key or the mouse is held for half a second (HoldToConfirm, D-589).
public struct KeyPair: Sendable, Equatable {
    public let key: String
    public let verb: String
    public let tone: KeyTone
    public let holds: Bool

    public init(_ key: String, _ verb: String, tone: KeyTone = .normal, holds: Bool = false) {
        self.key = key
        self.verb = verb
        self.tone = tone
        self.holds = holds
    }
}

/// The pairs that come back on many screens, in the words of the strings. The twin of KeyPairs.cs.
public enum KeyPairs {
    /// "Cmd+Shift+K search": the one search of the window, in the Office and in a session (D-574).
    public static var search: KeyPair { KeyPair(InputMap.key(.search), Strings.keysSearch) }

    /// Whether a pair belongs to the window and not to its screen: the search and the fold of the
    /// column. They work on every screen, so the keys line keeps them at its right end, after the
    /// pairs of the screen, and they never come first.
    public static func ofWindow(_ pair: KeyPair) -> Bool {
        pair.key == InputMap.key(.search) || pair.key == InputMap.key(.togglePanel)
    }

    /// "Cmd+Enter to session" on a selected card or release, the same on every screen: running says
    /// that a session works on it already, and the key goes there in place of a second one.
    public static func toSession(_ running: Bool) -> KeyPair {
        KeyPair(InputMap.key(.toSession), running ? Strings.keysToSession : Strings.keysSession, tone: .ready)
    }

    /// The pair of the session first when a card or a release is selected: a nil session means
    /// nothing is selected that a session can work on.
    public static func sessionFirst(_ session: Bool?) -> [KeyPair] {
        session.map { [toSession($0)] } ?? []
    }

    /// "Esc cancel": the way out of a question.
    public static var cancel: KeyPair { KeyPair(InputMap.key(.back), Strings.keysCancel) }

    /// "Del delete": red always, it only opens the question.
    public static var delete: KeyPair { KeyPair(InputMap.key(.delete), Strings.keysDelete, tone: .danger) }

    /// "Space 0.5s delete forever": the answer to the red strip, held.
    public static var holdToDelete: KeyPair { held(Strings.keysDeleteForever) }

    /// "Space 0.5s close": the answer to "close?" on a session row, held (D-561).
    public static var holdToClose: KeyPair { held(Strings.keysClose) }

    /// A red pair that confirms only while Space is held: "Space 0.5s delete". The seconds are
    /// written in the way of the language, 0,5 in Russian.
    public static func held(_ verb: String, tone: KeyTone = .danger) -> KeyPair {
        KeyPair(Strings.format(Strings.keysHold, InputMap.key(.hold), seconds(HoldToConfirm.length)), verb, tone: tone, holds: true)
    }

    private static func seconds(_ length: TimeInterval) -> String {
        let whole = length.rounded() == length ? String(Int(length)) : String(format: "%.1f", locale: Locale(identifier: "en_US_POSIX"), length)
        return Strings.language == .russian ? whole.replacingOccurrences(of: ".", with: ",") : whole
    }

    /// A pair that is not open yet says how much is left: "D done · 4 more".
    public static func closed(_ key: String, _ verb: String, left: Int) -> KeyPair {
        KeyPair(key, Strings.format(Strings.keysMore, verb, left), tone: .closed)
    }
}
