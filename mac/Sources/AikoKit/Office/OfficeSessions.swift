import Foundation

/// The line at the terminal of a linked session: a release with done of all cards, or one card
/// without a release (release is nil, card is its number).
public struct SessionLine: Sendable, Equatable {
    public let deck: String
    public let release: Int?
    public let card: Int?
    public let name: String
    public let done: Int
    public let all: Int

    public init(_ deck: String, _ release: Int?, _ card: Int?, _ name: String, _ done: Int, _ all: Int) {
        self.deck = deck
        self.release = release
        self.card = card
        self.name = name
        self.done = done
        self.all = all
    }
}

/// What a session can work on: a card, or a release or a goal.
public enum WorkKind: Sendable {
    case card
    case release
}

/// The signs of the open sessions by their ids; a session that is not open has none.
public typealias SessionSigns = [String: StateSign]

/// Sessions of the terminal that work on a release, a goal, or one card without a release (D-497).
/// The card a session works on now is marked "now in session …", and a second session on the same
/// release does not take it (D-509).
public enum OfficeSessions {
    /// Links the session to the release of this card, or to the card itself when it has no release.
    /// The card becomes the one the session works on now, and work on it goes today: it comes last
    /// into Today (D-588). Over the daily norm the tool only warns (D-606).
    public static func linkToCard(_ office: OfficeData, _ session: String, _ number: Int, _ now: OfficeMoment) -> OfficeResult {
        guard let card = office.findCard(number), let deck = card.deck else {
            return .refused(office, .notFound)
        }

        if let holder = holderOf(office, number), holder.session != session {
            return .refused(office, .takenBySession)
        }

        return put(intoToday(office, number, now), SessionLink(session: session, deck: deck, release: card.release, card: number, since: now))
    }

    /// Whether linking this card would put one more card into Today: it is open and not there yet.
    public static func comesIntoToday(_ office: OfficeData, _ number: Int) -> Bool {
        guard let card = office.findCard(number) else { return false }
        return !card.done && card.when != .today
    }

    private static func intoToday(_ office: OfficeData, _ number: Int, _ now: OfficeMoment) -> OfficeData {
        comesIntoToday(office, number) ? OfficeCards.move(office, number, .today, now).office : office
    }

    public static func linkToRelease(_ office: OfficeData, _ session: String, _ release: Int, _ now: OfficeMoment) -> OfficeResult {
        guard let found = office.findRelease(release) else {
            return .refused(office, .notFound)
        }

        return put(office, SessionLink(session: session, deck: found.deck, release: release, since: now))
    }

    /// The session takes another card of its release to work on now; it comes into Today, as on a
    /// link (D-588).
    public static func take(_ office: OfficeData, _ session: String, _ number: Int, _ now: OfficeMoment) -> OfficeResult {
        guard let link = of(office, session), let card = office.findCard(number) else {
            return .refused(office, .notFound)
        }

        if let holder = holderOf(office, number), holder.session != session {
            return .refused(office, .takenBySession)
        }

        if let release = link.release, card.release != release {
            return .refused(office, .otherDeck)
        }

        return put(intoToday(office, number, now), link.with { $0.card = number })
    }

    /// The link follows the work (D-548): a change in the checklist of an open card of the session's
    /// release makes it the card of now, so the start text after a compaction names the right card.
    /// A done card, a card of another release, a card another session holds and a link to one card
    /// without a release leave the links as they are. A comment does not move the link: the agent
    /// writes one on the card it leaves.
    public static func follow(_ office: OfficeData, _ session: String, _ number: Int) -> OfficeData {
        guard let link = of(office, session), let release = link.release,
              let card = office.findCard(number), !card.done, card.release == release
        else {
            return office
        }

        if let holder = holderOf(office, number), holder.session != session {
            return office
        }

        return office.with { $0.sessions = office.sessions.map { $0.session == session ? link.with { $0.card = number } : $0 } }
    }

    /// The cross at the terminal: the session goes on, the cards stay as they are.
    public static func unlink(_ office: OfficeData, _ session: String) -> OfficeData {
        office.with { $0.sessions.removeAll { $0.session == session } }
    }

