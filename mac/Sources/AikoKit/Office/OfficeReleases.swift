import Foundation

/// The three columns of the roadmap (D-474).
public enum RoadmapColumn: String, Sendable, CaseIterable {
    case thisMonth = "ThisMonth"
    case nextMonth = "NextMonth"
    case later = "Later"
}

/// What a shipped release took: its cards, the days from its first card to the ship, and that day.
/// The twin of ShipSummary in OfficeReleases.cs.
public struct ShipSummary: Sendable, Equatable {
    public let cards: Int
    public let days: Int
    public let from: DateOnly
}

/// Releases of products and goals of areas, and the roadmap by months. A release has no date, only
/// a month: this month is a promise, next month a forecast, later an intent (D-474). The goal, the
/// criteria and the make-up of a release are the owner's; the agent ticks a criterion after its own
/// check (D-469).
public enum OfficeReleases {
    public static func add(
        _ office: OfficeData, _ deck: String, _ name: String, _ goal: String, _ criteria: [String], _ actor: OfficeActor
    ) -> OfficeResult {
        if actor == .agent {
            return .refused(office, .ownerOnly)
        }

        guard let found = office.findDeck(deck) else {
            return .refused(office, .notFound)
        }

        if name.isBlankText {
            return .refused(office, .emptyTitle)
        }

        var release = OfficeRelease(number: office.firstFreeRelease, deck: found.code, name: name.trimmedText)
        release.goal = goal.trimmedText
        release.criteria = criteria
            .filter { !$0.isBlankText }
            .enumerated()
            .map { ReleaseCriterion(id: $0.offset + 1, text: $0.element.trimmedText) }
        release.order = (office.releases.filter { !$0.shipped && $0.month == nil }.map(\.order).max() ?? -1) + 1

        return OfficeResult(
            office.with {
                $0.releases.append(release)
                $0.nextRelease = release.number + 1
            },
            number: release.number)
    }

    public static func edit(
        _ office: OfficeData, _ number: Int, _ actor: OfficeActor, name: String? = nil, goal: String? = nil
    ) -> OfficeResult {
        change(office, number, actor) { release in
            release.with {
                $0.name = name?.trimmedText ?? release.name
                $0.goal = goal?.trimmedText ?? release.goal
            }
        }
    }

    public static func addCriterion(_ office: OfficeData, _ number: Int, _ text: String, _ actor: OfficeActor) -> OfficeResult {
        if text.isBlankText {
            return .refused(office, .emptyTitle)
        }

        return change(office, number, actor) { release in
            let id = (release.criteria.map(\.id).max() ?? 0) + 1
            return release.with { $0.criteria.append(ReleaseCriterion(id: id, text: text.trimmedText)) }
        }
    }

    /// New words for a criterion. Its id and its tick stay.
    public static func editCriterion(
        _ office: OfficeData, _ number: Int, _ criterion: Int, _ text: String, _ actor: OfficeActor
    ) -> OfficeResult {
        if text.isBlankText {
            return .refused(office, .emptyTitle)
        }

        if let release = office.findRelease(number), !release.criteria.contains(where: { $0.id == criterion }) {
            return .refused(office, .notFound)
        }

        return change(office, number, actor) { release in
            release.with {
                $0.criteria = release.criteria.map { $0.id == criterion ? $0.with { $0.text = text.trimmedText } : $0 }
            }
        }
    }

    /// The criterion goes, and the cards of the release that held it let it go too, as with a wave:
    /// a new criterion may get the same id and must not inherit them. An id the release does not
    /// have is refused, as for an edit.
    public static func removeCriterion(_ office: OfficeData, _ number: Int, _ criterion: Int, _ actor: OfficeActor) -> OfficeResult {
        if let release = office.findRelease(number), !release.criteria.contains(where: { $0.id == criterion }) {
            return .refused(office, .notFound)
        }

        let result = change(office, number, actor) { release in
            release.with { $0.criteria.removeAll { $0.id == criterion } }
        }
        guard result.done else { return result }
        return result.with {
            $0.office.cards = result.office.cards.map { card in
                card.release == number && card.criterion == criterion ? card.with { $0.criterion = nil } : card
            }
        }
    }

