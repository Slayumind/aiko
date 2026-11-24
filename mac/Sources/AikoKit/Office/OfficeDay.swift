import Foundation

/// The day against the norm (D-491): taken and done here, and taken in all environments against
/// the sum of their norms. Both is shown only when there is another environment.
public struct DayLoad: Sendable, Equatable {
    public let taken: Int
    public let done: Int
    public let norm: Int
    public let bothTaken: Int
    public let bothNorm: Int
    public let hasOthers: Bool

    public init(_ taken: Int, _ done: Int, _ norm: Int, _ bothTaken: Int, _ bothNorm: Int, _ hasOthers: Bool) {
        self.taken = taken
        self.done = done
        self.norm = norm
        self.bothTaken = bothTaken
        self.bothNorm = bothNorm
        self.hasOthers = hasOthers
    }

    public var over: Bool { taken > norm }

    public var bothOver: Bool { bothTaken > bothNorm }
}

/// Focus and the day: Today is a promise, Tomorrow a forecast, later this week an intent without a
/// day (D-492). Repeating cards come into focus by themselves (D-507). Nothing here reads a clock:
/// the caller passes the date, so every rule is a test.
public enum OfficeDay {
    /// The most cards a daily norm can hold: a number past it is a typo, not a plan.
    public static let maxDailyNorm = 50

    /// Takes the card into a focus list, above the card before or at the end. A card from the
    /// backlog moves to To do: focus is a plan of work. A must card leaves Today only by the
    /// owner's hand (D-484), so every caller says who acts.
    public static func setFocus(
        _ office: OfficeData, _ number: Int, _ list: FocusList, before: Int? = nil, actor: OfficeActor
    ) -> OfficeResult {
        guard let card = office.findCard(number) else {
            return .refused(office, .notFound)
        }

        if card.status == .done {
            return .refused(office, .doneCard)
        }

        if list != .today && keepsMust(card, actor) {
            return .refused(office, .ownerOnly)
        }

        var others = self.list(office, list).filter { $0.number != number }
        let at = before.flatMap { above in others.firstIndex { $0.number == above } } ?? others.count
        let moved = card.with {
            $0.status = .todo
            $0.position = card.status == .todo ? card.position : OfficeCards.endOf(office, card.deck, .todo)
            $0.focus = CardFocus(list: list, must: list == .today && card.focus?.must == true)
        }
        others.insert(moved, at: at)
        return OfficeResult(reorder(office, others), number: number)
    }

    /// Takes every open card of a release into a focus list at once, as "focus-set --release" did on
    /// the site: To do before Backlog, each in its order in the deck. A card already in that list
    /// keeps its place. Count says how many cards came in.
    public static func focusRelease(_ office: OfficeData, _ release: Int, _ list: FocusList, actor: OfficeActor) -> OfficeResult {
        if office.findRelease(release) == nil {
            return .refused(office, .notFound)
        }

        let numbers = office.cards
            .filter { $0.release == release && $0.status != .done && $0.focus?.list != list }
            .stableSorted { (statusRank($0), $0.position) < (statusRank($1), $1.position) }
            .map(\.number)

        var changed = office
        for number in numbers {
            changed = setFocus(changed, number, list, actor: actor).office
        }

        return OfficeResult(changed, count: numbers.count, number: release)
    }

    /// Takes the card out of focus. A must card stays in Today unless the owner takes it out (D-484).
    public static func clearFocus(_ office: OfficeData, _ number: Int, actor: OfficeActor) -> OfficeResult {
        guard let card = office.findCard(number) else {
            return .refused(office, .notFound)
        }

        if keepsMust(card, actor) {
            return .refused(office, .ownerOnly)
        }

        return OfficeCards.replace(office, card.with { $0.focus = nil })
    }

    /// The must mark is the owner's: only he sets it and only he takes a must card out of Today
    /// before it is done (D-484). The agent may not, even on his word.
    public static func keepsMust(_ card: OfficeCard, _ actor: OfficeActor) -> Bool {
        actor != .owner && card.focus?.must == true
    }

