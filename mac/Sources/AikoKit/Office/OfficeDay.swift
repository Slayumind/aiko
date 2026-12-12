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

    /// Today already holds the norm of all environments: one more card goes over it.
    public var full: Bool { hasOthers ? bothTaken >= bothNorm : taken >= norm }
}

/// The row of horizons and the day (D-575, D-588): Today is a promise, Tomorrow a forecast, Week an
/// intent for the end of the week, Later the queue. Repeating cards come into the row by themselves
/// (D-507). Nothing here reads a clock: the caller passes the date, so every rule is a test.
public enum OfficeDay {
    /// The most cards a daily norm can hold: a number past it is a typo, not a plan.
    public static let maxDailyNorm = 50

    /// The near part of the row: what the Plan shows in the day scale.
    public static let near: [Horizon] = [.today, .tomorrow, .week]

    /// The row a card steps along with Shift+←→: done is reached only by «done» (D-588).
    public static let steps: [Horizon] = [.today, .tomorrow, .week, .later]

    /// Moves every open card of a release to a horizon at once, each in its order: the nearer
    /// horizon first, then the order there. A card already there keeps its place. Count says how
    /// many cards came.
    public static func moveRelease(_ office: OfficeData, _ release: Int, _ when: Horizon, _ now: OfficeMoment) -> OfficeResult {
        if office.findRelease(release) == nil {
            return .refused(office, .notFound)
        }

        let numbers = office.cards
            .filter { $0.release == release && !$0.done && $0.when != when }
            .inRow()
            .map(\.number)
        let changed = numbers.reduce(office) { OfficeCards.move($0, $1, when, now).office }
        return OfficeResult(changed, count: numbers.count, number: release)
    }

    /// One step along the row (Shift+←→): -1 nearer, +1 farther. A done card and a step past Today or
    /// Later are refused: «done» is a decision of its own (D-480).
    public static func step(_ office: OfficeData, _ number: Int, _ direction: Int, _ now: OfficeMoment) -> OfficeResult {
        guard let card = office.findCard(number) else {
            return .refused(office, .notFound)
        }

        guard let from = steps.firstIndex(of: card.when), steps.indices.contains(from + direction.signum()) else {
            return .refused(office, .edge)
        }
        return OfficeCards.move(office, number, steps[from + direction.signum()], now)
    }

    /// The cards of one horizon in their order. Today also holds the cards done on the day of the
    /// Office: a card done today keeps its tick there until the day is over (D-588).
    public static func list(_ office: OfficeData, _ when: Horizon) -> [OfficeCard] {
        ordered(office.cards.filter { $0.when == when || (when == .today && doneOn($0, office.day)) })
    }

    /// A done card that was done on this day, by the clock of the place it was done in.
    public static func doneOn(_ card: OfficeCard, _ day: DateOnly?) -> Bool {
        guard card.done, let at = card.doneAt, let day else { return false }
        return at.day == day
    }

    /// The cards of a horizon that are not done: the day lists before a roll, the queue of Later.
    public static func open(_ office: OfficeData, _ when: Horizon) -> [OfficeCard] {
        ordered(office.cards.filter { $0.when == when })
    }

    private static func ordered(_ cards: [OfficeCard]) -> [OfficeCard] {
        cards.stableSorted { ($0.order, $0.number) < ($1.order, $1.number) }
    }

