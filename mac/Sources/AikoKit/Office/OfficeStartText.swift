import Foundation

/// What the start hook knows about the session: the environment, the folder from the "cwd" of its
/// input, why the session started (its "source"), and the id Aiko's terminal gave it, or nil
/// outside the terminal.
public struct OfficeStart: Sendable, Equatable {
    public let environment: String
    public let folder: String?
    public let source: String?
    public let session: String?

    public init(_ environment: String, folder: String? = nil, source: String? = nil, session: String? = nil) {
        self.environment = environment
        self.folder = folder
        self.source = source
        self.session = session
    }

    /// After /compact and on resume the conversation goes on: the owner is not asked again where
    /// the work comes from (D-547). "startup", "clear" and no source start a new conversation.
    public var goesOn: Bool { source == "compact" || source == "resume" }
}

/// One part of the start text: a fixed text, or a part that fits itself into the room the fixed
/// parts leave and gives nil when it has nothing to say.
public struct StartSection {
    public let text: String?
    public let fitInto: ((Int) -> String?)?

    public static func fixed(_ text: String) -> StartSection {
        StartSection(text: text, fitInto: nil)
    }

    public static func fitting(_ fit: @escaping (Int) -> String?) -> StartSection {
        StartSection(text: nil, fitInto: fit)
    }
}

/// The text of the Office at session start, in one place (D-547): a list of sections in order with
/// one shared budget, the limit of a hook. Only sections with something to say are in the list.
public enum OfficeStartText {
    /// A session of Aiko's terminal that is not linked yet: the agent links it as soon as the work
    /// is named, or the window never shows the release (D-607).
    public static let link = "When the owner names a release or a card to work on, link this session to it with office_session_link at once, before the review: Aiko shows the release of a session only when it is linked."

    public static func write(_ office: OfficeData, _ start: OfficeStart) -> String {
        let work = OfficeWorkNow.of(office, start.session)

        // A folder of no deck, with no card linked to the session, is likely not work of the
        // Office at all (VS Code in somebody's project): one quiet line, no question and no rules.
        // The rules are in the office skill for when the owner asks (D-601).
        if work == nil && OfficeRefs.deckOfFolder(office, start.folder) == nil {
            return quiet(start.environment)
        }

        var sections: [StartSection] = [
            .fixed(intro(start.environment)),
            .fixed(opening(start, linked: work != nil)),
            .fixed(deckLine(office, start.folder, goesOn: start.goesOn)),
        ]
        if let work {
            sections.append(.fitting { room in OfficeWorkNow.fit(office, work, room) })
        } else if start.session != nil {
            sections.append(.fixed(link))
        }

        sections.append(.fixed(rules))
        return compose(sections, MemoryBridge.hookLimit)
    }

    /// The fixed sections take their place first; each fitting section then gets the room that is
    /// left, in order. Sections are joined by line ends, which count too. Lengths are UTF-16 units,
    /// as String.Length on Windows.
    public static func compose(_ sections: [StartSection], _ limit: Int) -> String {
        var room = limit - sections.reduce(0) { $0 + ($1.text?.unitCount ?? 0) } - (sections.count - 1)
        var parts: [String] = []
        for section in sections {
            if let text = section.text {
                parts.append(text)
            } else if let fitted = section.fitInto?(max(room, 0)) {
                parts.append(fitted)
                room -= fitted.unitCount
            }
        }

        return parts.joined(separator: "\n")
    }

    private static func quiet(_ environment: String) -> String {
        "Aiko Office: the environment \"\(environment)\" keeps its plan in decks, cards and releases. This folder belongs to no deck. If the owner asks about the plan, cards or releases, use the office_* tools and the office skill."
    }

    private static func intro(_ environment: String) -> String {
        "Aiko Office: the environment \"\(environment)\" has an Office of decks, cards and releases. The office_* tools read and change it: office_focus, office_list, office_show, office_add, office_move, office_check, office_comment and others."
    }

    /// The first question to the owner, or after a compaction the word to go on.
    private static func opening(_ start: OfficeStart, linked: Bool) -> String {
        !start.goesOn
            ? "Before the work starts, ask the owner one short question: do we work from the Office or on something new?"
            : "The conversation was compacted or resumed: do not ask again where the work comes from, go on with the work \(linked ? "below" : "of this conversation")."
    }

    /// The deck of this folder and its cards for today. When the conversation goes on, the line
    /// only names them: the advice to ask or to offer would undo "do not ask again" (D-547).
    private static func deckLine(_ office: OfficeData, _ folder: String?, goesOn: Bool) -> String {
        guard let deck = OfficeRefs.deckOfFolder(office, folder) else {
            return goesOn
                ? "This folder belongs to no deck."
                : "This folder belongs to no deck. If the owner works from the Office, ask which deck or card; office_decks lists them."
        }

        let today = OfficeDay.open(office, .today).filter { $0.deck == deck.code }
        if today.isEmpty {
            return goesOn
                ? "This folder is the deck \(deck.code) · \(deck.name). Nothing in it is for today."
                : "This folder is the deck \(deck.code) · \(deck.name). Nothing in it is for today: if the owner works from the Office, ask what to take for today."
        }

        let limit = OfficeBridge.startCards
        let cards = today.prefix(limit)
            .map { "\(OfficeRefs.of($0)) \($0.title)" }
            .joined(separator: "; ")
        let more = today.count > limit ? " and \(today.count - limit) more" : ""
        let line = "This folder is the deck \(deck.code) · \(deck.name). Its cards for today: \(cards)\(more)."
        return goesOn ? line : line + " Offer these as the work from the Office."
    }

    /// The rules of the agent in the Office in a few lines.
    private static let rules = [
        "Rules: without asking you may tick checklist items, mark cards done, add cards, edit their text, write comments, and tick a release criterion after your own check. A card is done only when its checklist is closed.",
        "The goal, criteria and cards of a release, the roadmap, archive and delete change only when the owner asked for it in so many words; then pass ownerAsked: true. Only the owner ships a release. Plan the day (office_plan_day) only when he asks.",
        "The Office is the plan of the work: keep plans and task lists in cards and their checklists, not in PLAN.md, TODO files or notes of your own. Read only the cards you need (office_list, then office_show).",
        "Keep texts short: a title is an action up to 50 characters, a description one or two sentences and a checklist of results with a yes or no answer. The office skill says how to write goals, criteria and cards. Do not leave an unfinished card silently: write a comment where you stopped.",
    ].joined(separator: "\n")
}