    /// The must mark is the owner's: the agent never sets it (D-484).
    public static func setMust(_ office: OfficeData, _ number: Int, _ must: Bool, _ actor: OfficeActor) -> OfficeResult {
        if actor != .owner {
            return .refused(office, .ownerOnly)
        }

        guard let card = office.findCard(number), let focus = card.focus else {
            return .refused(office, .notFound)
        }

        if must && focus.list != .today {
            return setMust(setFocus(office, number, .today, actor: actor).office, number, must, actor)
        }

        return OfficeCards.replace(office, card.with { $0.focus = focus.with { $0.must = must } })
    }

    /// The cards of one focus list in their order, done ones included.
    public static func list(_ office: OfficeData, _ list: FocusList) -> [OfficeCard] {
        office.cards
            .filter { $0.focus?.list == list }
            .stableSorted { ($0.focus!.order, $0.number) < ($1.focus!.order, $1.number) }
    }

    /// How full the day is: cards taken for today and how many of them are done.
    public static func today(_ office: OfficeData) -> (taken: Int, done: Int) {
        let today = list(office, .today)
        return (today.count, today.filter { $0.status == .done }.count)
    }

    /// How full the day is against the norm of this environment and against the sum of the norms
    /// of all environments: the capacity of the person (D-491). Going over is only shown, never refused.
    public static func load(_ office: OfficeData, _ others: [OfficeData]) -> DayLoad {
        let (taken, done) = today(office)
        return DayLoad(
            taken,
            done,
            office.dailyNorm,
            taken + others.map { today($0).taken }.reduce(0, +),
            office.dailyNorm + others.map(\.dailyNorm).reduce(0, +),
            !others.isEmpty)
    }

    /// Sets how many cards a day holds in this environment (D-491). A norm is at least one card and
    /// at most maxDailyNorm; a number outside is brought to the nearest end.
    public static func setDailyNorm(_ office: OfficeData, _ norm: Int) -> OfficeResult {
        OfficeResult(office.with { $0.dailyNorm = min(max(norm, 1), maxDailyNorm) })
    }

    /// The owner ends the day: what is not done goes to tomorrow (D-484).
    public static func closeDay(_ office: OfficeData) -> OfficeData {
        let carried = list(office, .today)
            .filter { $0.status != .done }
            .map { card in card.with { $0.focus = card.focus!.with { $0.list = .tomorrow } } }
        return reorder(office, list(office, .tomorrow) + carried)
    }

    /// Brings focus to this date. On a new day Tomorrow becomes Today, what was not done today stays
    /// in Today, done cards leave focus, and on a new week "later this week" is cleared. Then the
    /// repeating cards whose day has come step in. Safe to call on every read.
    public static func roll(_ office: OfficeData, _ today: DateOnly) -> OfficeData {
        var rolled = office
        if let day = office.day, today > day {
            let newWeek = weekStart(today) > weekStart(day)

            // What was not done stays a promise, ahead of what was planned for the new day.
            let todayList = (list(office, .today) + list(office, .tomorrow))
                .map { shift($0, newWeek) }
                .filter { $0.focus != nil }
            let cards = office.cards.map { shift($0, newWeek) }
            rolled = reorder(office.with { $0.cards = cards }, todayList)
        }

        return arrive(rolled.with { $0.day = today }, today)
    }

    /// Skips this time of a repeating card: it leaves focus and comes back next time, with no debt.
    public static func skip(_ office: OfficeData, _ number: Int, _ today: DateOnly) -> OfficeResult {
        guard let card = office.findCard(number) else {
            return .refused(office, .notFound)
        }

        if card.repeats == .none {
            return .refused(office, .notRepeating)
        }

        return OfficeCards.replace(office, card.with {
            $0.status = .backlog
            $0.focus = nil
            $0.doneAt = nil
            $0.repeatsOn = nextRepeat(card.repeats, today)
        })
    }

