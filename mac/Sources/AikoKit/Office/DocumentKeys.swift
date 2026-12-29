import Foundation

/// What a pair of the keys line of a card or release window does. The twin of DocumentAction in
/// DocumentKeys.cs.
public enum DocumentAction: String, Sendable, Equatable {
    /// Starts a session for the card or the release, or goes to the one linked to it.
    case session = "Session"
    /// Selects the neighbour row of the screen: the screen does it, not the page (D-585).
    case neighbor = "Neighbor"
    /// One step of the card or release along its row: the screen does it, as for a neighbour (D-588).
    case step = "Step"
    /// Opens the field of a new comment.
    case comment = "Comment"
    /// Copies the draft of the notes of a shipped release.
    case copyNotes = "CopyNotes"
    /// Puts the caret into the title.
    case edit = "Edit"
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
    /// The answer to the strip, Space held half a second (D-589).
    case deleteForever = "DeleteForever"
    /// Takes the strip away; in a new release or deck, closes it unmade.
    case cancel = "Cancel"
    /// Makes the new release or deck that is typed.
    case create = "Create"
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
    public let open: Int
    public let done: Bool
    public let inSession: Bool
    public let deleting: Bool

    public init(open: Int, done: Bool, inSession: Bool, deleting: Bool) {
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
    /// "Cmd+Enter to session", "↑↓ card", "Shift+←→ move", done, "C comment", "E edit", "A archive",
    /// "Del delete", "Esc clear" (D-588). A done card goes back ("D not done") and takes no step; its
    /// checklist stays as it was done. Done waits for the whole checklist and says how many items
    /// are open.
    public static func card(_ card: CardWindowState) -> [DocumentKey] {
        if card.deleting {
            return asking
        }

        var keys = [sessionKey(card.inSession), neighborKey(Strings.keysCard)]
        if card.done {
            keys.append(DocumentKey(KeyPair(InputMap.key(.done), Strings.keysUndone), .undone))
        } else {
            keys.append(stepKey)
            keys.append(DocumentKey(waiting(InputMap.key(.done), Strings.keysDone, card.open), .done))
        }

        keys.append(DocumentKey(KeyPair(InputMap.key(.comment), Strings.keysComment), .comment))
        keys.append(editKey)
        keys.append(archiveKey)
        keys.append(DocumentKey(KeyPairs.delete, .delete))
        keys.append(closeKey)
        return keys
    }

    /// "Cmd+Enter to session", "↑↓ release", "Shift+←→ move", ship, "E edit", "Del delete",
    /// "Esc clear". Ship waits for every criterion (D-515); a shipped release only opens its deck.
    public static func release(_ release: ReleaseWindowState) -> [DocumentKey] {
        if release.deleting {
            return asking
        }

        if release.shipped {
            // A goal of an area has no notes to write (D-591).
            let notes = release.goal ? [] : [DocumentKey(InputMap.pair(.copyNotes, Strings.keysNotes), .copyNotes)]
            return notes + [DocumentKey(KeyPair(InputMap.key(.open), Strings.keysDeck), .deck), closeKey]
        }

        // Ship is held, as a delete is, but green: a decision, not a danger (D-591).
        let ship = release.goal ? Strings.keysReach : Strings.keysShip
        return [
            sessionKey(release.inSession),
            neighborKey(release.goal ? Strings.keysGoal : Strings.keysRelease),
            stepKey,
            DocumentKey(release.open > 0 ? KeyPairs.closed(InputMap.key(.hold), ship, left: release.open) : KeyPairs.held(ship, tone: .ready), .ship),
            editKey,
            DocumentKey(KeyPairs.delete, .delete),
            closeKey,
        ]
    }

    /// A new release or deck before it is made: «Enter create · Esc cancel», create closed while
    /// it has no name (D-609).
    public static func draft(named: Bool) -> [DocumentKey] {
        [
            DocumentKey(KeyPair(InputMap.key(.open), Strings.keysCreate, tone: named ? .normal : .closed), .create),
            DocumentKey(KeyPairs.cancel, .cancel),
        ]
    }

    /// The action of a key pressed in the panel: "Cmd+Enter", "↑↓", "D", "C", "E", "Space", "A", "Del"
    /// or "Esc". A held pair answers to its key too ("Enter 2s"). Nil when the line has no open pair for it.
    public static func actionOf(_ keys: [DocumentKey], _ key: String) -> DocumentAction? {
        keys.first { $0.open && ($0.pair.key == key || ($0.pair.holds && $0.pair.key.hasPrefix(key + " "))) }?.action
    }

    /// A decision is read only: Esc is its one pair (D-644).
    public static var decision: [DocumentKey] { [closeKey] }

    /// The pairs of a page opened from the words of another one: Esc says it goes back (D-644).
    public static func followed(_ keys: [DocumentKey]) -> [DocumentKey] {
        keys.map { key in
            key.action == .close
                ? DocumentKey(KeyPair(key.pair.key, Strings.searchKeyBack, tone: key.pair.tone, holds: key.pair.holds), .close)
                : key
        }
    }

    /// The pairs of a release whole in the main zone (D-595): no list stands beside it, so there is no
    /// neighbour to step to, and Esc goes back.
    public static func whole(_ keys: [DocumentKey]) -> [DocumentKey] {
        followed(keys).filter { $0.action != .neighbor }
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

    private static var closeKey: DocumentKey { DocumentKey(KeyPair(InputMap.key(.back), Strings.planKeyClear), .close) }

    /// "Cmd+Enter to session", the same pair as on a screen with a card selected.
    private static func sessionKey(_ inSession: Bool) -> DocumentKey { DocumentKey(KeyPairs.toSession(inSession), .session) }

    /// "↑↓ card": the neighbour row of the screen, the same key as on the screen without a selection.
    private static func neighborKey(_ row: String) -> DocumentKey { DocumentKey(InputMap.pair(.pick, row), .neighbor) }

    /// "Shift+←→ move": one step along the row of horizons or of months (D-588).
    private static var stepKey: DocumentKey { DocumentKey(InputMap.pair(.step, Strings.keysStep), .step) }

    private static var editKey: DocumentKey { DocumentKey(KeyPair(InputMap.key(.edit), Strings.keysEdit), .edit) }

    /// Ready when nothing is left, otherwise closed with the count: "D done · 4 more".
    private static func waiting(_ key: String, _ verb: String, _ left: Int) -> KeyPair {
        left > 0 ? KeyPairs.closed(key, verb, left: left) : KeyPair(key, verb, tone: .ready)
    }

    private static func counted(_ count: Int, _ one: String, _ few: String, _ many: String) -> String {
        Strings.format(form(count, one, few, many), count)
    }

    /// The word under the count of cards in the summary of a ship: «карточек» (D-591).
    public static func shipCards(_ cards: Int) -> String {
        form(cards, Strings.officeShipCardsOne, Strings.officeShipCardsFew, Strings.officeShipCardsMany)
    }

    /// The words under the count of days: «дней · с 25 ноября»; from is the day already written.
    public static func shipDays(_ days: Int, from: String) -> String {
        Strings.format(form(days, Strings.officeShipDaysOne, Strings.officeShipDaysFew, Strings.officeShipDaysMany), from)
    }

    private static func form(_ count: Int, _ one: String, _ few: String, _ many: String) -> String {
        switch CountForm.inLanguage(Int64(count)) {
        case .one: return one
        case .few: return few
        case .many: return many
        }
    }
}