    /// Links of sessions that are no longer open go away when the window counts its sessions.
    public static func keepOnly(_ office: OfficeData, _ openSessions: Set<String>) -> OfficeData {
        office.with { $0.sessions = office.sessions.filter { openSessions.contains($0.session) } }
    }

    public static func of(_ office: OfficeData, _ session: String) -> SessionLink? {
        office.sessions.first { $0.session == session }
    }

    /// The session that works on this card now, if any.
    public static func holderOf(_ office: OfficeData, _ number: Int) -> SessionLink? {
        office.sessions.first { $0.card == number }
    }

    /// The open session that works on a card or a release, the one place that answers it for every
    /// screen: Cmd+Enter goes to it in place of starting a second one, and its sign stands on the
    /// row. A card has the session that holds it now (D-509); a release has the first of its open
    /// sessions, also one linked to a card of it only, as the office_session_link tool links. isOpen
    /// leaves out the links of sessions that are no longer open. Cases: spec/cases/office-sessions,
    /// "holder".
    public static func holder(_ office: OfficeData, _ kind: WorkKind, _ number: Int, _ isOpen: (String) -> Bool) -> SessionLink? {
        switch kind {
        case .card:
            return office.sessions.first { $0.card == number && isOpen($0.session) }
        case .release:
            return office.sessions
                .filter { onRelease(office, $0, number) && isOpen($0.session) }
                .stableSorted { $0.since < $1.since }
                .first
        }
    }

    /// Whether a link works on a release: named in the link, or through the card it holds.
    private static func onRelease(_ office: OfficeData, _ link: SessionLink, _ release: Int) -> Bool {
        link.release == release || link.card.flatMap { office.findCard($0)?.release } == release
    }

    /// The sign of the open session that works on a card or a release, or nil without one.
    public static func signOf(_ office: OfficeData, _ kind: WorkKind, _ number: Int, _ signs: SessionSigns) -> StateSign? {
        holder(office, kind, number) { signs[$0] != nil }.flatMap { signs[$0.session] }
    }

    /// The next card of a release for the agent: in the order of the row, nearest first, and never
    /// one another session works on (D-497). Skip leaves out one card: on "take another one" the
    /// agent does not get the card it works on now.
    public static func nextCard(_ office: OfficeData, _ release: Int, _ session: String, skip: Int? = nil) -> OfficeCard? {
        office.cards
            .filter { $0.release == release && !$0.done && $0.number != skip }
            .filter { card in holderOf(office, card.number).map { $0.session == session } ?? true }
            .inRow()
            .first
    }

    /// What the terminal of a session says on the right of its top line (D-497, D-498, D-530): the
    /// release or goal with how many of its criteria are ticked, or the title of a card without a
    /// release. Nil when the session is not linked, or what it was linked to is gone.
    public static func line(_ office: OfficeData, _ session: String) -> SessionLine? {
        guard let link = of(office, session) else {
            return nil
        }

        if let number = link.release {
            guard let release = office.findRelease(number) else {
                return nil
            }

            let done = release.criteria.filter(\.done).count
            return SessionLine(release.deck, number, nil, release.name, done, release.criteria.count)
        }

        guard let card = link.card, let found = office.findCard(card) else {
            return nil
        }

        return SessionLine(link.deck, nil, card, found.title, 0, 0)
    }

    /// Whether the panel at the terminal keeps the page it opened for a session. The page belongs to the
    /// link: the name on the frame opens and closes the panel, and it goes with the link, whoever
    /// took the link away (D-590).
    public static func panelStays(_ office: OfficeData, worked: String?, open: String?) -> Bool {
        guard let worked, worked == open else { return false }
        return line(office, worked) != nil
    }

    private static func put(_ office: OfficeData, _ link: SessionLink) -> OfficeResult {
        OfficeResult(
            office.with { $0.sessions = office.sessions.filter { $0.session != link.session } + [link] },
            number: link.card ?? link.release)
    }
}
