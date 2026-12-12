import Foundation

/// What a pair of the keys line of a card or release window does. The twin of DocumentAction in
/// DocumentKeys.cs.
public enum DocumentAction: String, Sendable, Equatable {
    /// Starts a session for the card or the release, or goes to the one linked to it.
    case session = "Session"
    /// Ticks or unticks the current item of the checklist, or the current criterion.
    case tick = "Tick"
    case done = "Done"
    case undone = "Undone"
    /// Ships a release, or marks a goal reached.
    case ship = "Ship"
    /// Opens the deck of a shipped release.
    case deck = "Deck"
    /// Moves the card to the archive, from where the search brings it back (D-555).
    case archive = "Archive"
    /// Asks with the red strip before a delete.
    case delete = "Delete"
    /// The answer to the strip, held for two seconds.
    case deleteForever = "DeleteForever"
    /// Takes the strip away.
    case cancel = "Cancel"
    case close = "Close"
}

/// One pair of the keys line and what it does. A closed pair says how much is left and does
/// nothing yet.
public struct DocumentKey: Sendable, Equatable {
    public let pair: KeyPair
    public let action: DocumentAction

    public init(_ pair: KeyPair, _ action: DocumentAction) {
        self.pair = pair
        self.action = action
    }

    public var open: Bool { pair.tone != .closed }
}

/// What the keys line of a card window needs to know. The twin of CardWindowState.
public struct CardWindowState: Sendable, Equatable {
    public let items: Int
    public let open: Int
    public let done: Bool
    public let inSession: Bool
    public let deleting: Bool

    public init(items: Int, open: Int, done: Bool, inSession: Bool, deleting: Bool) {
        self.items = items
        self.open = open
        self.done = done
        self.inSession = inSession
        self.deleting = deleting
    }
}

/// The same for a release or a goal. The twin of ReleaseWindowState.
public struct ReleaseWindowState: Sendable, Equatable {
    public let criteria: Int
    public let open: Int
    public let shipped: Bool
    public let goal: Bool
    public let inSession: Bool
    public let deleting: Bool

    public init(criteria: Int, open: Int, shipped: Bool, goal: Bool, inSession: Bool, deleting: Bool) {
        self.criteria = criteria
        self.open = open
        self.shipped = shipped
        self.goal = goal
        self.inSession = inSession
        self.deleting = deleting
    }
}

/// The keys line of the card and release windows (mock-cw2, mock-rw2, D-553) and the words of
/// their red strip. Rows: spec/cases/document-keys. The twin of DocumentKeys.cs.
public enum DocumentKeys {
    /// "Enter session" … "Esc close". A done card can only go back ("D not done") or go to the
    /// archive. Done waits for the whole checklist and says how many items are open.
    public static func card(_ card: CardWindowState) -> [DocumentKey] {
        if card.deleting {
            return asking
        }

        var keys = [sessionKey(card.inSession)]
        if card.done {
            keys.append(DocumentKey(KeyPair(InputMap.key(.done), Strings.keysUndone), .undone))
        } else {
            if card.items > 0 {
                keys.append(DocumentKey(KeyPair(InputMap.key(.tick), Strings.keysItem), .tick))
            }

            keys.append(DocumentKey(waiting(InputMap.key(.done), Strings.keysDone, card.open), .done))
        }

        keys.append(archiveKey)
        keys.append(DocumentKey(KeyPairs.delete, .delete))
        keys.append(closeKey)
        return keys
    }

    /// "C comment" at the head of the comments once there are some; before, the empty list says C
    /// itself. The keys line has no room for it in a window of 640. The twin of CommentPair.
    public static func commentPair(_ comments: Int) -> KeyPair? {
        comments > 0 ? KeyPair(InputMap.key(.comment), Strings.keysComment) : nil
    }

