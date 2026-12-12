import Foundation

/// The changes of decks and cards. Each one is a pure function: the Office in, the Office after the
/// change or a refusal out. The window and the agent tools both go through here, so a rule such as
/// "no done with an open checklist" holds for both (D-480).
public enum OfficeCards {
    private static let deckCode = OfficeRegex("^[A-Z][A-Z0-9]{1,5}$")

    /// A new deck. The decks are the frame of the Office: the agent adds one only when the owner
    /// asked for it (D-469).
    public static func addDeck(
        _ office: OfficeData, _ deck: OfficeDeck, _ actor: OfficeActor, elsewhere: Set<String>? = nil
    ) -> OfficeResult {
        if actor == .agent {
            return .refused(office, .ownerOnly)
        }

        let code = deck.code.trimmedText.uppercased()
        if !deckCode.matches(code) {
            return .refused(office, .badCode)
        }

        // A code taken in another environment is taken too: one code means one deck in the whole
        // Office (D-529).
        if office.findDeck(code) != nil || elsewhere?.contains(code) == true {
            return .refused(office, .codeTaken)
        }

        if deck.name.isBlankText {
            return .refused(office, .emptyTitle)
        }

        let added = deck.with {
            $0.code = code
            $0.name = deck.name.trimmedText
        }
        return OfficeResult(office.with { $0.decks.append(added) })
    }

    /// A change of the name, kind, icon, colour or description of a deck; its code stays. As with a
    /// new deck, the agent changes one only when the owner asked for it.
    public static func editDeck(
        _ office: OfficeData, _ code: String, _ actor: OfficeActor, _ change: (OfficeDeck) -> OfficeDeck
    ) -> OfficeResult {
        if actor == .agent {
            return .refused(office, .ownerOnly)
        }

        guard let deck = office.findDeck(code) else {
            return .refused(office, .notFound)
        }

        let changed = change(deck).with { $0.code = deck.code }
        if changed.name.isBlankText {
            return .refused(office, .emptyTitle)
        }

        return OfficeResult(office.with { $0.decks = office.decks.map { $0 == deck ? changed : $0 } })
    }

    /// A new card goes to the end of its column. A card for a release joins it only when the owner
    /// asked: the make-up of a release is his (D-469).
    public static func add(
        _ office: OfficeData,
        _ deck: String?,
        _ title: String,
        _ now: OfficeMoment,
        _ actor: OfficeActor,
        description: String = "",
        type: CardType = .task,
        status: CardStatus = .backlog,
        release: Int? = nil
    ) -> OfficeResult {
        if title.isBlankText {
            return .refused(office, .emptyTitle)
        }

        let code = deck.flatMap { office.findDeck($0)?.code }
        if deck != nil && code == nil {
            return .refused(office, .notFound)
        }

        if let release, let problem = releaseProblem(office, release, actor) {
            return .refused(office, problem)
        }

        var card = OfficeCard(number: office.firstFreeCard, deck: code, title: title.trimmedText, created: now)
        card.description = description.trimmedText
        card.type = type
        card.status = status
        card.release = release
        card.position = endOf(office, code, status)
        card.doneAt = status == .done ? now : nil

        return OfficeResult(
            office.with {
                $0.cards.append(card)
                $0.nextCard = card.number + 1
            },
            number: card.number)
    }

    public static func edit(
        _ office: OfficeData, _ number: Int, title: String? = nil, description: String? = nil, type: CardType? = nil
    ) -> OfficeResult {
        guard let card = office.findCard(number) else {
            return .refused(office, .notFound)
        }

        if let title, title.isBlankText {
            return .refused(office, .emptyTitle)
        }

        // A blocker that blocks cards keeps its type: the cards it blocks would lose their reason.
        if let type, type != .blocker, !card.blocks.isEmpty {
            return .refused(office, .blockLoop)
        }

        return replace(office, card.with {
            $0.title = title?.trimmedText ?? card.title
            $0.description = description?.trimmedText ?? card.description
            $0.type = type ?? card.type
        })
    }