    /// How full the day is: cards taken for today and how many of them are done.
    public static func today(_ office: OfficeData) -> (taken: Int, done: Int) {
        let today = list(office, .today)
        return (today.count, today.filter(\.done).count)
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

    /// Brings the row to this date. On a new day Tomorrow becomes Today behind what was not done
    /// today; on a new week what was not done of Week goes first in Later (D-588). A repeating card
    /// done on an earlier day waits in Later for its next time. Then the repeating cards whose day
    /// has come step in. Safe to call on every read.
    public static func roll(_ office: OfficeData, _ today: DateOnly) -> OfficeData {
        var rolled = office
        if let day = office.day, today > day {
            let newWeek = weekStart(today) > weekStart(day)
            var moved: [Int: OfficeCard] = [:]
            for (index, card) in (open(office, .today) + open(office, .tomorrow)).enumerated() {
                moved[card.number] = card.with {
                    $0.when = .today
                    $0.order = Double(index)
                }
            }

            let missed = newWeek ? open(office, .week) : []
            let head = office.cards.filter { $0.when == .later }.map(\.order).min() ?? 0
            for (index, card) in missed.enumerated() {
                moved[card.number] = card.with {
                    $0.when = .later
                    $0.order = head - Double(missed.count) + Double(index)
                }
            }

            let last = end(office, .later)
            let waiting = office.cards.filter { $0.done && $0.repeats != .none && $0.repeatsOn != nil }
            for (index, card) in waiting.enumerated() {
                moved[card.number] = card.with {
                    $0.when = .later
                    $0.doneAt = nil
                    $0.order = last + Double(index)
                }
            }

            rolled.cards = office.cards.map { moved[$0.number] ?? $0 }
            rolled.carried = newWeek ? missed.count : office.carried
        }

        return arrive(rolled.with { $0.day = today }, today)
    }

    /// Skips this time of a repeating card: it goes to Later and comes back next time, with no debt.
    public static func skip(_ office: OfficeData, _ number: Int, _ today: DateOnly) -> OfficeResult {
        guard let card = office.findCard(number) else {
            return .refused(office, .notFound)
        }

        if card.repeats == .none {
            return .refused(office, .notRepeating)
        }

        return OfficeCards.replace(office, card.with {
            $0.when = .later
            $0.order = card.when == .later ? card.order : end(office, .later)
            $0.doneAt = nil
            $0.repeatsOn = nextRepeat(card.repeats, today)
        })
    }

    /// Turns the repeat on or off. A card that starts repeating comes into the row at once: a daily one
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
            changed.repeatsOn = card.when != .later ? nextRepeat(repeats, today) : today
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

    /// The order just past the last card of a horizon.
    static func end(_ office: OfficeData, _ when: Horizon) -> Double {
        (office.cards.filter { $0.when == when }.map(\.order).max() ?? -1) + 1
    }

    /// Repeating cards whose day has come: a daily one joins Today at the end, a weekly one comes
    /// first in Week (D-507). Each time starts with its checklist open again (D-518). Only a card in
    /// Later comes back: a card nearer in the row is this time, not yet done, and keeps its ticks and
    /// its place. Either way the next day is set at once, so a time that was not done comes back on
    /// its next day (D-520).
    private static func arrive(_ office: OfficeData, _ today: DateOnly) -> OfficeData {
        var changed = office
        // An older Office cleared the day when the card came; such a card gets its next day here.
        for lost in office.cards where lost.repeats != .none && lost.repeatsOn == nil && !lost.done {
            changed = OfficeCards.replace(changed, lost.with { $0.repeatsOn = nextRepeat(lost.repeats, today) }).office
        }

        let due = changed.cards
            .filter { card in card.repeats != .none && !card.done && (card.repeatsOn.map { $0 <= today } ?? false) }
            .stableSorted { $0.number < $1.number }
        for card in due {
            let next = nextRepeat(card.repeats, today)
            if card.when != .later {
                changed = OfficeCards.replace(changed, card.with { $0.repeatsOn = next }).office
                continue
            }

            let settled = OfficeCards.replace(changed, card.with {
                $0.repeatsOn = next
                $0.description = Checklist.reset(card.description)
            }).office
            let when: Horizon = card.repeats == .daily ? .today : .week
            let first = when == .week ? open(settled, .week).first?.number : nil
            // The time is only written on a card that becomes done, and this one does not.
            changed = OfficeCards.move(settled, card.number, when, OfficeMoment(ticks: 0, offsetMinutes: 0), before: first).office
        }

        return changed
    }
}