    /// "Enter session" … "Esc close". Ship waits for every criterion (D-515); a shipped release
    /// only opens its deck.
    public static func release(_ release: ReleaseWindowState) -> [DocumentKey] {
        if release.deleting {
            return asking
        }

        if release.shipped {
            return [DocumentKey(KeyPair(InputMap.key(.open), Strings.keysDeck), .deck), closeKey]
        }

        var keys = [sessionKey(release.inSession)]
        if release.criteria > 0 {
            keys.append(DocumentKey(KeyPair(InputMap.key(.tick), Strings.keysCriterion), .tick))
        }

        // Ship is held, as a delete is, but green: a decision, not a danger (D-591).
        let ship = release.goal ? Strings.keysReach : Strings.keysShip
        keys.append(DocumentKey(release.open > 0 ? KeyPairs.closed(InputMap.key(.hold), ship, left: release.open) : KeyPairs.held(ship, tone: .ready), .ship))
        keys.append(DocumentKey(KeyPairs.delete, .delete))
        keys.append(closeKey)
        return keys
    }

    /// The action of a key pressed in the window: "Enter", "Space", "D", "S", "A", "Del" or "Esc". A
    /// held pair answers to its key too ("Enter 2s"). Nil when the line has no open pair for it.
    public static func actionOf(_ keys: [DocumentKey], _ key: String) -> DocumentAction? {
        keys.first { $0.open && ($0.pair.key == key || ($0.pair.holds && $0.pair.key.hasPrefix(key + " "))) }?.action
    }

    /// The words of the red strip before a card goes: {0} stays for the name, drawn in ink.
    public static var cardDeleteWords: String { Strings.officeCardDeleteStrip }

    /// The words of the red strip before a release or a goal goes: what goes with it, and the
    /// cards that stay in the deck without it (D-515). {0} stays for the name.
    public static func releaseDeleteWords(criteria: Int, cards: Int, goal: Bool) -> String {
        let name = criteria > 0
            ? Strings.format(
                goal ? Strings.officeGoalDeleteStrip : Strings.officeReleaseDeleteStrip,
                "{0}",
                counted(criteria, Strings.officeCriteriaOne, Strings.officeCriteriaFew, Strings.officeCriteriaMany))
            : goal ? Strings.officeGoalDeleteStripBare : Strings.officeReleaseDeleteStripBare
        if cards <= 0 {
            return name
        }

        let stay = Strings.format(
            form(cards, Strings.officeStayOne, Strings.officeStayFew, Strings.officeStayMany),
            cards,
            goal ? Strings.officeWithoutGoal : Strings.officeWithoutRelease)
        return name + " " + stay
    }

    /// A name in the quotes of the language: «Winter Route».
    public static func quoted(_ name: String) -> String {
        Strings.format(Strings.officeQuoted, name)
    }

    /// The session that works on a card or a release: its environment and how long it has worked
    /// on it, "Aiko · 12 m".
    public static func session(_ environment: String, _ running: TimeInterval) -> String {
        environment + " · " + CardText.span(running)
    }

    private static var asking: [DocumentKey] {
        [DocumentKey(KeyPairs.holdToDelete, .deleteForever), DocumentKey(KeyPairs.cancel, .cancel)]
    }

    private static var archiveKey: DocumentKey { DocumentKey(KeyPair(InputMap.key(.archive), Strings.keysArchive), .archive) }

    private static var closeKey: DocumentKey { DocumentKey(KeyPair(InputMap.key(.back), Strings.keysClose), .close) }

    /// "Enter to session" when a session works on it already: the key goes there instead of
    /// starting a second one.
    private static func sessionKey(_ inSession: Bool) -> DocumentKey {
        DocumentKey(KeyPair(InputMap.key(.open), inSession ? Strings.keysToSession : Strings.keysSession), .session)
    }

    /// Ready when nothing is left, otherwise closed with the count: "D done · 4 more".
    private static func waiting(_ key: String, _ verb: String, _ left: Int) -> KeyPair {
        left > 0 ? KeyPairs.closed(key, verb, left: left) : KeyPair(key, verb, tone: .ready)
    }

    private static func counted(_ count: Int, _ one: String, _ few: String, _ many: String) -> String {
        Strings.format(form(count, one, few, many), count)
    }

    private static func form(_ count: Int, _ one: String, _ few: String, _ many: String) -> String {
        switch CountForm.inLanguage(Int64(count)) {
        case .one: return one
        case .few: return few
        case .many: return many
        }
    }
}