    /// Turns the repeat on or off. A card that starts repeating comes into focus at once: a daily one
    /// today, a weekly one this week.
    public static func setRepeat(_ office: OfficeData, _ number: Int, _ repeats: CardRepeat, _ today: DateOnly) -> OfficeResult {
        guard let card = office.findCard(number) else {
            return .refused(office, .notFound)
        }

        var changed = card
        changed.repeats = repeats
        if repeats == .none {
            changed.repeatsOn = nil
        } else if card.repeats != repeats {
            changed.repeatsOn = card.status == .done || card.focus != nil ? nextRepeat(repeats, today) : today
        }

        return OfficeResult(arrive(OfficeCards.replace(office, changed).office, today), number: number)
    }

    /// The day a repeating card comes back after it was done or skipped on this day.
    public static func nextRepeat(_ repeats: CardRepeat, _ from: DateOnly) -> DateOnly? {
        switch repeats {
        case .daily: return from.addingDays(1)
        case .weekly: return weekStart(from).addingDays(7)
        case .none: return nil
        }
    }

    /// Monday of the week of this date.
    public static func weekStart(_ date: DateOnly) -> DateOnly {
        date.addingDays(-(date.isoWeekday - 1))
    }

    private static func statusRank(_ card: OfficeCard) -> Int {
        card.status == .todo ? 0 : 1
    }

    private static func shift(_ card: OfficeCard, _ newWeek: Bool) -> OfficeCard {
        // A repeating card done on an earlier day waits in the backlog for its next time.
        if card.status == .done && card.repeats != .none && card.repeatsOn != nil {
            return card.with {
                $0.status = .backlog
                $0.doneAt = nil
                $0.focus = nil
            }
        }

        guard let focus = card.focus else {
            return card
        }

        if card.status == .done {
            return card.with { $0.focus = nil }
        }

        switch focus.list {
        case .tomorrow: return card.with { $0.focus = focus.with { $0.list = .today } }
        case .week where newWeek: return card.with { $0.focus = nil }
        default: return card
        }
    }

    /// Repeating cards whose day has come: a daily one joins Today at the end, a weekly one comes
    /// first in "later this week" (D-507). Each time starts with its checklist open again (D-518).
    /// Only a card out of focus comes back: a card still in focus is this time, not yet done, and
    /// keeps its ticks, its must mark and its place. Either way the next day is set at once, so a
    /// time that was not done comes back on its next day (D-520). Arrive is not a person: it acts
    /// as the agent, so it could never take a must card out of Today.
    private static func arrive(_ office: OfficeData, _ today: DateOnly) -> OfficeData {
        var changed = office
        // An older Office cleared the day when the card came; such a card gets its next day here.
        for lost in office.cards where lost.repeats != .none && lost.repeatsOn == nil && lost.status != .done {
            changed = OfficeCards.replace(changed, lost.with { $0.repeatsOn = nextRepeat(lost.repeats, today) }).office
        }

        let due = changed.cards
            .filter { card in
                card.repeats != .none && card.status != .done && (card.repeatsOn.map { $0 <= today } ?? false)
            }
            .sorted { $0.number < $1.number }

        for card in due {
            let next = nextRepeat(card.repeats, today)
            if card.focus != nil {
                changed = OfficeCards.replace(changed, card.with { $0.repeatsOn = next }).office
                continue
            }

            let settled = OfficeCards.replace(changed, card.with {
                $0.repeatsOn = next
                $0.description = Checklist.reset(card.description)
            }).office
            let target: FocusList = card.repeats == .daily ? .today : .week
            let first = target == .week ? list(settled, .week).first { $0.number != card.number }?.number : nil
            changed = setFocus(settled, card.number, target, before: first, actor: .agent).office
        }

        return changed
    }

    /// Writes the order of one list as 0, 1, 2… for the cards given; other cards stay as they are.
    private static func reorder(_ office: OfficeData, _ ordered: [OfficeCard]) -> OfficeData {
        var placed: [Int: OfficeCard] = [:]
        for (index, card) in ordered.enumerated() {
            placed[card.number] = card.with { $0.focus = card.focus!.with { $0.order = index } }
        }

        var cards = office.cards.map { placed[$0.number] ?? $0 }
        cards += ordered.filter { card in !office.cards.contains { $0.number == card.number } }.compactMap { placed[$0.number] }
        return office.with { $0.cards = cards }
    }
}
