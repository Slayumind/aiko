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

    /// A new card goes to the end of its horizon, Later when none is said (D-588). A card for a
    /// release joins it only when the owner asked: the make-up of a release is his (D-469).
    public static func add(
        _ office: OfficeData,
        _ deck: String?,
        _ title: String,
        _ now: OfficeMoment,
        _ actor: OfficeActor,
        description: String = "",
        type: CardType = .task,
        when: Horizon = .later,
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
        card.when = when
        card.release = release
        card.order = OfficeDay.end(office, when)
        card.doneAt = when == .done ? now : nil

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

        // A wave belongs to its release: a card that leaves the release leaves the wave (D-592).
        return replace(office, card.with {
            $0.wave = release == card.release ? card.wave : nil
            $0.release = release
            $0.criterion = release == nil ? nil : criterion
        })
    }

    /// Moves a card to a horizon (D-588), above the card before in it or at its end; a card that
    /// stays in its horizon with no before keeps its place. Done needs a closed checklist (D-480)
    /// and keeps the order, so a card done today keeps its place in Today until the day is over. A
    /// card that leaves Done is open again and loses its line of what changed. Now is the time of
    /// «done»; changed is that line, kept only when the card becomes done.
    public static func move(
        _ office: OfficeData, _ number: Int, _ when: Horizon, _ now: OfficeMoment, before: Int? = nil, changed: String? = nil
    ) -> OfficeResult {
        guard let card = office.findCard(number) else {
            return .refused(office, .notFound)
        }

        let open = Checklist.open(card.description)
        if when == .done && !card.done && open > 0 {
            return .refused(office, .openChecklist, count: open)
        }

        let order: Double
        if let before, let next = office.findCard(before), next.number != number, next.when == when {
            order = between(office, card, next)
        } else if (card.when == when && before == nil) || when == .done {
            order = card.order
        } else {
            order = OfficeDay.end(office, when)
        }

        var moved = card
        moved.when = when
        moved.order = order
        if when == .done && !card.done {
            moved.doneAt = now
            moved.changed = OfficeText.line(changed)
            moved.repeatsOn = OfficeDay.nextRepeat(card.repeats, now.day)
        } else if when != .done {
            moved.doneAt = nil
            moved.changed = nil
        }

        return replace(office, moved)
    }

    /// Marks a card done: the same change whoever makes it.
    public static func done(_ office: OfficeData, _ number: Int, _ now: OfficeMoment) -> OfficeResult {
        move(office, number, .done, now)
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
        office.cards.filter { $0.blocks.contains(number) && !$0.done }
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

    /// The order between the card next and the card just above it in its horizon, in the whole
    /// environment: a deck shows its own cards in the same order.
    private static func between(_ office: OfficeData, _ moving: OfficeCard, _ next: OfficeCard) -> Double {
        let above = office.cards
            .filter { $0.when == next.when && $0.number != moving.number && ($0.order, $0.number) < (next.order, next.number) }
            .map(\.order)
            .max() ?? next.order - 2
        return above == next.order ? next.order - 0.5 : (above + next.order) / 2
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
