import AikoKit
import Foundation

/// The screens of the Office (D-468, D-549, D-595). Plan and Dashboard are the lenses at the bottom
/// of the column; a deck opens from the column of decks; the search opens from the magnifier
/// (D-555).
enum OfficePage: Hashable {
    /// The day and the month: cards by today, tomorrow and later this week, releases by month
    /// (D-549).
    case plan

    /// One deck: the five horizons of its cards, or its releases by months (D-588, D-595).
    case deck

    /// One release whole in the main zone, as the window of a release (D-595).
    case release

    /// What was done and what is planned, the limits, what waits for the owner (D-550).
    case dashboard

    /// The search of the title bar: conversations, releases, cards and the archive (D-555).
    case search
}

/// Where the Office is: a screen, the deck of the Deck screen with the environment it lives in, and
/// the release or the card to select. A screen of all environments has no environment. Filter is the
/// group the search opens on: Cmd+Shift+K opens it on the conversations (D-557).
struct OfficePlace: Hashable {
    let page: OfficePage
    var deck: String?
    var release: Int?
    var environment: String?
    var filter: SearchGroup?
    var card: Int?

    init(
        _ page: OfficePage, deck: String? = nil, release: Int? = nil, environment: String? = nil,
        filter: SearchGroup? = nil, card: Int? = nil
    ) {
        self.page = page
        self.deck = deck
        self.release = release
        self.environment = environment
        self.filter = filter
        self.card = card
    }

    /// Whether the screen of this place has its card or release selected; a place that names
    /// neither asks for nothing.
    func shows(_ selected: OfficeWork?) -> Bool {
        if let card { return selected?.kind == .card && selected?.number == card }
        guard let release else { return true }
        return selected?.kind == .release && selected?.number == release
    }

    /// The Deck screen with a card or a release of an environment selected; the Plan when it has no
    /// deck.
    static func of(_ office: OfficeData, _ environment: String, _ kind: WorkKind, _ number: Int) -> OfficePlace {
        let deck = kind == .card ? office.findCard(number)?.deck : office.findRelease(number)?.deck
        guard let deck, !deck.isEmpty else { return OfficePlace(.plan) }
        return kind == .card
            ? OfficePlace(.deck, deck: deck, environment: environment, card: number)
            : OfficePlace(.deck, deck: deck, release: number, environment: environment)
    }
}

/// What the Office sees of the window around it: the latest limits of the agents of an environment
/// by its name, for the column of decks and the dashboard (D-595), and how many agents wait, for the dashboard
/// (D-615).
struct OfficeLive {
    var limits: @MainActor (String) -> [AgentLimit] = { _ in [] }
    var sessions: @MainActor () -> SessionCounts = { .none }
}

/// A card or a release of the Office of one environment.
struct OfficeWork {
    let store: OfficeStore
    let kind: WorkKind
    let number: Int

    func same(_ other: OfficeWork?) -> Bool { other.map { $0.store === store && $0.kind == kind && $0.number == number } ?? false }
}

/// What a card or a release page needs from the place that shows it: a screen of the Office
/// (OfficeScene), or the session whose card stands at the right of its terminal (D-590). The page is
/// the same in both; only what its links and keys lead to differs. The twin of IDocumentHost.cs.
@MainActor
protocol DocumentHost: AnyObject {
    /// The Offices of every environment: a release page picks its deck among them.
    var stores: [OfficeStore] { get }

    /// The environment of an open session by its id, or nil when it is not open.
    func environment(ofSession id: String) -> String?

    /// A link of the page leads to a screen of the Office: the deck of a card.
    func go(_ place: OfficePlace)

    /// A card of a release, or the release of a card, was asked for from the page.
    func openCard(_ store: OfficeStore, _ number: Int)
    func openRelease(_ store: OfficeStore, _ number: Int)

    /// A name in the words of a page leads to another page (D-644): it takes the place of this one in
    /// the same panel, and Esc brings this one back.
    func follow(_ from: DocumentPage, _ page: DocumentPage)

    /// Cmd+Enter on the page: into the session of the card or release, a new one when none runs.
    func enterSession(_ store: OfficeStore, _ kind: WorkKind, _ number: Int)
}

extension DocumentHost {
    /// The open session that works on the card or release, or nil.
    func sessionOf(_ store: OfficeStore, _ kind: WorkKind, _ number: Int) -> SessionLink? {
        OfficeSessions.holder(store.office, kind, number) { environment(ofSession: $0) != nil }
    }
}