    /// A tick is allowed to the agent after its own check; taking a tick off is the owner's. A
    /// shipped release keeps its ticks as they were when it shipped (D-515). Now is the line of what
    /// a person can do from today (D-553); a tick taken off takes it too.
    public static func tick(
        _ office: OfficeData, _ number: Int, _ criterion: Int, _ done: Bool, _ actor: OfficeActor, now: String? = nil
    ) -> OfficeResult {
        guard let release = office.findRelease(number), release.criteria.contains(where: { $0.id == criterion }) else {
            return .refused(office, .notFound)
        }

        if release.shipped {
            return .refused(office, .shipped)
        }

        if !done && actor == .agent {
            return .refused(office, .ownerOnly)
        }

        // An open blocker holds its criterion; the other criteria take their ticks (D-564).
        let held = holders(office, number, criterion)
        if done && held > 0 {
            return .refused(office, .heldCriterion, count: held)
        }

        return replace(office, release.with {
            $0.criteria = release.criteria.map { each in
                guard each.id == criterion else { return each }
                return each.with {
                    $0.done = done
                    $0.now = done ? OfficeText.line(now) ?? (each.done ? each.now : nil) : nil
                }
            }
        })
    }

    /// The open blockers that hold a criterion of a release: cards of the type blocker, not done,
    /// that name this release and this criterion (D-564).
    public static func holders(_ office: OfficeData, _ release: Int, _ criterion: Int) -> Int {
        office.cards.filter {
            $0.type == .blocker && !$0.done && $0.release == release && $0.criterion == criterion
        }.count
    }

    /// Ships a release or marks a goal reached. Only the owner does it (D-497), and only with every
    /// criterion ticked, as a card is done only with its checklist closed (D-480, D-515).
    public static func ship(
        _ office: OfficeData, _ number: Int, _ now: OfficeMoment, _ actor: OfficeActor,
        fromVersion: String? = nil, toVersion: String? = nil
    ) -> OfficeResult {
        if actor != .owner {
            return .refused(office, .ownerOnly)
        }

        if let release = office.findRelease(number), !release.shipped {
            let open = release.criteria.filter { !$0.done }.count
            if open > 0 {
                return .refused(office, .openCriteria, count: open)
            }
        }

        return change(office, number, actor) { release in
            release.with {
                $0.shippedAt = now
                $0.fromVersion = fromVersion
                $0.toVersion = toVersion
            }
        }
    }

    /// Deletes a release or a goal that is not shipped. Its cards stay in the deck without a
    /// release (D-515). A session that worked on the release keeps only its card, if it had one.
    public static func delete(_ office: OfficeData, _ number: Int, _ actor: OfficeActor) -> OfficeResult {
        if actor == .agent {
            return .refused(office, .ownerOnly)
        }

        guard let release = office.findRelease(number) else {
            return .refused(office, .notFound)
        }

        if release.shipped {
            return .refused(office, .shipped)
        }

        let changed = office.with {
            $0.releases.removeAll { $0.number == number }
            $0.cards = office.cards.map { card in card.release == number ? card.with { $0.release = nil } : card }
            $0.sessions = office.sessions
                .filter { $0.release != number || $0.card != nil }
                .map { link in link.release == number ? link.with { $0.release = nil } : link }
        }
        return OfficeResult(changed, number: number)
    }

    /// Puts a release into a column of the roadmap, above the release before or at the end. A
    /// promise that was not kept is written down as a move (D-474).
    public static func plan(
        _ office: OfficeData, _ number: Int, _ column: RoadmapColumn, _ today: DateOnly, _ actor: OfficeActor,
        before: Int? = nil
    ) -> OfficeResult {
        if actor == .agent {
            return .refused(office, .ownerOnly)
        }

        guard let release = office.findRelease(number) else {
            return .refused(office, .notFound)
        }

        if release.shipped {
            return .refused(office, .shipped)
        }

        let target: String?
        switch column {
        case .thisMonth: target = month(today)
        case .nextMonth: target = month(today.addingMonths(1))
        case .later: target = nil
        }

        var moves = release.moves
        if let promised = release.month, isPast(promised, today), target != promised {
            moves.append(ReleaseMove(from: promised, to: target, on: today))
        }

        let moved = release.with {
            $0.month = target
            $0.moves = moves
        }

        var others = self.column(office, column, today).filter { $0.number != number }
        let at = before.flatMap { above in others.firstIndex { $0.number == above } } ?? others.count
        others.insert(moved, at: at)

        var placed: [Int: OfficeRelease] = [:]
        for (index, each) in others.enumerated() {
            placed[each.number] = each.with { $0.order = index }
        }

        return OfficeResult(office.with { $0.releases = office.releases.map { placed[$0.number] ?? $0 } }, number: number)
    }