    /// Puts the card into a release of its deck, or takes it out with nil.
    /// The card goes into a release of any deck, and may name the criterion it serves (D-564).
    /// Taking the card out of its release takes the criterion too.
    public static func setRelease(
        _ office: OfficeData, _ number: Int, _ release: Int?, _ actor: OfficeActor, criterion: Int? = nil
    ) -> OfficeResult {
        guard let card = office.findCard(number) else {
            return .refused(office, .notFound)
        }

        if actor == .agent {
            return .refused(office, .ownerOnly)
        }

        if let release, let problem = releaseProblem(office, release, actor) {
            return .refused(office, problem)
        }

        if let criterion {
            guard let release, office.findRelease(release)?.criteria.contains(where: { $0.id == criterion }) == true else {
                return .refused(office, .notFound)
            }
        }

        return replace(office, card.with {
            $0.release = release
            $0.criterion = release == nil ? nil : criterion
        })
    }

    /// Changes the status and the place in the column. Before is the card it lands above; nil is
    /// the end of the column. Done needs a closed checklist (D-480). Backlog takes a card out of
    /// focus, so a must card goes there only by the owner's hand (D-484), and every caller says who acts.
    public static func place(
        _ office: OfficeData, _ number: Int, _ status: CardStatus, _ now: OfficeMoment, before: Int? = nil,
        actor: OfficeActor
    ) -> OfficeResult {
        guard let card = office.findCard(number) else {
            return .refused(office, .notFound)
        }

        if status == .backlog && OfficeDay.keepsMust(card, actor) {
            return .refused(office, .ownerOnly)
        }

        let open = Checklist.open(card.description)
        if status == .done && card.status != .done && open > 0 {
            return .refused(office, .openChecklist, count: open)
        }

        let position: Double
        if let before, let next = office.findCard(before), next.deck == card.deck, next.status == status {
            position = between(office, card, next)
        } else {
            position = card.status == status && before == nil ? card.position : endOf(office, card.deck, status)
        }

        var changed = card.with {
            $0.status = status
            $0.position = position
        }
        if status == .done && card.status != .done {
            changed.doneAt = now
            changed.repeatsOn = OfficeDay.nextRepeat(card.repeats, now.day)
        } else if status != .done {
            changed.doneAt = nil
        }

        // A card out of the columns of work leaves focus, except a done one: it stays with its tick
        // until the day is over (D-484).
        if status == .backlog {
            changed.focus = nil
        }

        return replace(office, changed)
    }

    /// Done takes no card out of focus, so it is the same change whoever makes it.
    public static func done(_ office: OfficeData, _ number: Int, _ now: OfficeMoment) -> OfficeResult {
        place(office, number, .done, now, actor: .agent)
    }

    public static func comment(
        _ office: OfficeData, _ number: Int, _ body: String, _ author: String, _ now: OfficeMoment
    ) -> OfficeResult {
        guard let card = office.findCard(number) else {
            return .refused(office, .notFound)
        }

        if body.isBlankText {
            return .refused(office, .emptyTitle)
        }

        return replace(office, card.with { $0.comments.append(OfficeComment(at: now, author: author, body: body.trimmedText)) })
    }

    public static func setChecklistItem(_ office: OfficeData, _ number: Int, _ index: Int, _ done: Bool) -> OfficeResult {
        changeDescription(office, number) { Checklist.set($0, index, done) }
    }

    public static func removeChecklistItem(_ office: OfficeData, _ number: Int, _ index: Int) -> OfficeResult {
        changeDescription(office, number) { Checklist.remove($0, index) }
    }

    public static func addChecklistItem(_ office: OfficeData, _ number: Int, _ text: String) -> OfficeResult {
        text.isBlankText
            ? .refused(office, .emptyTitle)
            : changeDescription(office, number) { Checklist.add($0, text) }
    }

    /// The blocker blocks these cards. A card cannot block itself, and cards cannot block each
    /// other in a loop, also through a third card.
    public static func block(_ office: OfficeData, _ blocker: Int, _ cards: [Int]) -> OfficeResult {
        guard let card = office.findCard(blocker), cards.allSatisfy({ office.findCard($0) != nil }) else {
            return .refused(office, .notFound)
        }

        var wanted: [Int] = []
        for number in card.blocks + cards where !wanted.contains(number) {
            wanted.append(number)
        }

        if wanted.contains(blocker) || cards.contains(where: { reaches(office, $0, blocker) }) {
            return .refused(office, .blockLoop)
        }

        return replace(office, card.with {
            $0.type = .blocker
            $0.blocks = wanted
        })
    }

    public static func unblock(_ office: OfficeData, _ blocker: Int, _ cards: [Int]) -> OfficeResult {
        guard let card = office.findCard(blocker) else {
            return .refused(office, .notFound)
        }

        var kept: [Int] = []
        for number in card.blocks where !cards.contains(number) && !kept.contains(number) {
            kept.append(number)
        }
        return replace(office, card.with { $0.blocks = kept })
    }

    /// The open blockers of a card.
    public static func blockersOf(_ office: OfficeData, _ number: Int) -> [OfficeCard] {
        office.cards.filter { $0.blocks.contains(number) && $0.status != .done }
    }

    /// Deleting a card is the owner's word (D-469). It also leaves the lists of the blockers.
    public static func delete(_ office: OfficeData, _ number: Int, _ actor: OfficeActor) -> OfficeResult {
        if actor == .agent {
            return .refused(office, .ownerOnly)
        }

        return office.findCard(number) == nil
            ? .refused(office, .notFound)
            : OfficeResult(without(office, number), number: number)
    }

    /// The cards of one column in their order.
    public static func column(_ office: OfficeData, _ deck: String?, _ status: CardStatus) -> [OfficeCard] {
        office.cards
            .filter { $0.deck == deck && $0.status == status }
            .stableSorted { ($0.position, $0.number) < ($1.position, $1.number) }
    }

    static func without(_ office: OfficeData, _ number: Int) -> OfficeData {
        office.with {
            $0.cards = office.cards
                .filter { $0.number != number }
                .map { card in card.blocks.contains(number) ? card.with { $0.blocks.removeAll { $0 == number } } : card }
            $0.sessions = office.sessions.map { link in link.card == number ? link.with { $0.card = nil } : link }
        }
    }

    static func replace(_ office: OfficeData, _ card: OfficeCard) -> OfficeResult {
        OfficeResult(
            office.with { $0.cards = office.cards.map { $0.number == card.number ? card : $0 } },
            number: card.number)
    }

    static func endOf(_ office: OfficeData, _ deck: String?, _ status: CardStatus) -> Double {
        (office.cards.filter { $0.deck == deck && $0.status == status }.map(\.position).max() ?? 0) + 1
    }

    private static func releaseProblem(_ office: OfficeData, _ number: Int, _ actor: OfficeActor) -> OfficeRefusal? {
        if actor == .agent {
            return .ownerOnly
        }

        guard let release = office.findRelease(number) else {
            return .notFound
        }

        return release.shipped ? .shipped : nil
    }

    private static func changeDescription(_ office: OfficeData, _ number: Int, _ change: (String) -> String) -> OfficeResult {
        guard let card = office.findCard(number) else {
            return .refused(office, .notFound)
        }

        return replace(office, card.with { $0.description = change(card.description) })
    }

    private static func between(_ office: OfficeData, _ moving: OfficeCard, _ next: OfficeCard) -> Double {
        let above = column(office, next.deck, next.status)
            .filter { $0.number != moving.number && $0.position < next.position }
            .map(\.position)
            .max() ?? next.position - 2
        return (above + next.position) / 2
    }

    /// Whether the cards that start blocks lead to target through the blocks between them.
    private static func reaches(_ office: OfficeData, _ start: Int, _ target: Int) -> Bool {
        var seen: Set<Int> = []
        var queue = [start]
        while !queue.isEmpty {
            let number = queue.removeFirst()
            if number == target {
                return true
            }

            if seen.insert(number).inserted, let card = office.findCard(number) {
                queue.append(contentsOf: card.blocks)
            }
        }

        return false
    }
}