    /// The column a release stands in today. A promise from a month that is over stays in this
    /// month until the owner decides (D-474).
    public static func columnOf(_ release: OfficeRelease, _ today: DateOnly) -> RoadmapColumn {
        guard let month = release.month else {
            return .later
        }

        let next = self.month(today.addingMonths(1))
        if month == next {
            return .nextMonth
        }

        return ordinal(month, next) > 0 ? .later : .thisMonth
    }

    /// The release was promised for a month that is over and is not shipped: it waits for the owner.
    public static func isOverdue(_ release: OfficeRelease, _ today: DateOnly) -> Bool {
        guard !release.shipped, let month = release.month else {
            return false
        }

        return isPast(month, today)
    }

    /// The releases and goals of one column that are not shipped, in their order.
    public static func column(
        _ office: OfficeData, _ column: RoadmapColumn, _ today: DateOnly, deck: String? = nil
    ) -> [OfficeRelease] {
        office.releases
            .filter { !$0.shipped && columnOf($0, today) == column && (deck == nil || $0.deck == deck) }
            .stableSorted { left, right in
                (isOverdue(left, today) ? 0 : 1, left.order, left.number)
                    < (isOverdue(right, today) ? 0 : 1, right.order, right.number)
            }
    }

    /// The roadmap of one deck: the releases not shipped, in the order of the three columns.
    public static func roadmap(_ office: OfficeData, _ deck: String, _ today: DateOnly) -> [OfficeRelease] {
        RoadmapColumn.allCases.flatMap { column(office, $0, today, deck: deck) }
    }

    /// Whether every criterion has its tick: the register of decks and the roadmap then show the
    /// count in Positive. A release without criteria has nothing closed.
    public static func criteriaClosed(_ done: Int, _ all: Int) -> Bool {
        all > 0 && done == all
    }

    /// What a shipped release took, for its summary (D-591): its cards, the day its first card was
    /// made, and the days from then to the ship, at least one. Nil for a release not shipped.
    public static func summary(_ office: OfficeData, _ number: Int) -> ShipSummary? {
        guard let shipped = office.findRelease(number)?.shippedAt else {
            return nil
        }

        let cards = office.cards.filter { $0.release == number }
        let from = cards.map(\.created).min(by: <) ?? shipped
        let days = max(1, shipped.day.daysSinceEpoch - from.day.daysSinceEpoch)
        return ShipSummary(cards: cards.count, days: days, from: from.day)
    }

    /// How many cards of a release are done, for the release window and the tools of the agent.
    public static func progress(_ office: OfficeData, _ number: Int) -> (done: Int, all: Int) {
        let cards = office.cards.filter { $0.release == number }
        return (cards.filter(\.done).count, cards.count)
    }

    /// "2026-11".
    public static func month(_ date: DateOnly) -> String {
        String(format: "%04d-%02d", date.year, date.month)
    }

    private static func isPast(_ month: String, _ today: DateOnly) -> Bool {
        ordinal(month, self.month(today)) < 0
    }

    /// string.CompareOrdinal: UTF-16 units one by one.
    private static func ordinal(_ left: String, _ right: String) -> Int {
        let a = Array(left.utf16)
        let b = Array(right.utf16)
        for (x, y) in zip(a, b) where x != y {
            return Int(x) - Int(y)
        }
        return a.count - b.count
    }

    private static func change(
        _ office: OfficeData, _ number: Int, _ actor: OfficeActor, _ change: (OfficeRelease) -> OfficeRelease
    ) -> OfficeResult {
        if actor == .agent {
            return .refused(office, .ownerOnly)
        }

        guard let release = office.findRelease(number) else {
            return .refused(office, .notFound)
        }

        if release.shipped {
            return .refused(office, .shipped)
        }

        let changed = change(release)
        return changed.name.isBlankText ? .refused(office, .emptyTitle) : replace(office, changed)
    }

    private static func replace(_ office: OfficeData, _ release: OfficeRelease) -> OfficeResult {
        OfficeResult(
            office.with { $0.releases = office.releases.map { $0.number == release.number ? release : $0 } },
            number: release.number)
    }
}
