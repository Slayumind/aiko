import Foundation

/// A deck in a day or in the window; deck nil is «other»: work outside the folders of the decks.
public struct SpendPart: Sendable, Equatable {
    public let deck: String?
    public let weight: Double

    public init(_ deck: String?, _ weight: Double) {
        self.deck = deck
        self.weight = weight
    }
}

/// One day of the spend picture: a division per deck, the biggest at the bottom, «other» last.
public struct SpendDay: Sendable, Equatable {
    public let day: DateOnly
    public let parts: [SpendPart]

    public init(_ day: DateOnly, _ parts: [SpendPart]) {
        self.day = day
        self.parts = parts
    }

    public var total: Double { parts.reduce(0) { $0 + $1.weight } }
}

/// A row of a cut on the right: a name and its weight. Release rows carry their deck.
public struct SpendRow: Sendable, Equatable {
    public let name: String
    public let weight: Double
    public let deck: String?
    public let environment: String?

    public init(_ name: String, _ weight: Double, deck: String? = nil, environment: String? = nil) {
        self.name = name
        self.weight = weight
        self.deck = deck
        self.environment = environment
    }
}

/// The spend picture of a window (D-556): days, the weights of the environments, and the cuts by
/// deck, release, skill and subagent. Environment: one environment picked, or nil for both.
public struct SpendView: Sendable, Equatable {
    public var days: [SpendDay]
    public var environments: [SpendRow] = []
    public var decks: [SpendPart] = []
    public var releases: [SpendRow] = []
    public var skills: [SpendRow] = []
    public var agents: [SpendRow] = []

    /// What each agent spent: Claude, Codex. Their tokens are in the one sum with the same weights: it is
    /// the size of the work, not money.
    public var providers: [SpendRow] = []
    public var environment: String?

    public var total: Double { days.reduce(0) { $0 + $1.total } }

    public var isEmpty: Bool { total <= 0 }
}

/// Spend in the unit of the dashboard (D-556): tokens weighted by price, so the most expensive work
/// leads, not the longest conversation. Both environments: millions of weighted tokens; one picked:
/// its share in percent. Rows: spec/cases/spend-journal, "view". The twin of SpendBoard.cs.
public enum SpendBoard {
    /// How many rows a cut shows.
    private static let cutRows = 6

    /// The weights of D-556: cache read ×0.1, cache write ×1.25, output ×5, Sonnet ×0.6 of Opus.
    /// Haiku ×0.2 is our guess: Anthropic does not publish how tokens turn into a share of the plan.
    public static func weight(_ count: SpendCount) -> Double {
        let tokens = Double(count.input) + Double(count.cacheWrite) * 1.25 + Double(count.cacheRead) * 0.1 + Double(count.output) * 5
        return modelFactor(count.model) * tokens
    }

    public static func modelFactor(_ model: String) -> Double {
        let name = model.lowercased()
        return name.contains("sonnet") ? 0.6 : name.contains("haiku") ? 0.2 : 1
    }

    /// The window of days to today, of one environment or both.
    public static func view(_ counts: [SpendCount], _ today: DateOnly, days: Int, environment: String?) -> SpendView {
        let all = inWindow(counts, today, days)
        let mine = environment == nil ? all : all.filter { $0.environment == environment }

        let decks = weighed(mine) { $0.deck }.map { SpendPart($0.key, $0.weight) }
            .stableSorted { ($0.deck == nil ? 1 : 0, -$0.weight) < ($1.deck == nil ? 1 : 0, -$1.weight) }
        let order = decks.map(\.deck)
        let byDay = Dictionary(grouping: mine, by: \.day)
        let columns = (0..<days).map { at -> SpendDay in
            let day = today.addingDays(1 - days + at)
            let parts = weighed(byDay[day.text] ?? []) { $0.deck }.map { SpendPart($0.key, $0.weight) }
            return SpendDay(day, parts.stableSorted { (order.firstIndex(of: $0.deck) ?? 0) < (order.firstIndex(of: $1.deck) ?? 0) })
        }

        var view = SpendView(days: columns)
        view.environments = weighed(all) { $0.environment }.map { SpendRow($0.key, $0.weight) }.stableSorted { $0.weight > $1.weight }
        view.decks = decks
        view.releases = releases(mine)
        view.skills = top(weighed(mine.filter { $0.skill != nil }) { $0.skill ?? "" }.map { SpendRow($0.key, $0.weight) })
        view.agents = top(weighed(mine.filter { $0.agent != nil }) { $0.agent ?? "" }.map { SpendRow($0.key, $0.weight) })
        view.providers = top(weighed(mine) { $0.provider }.map { SpendRow($0.key, $0.weight) })
        view.environment = environment
        return view
    }

    /// A weight in the words of the dashboard: «1 234 млн», «4,2 млн», «<1 млн» for both
    /// environments, «12%» or «<1%» as a share of the picked one.
    public static func words(_ weight: Double, _ view: SpendView) -> String {
        view.environment == nil ? Strings.format(Strings.spendMillions, number(weight, view)) : number(weight, view)
    }

    /// The number over a column: as words without the unit, which the head of the panel names.
    public static func short(_ weight: Double, _ view: SpendView) -> String {
        number(weight, view)
    }

    /// Whether a day has its name under its column: every day of a week, and in 30 days Mondays and
    /// today. A column of 30 days is narrower than a name, so a Monday right before today has none.
    public static func named(_ day: DateOnly, _ today: DateOnly, days: Int) -> Bool {
        days == 7 || day == today || (day.isoWeekday == 1 && today.daysSinceEpoch - day.daysSinceEpoch > 2)
    }

    /// The weight of each deck of each environment in the window, for the column of decks.
    public static func byDeck(_ counts: [SpendCount], _ today: DateOnly, days: Int) -> [DeckId: Double] {
        let inDecks = inWindow(counts, today, days).filter { $0.deck != nil }
        return Dictionary(uniqueKeysWithValues: weighed(inDecks) { DeckId($0.environment, $0.deck ?? "") }.map { ($0.key, $0.weight) })
    }

    private static func inWindow(_ counts: [SpendCount], _ today: DateOnly, _ days: Int) -> [SpendCount] {
        // Days as "2026-12-09" stand in the order of their text.
        let window = today.addingDays(1 - days).text...today.text
        return counts.filter { window.contains($0.day) }
    }

    private static func top(_ rows: [SpendRow]) -> [SpendRow] {
        Array(rows.stableSorted { $0.weight > $1.weight }.prefix(cutRows))
    }

    /// A release is one row of its environment, whatever folders its work came from: its deck is the
    /// deck that spent most on it (Cyberlution, hole 18). The same number in two environments is two
    /// releases.
    private static func releases(_ counts: [SpendCount]) -> [SpendRow] {
        let withRelease = counts.filter { $0.release != nil }
        let rows = weighed(withRelease) { PlanKey($0.environment, $0.release ?? 0) }.map { group -> SpendRow in
            let own = withRelease.filter { $0.environment == group.key.environment && $0.release == group.key.number }
            let deck = weighed(own) { $0.deck }.stableSorted { $0.weight > $1.weight }.first?.key ?? nil
            return SpendRow(String(group.key.number), group.weight, deck: deck, environment: group.key.environment)
        }
        return top(rows)
    }

    /// The counts by a key with their weights, the keys in the order they come.
    private static func weighed<Key: Hashable>(_ counts: [SpendCount], _ key: (SpendCount) -> Key) -> [(key: Key, weight: Double)] {
        var places: [Key: Int] = [:]
        var groups: [(key: Key, weight: Double)] = []
        for count in counts {
            let name = key(count)
            if let at = places[name] {
                groups[at].weight += weight(count)
            } else {
                places[name] = groups.count
                groups.append((name, weight(count)))
            }
        }

        return groups
    }

    private static func number(_ weight: Double, _ view: SpendView) -> String {
        if view.environment != nil {
            let share = view.total <= 0 ? 0 : 100 * weight / view.total
            return share >= 1 ? "\(Int(share.rounded()))%" : "<1%"
        }

        let millions = weight / 1_000_000
        return millions >= 1 ? written(millions, digits: millions >= 10 ? 0 : 1) : "<1"
    }

    /// A number in the language of the window: «1 234», "1,234", «4,2», "4.2".
    private static func written(_ value: Double, digits: Int) -> String {
        let russian = Strings.language == .russian
        let formatter = NumberFormatter()
        formatter.locale = Locale(identifier: "en_US_POSIX")
        formatter.numberStyle = .decimal
        formatter.usesGroupingSeparator = true
        formatter.groupingSize = 3
        formatter.groupingSeparator = russian ? "\u{A0}" : ","
        formatter.decimalSeparator = russian ? "," : "."
        formatter.roundingMode = .halfUp
        formatter.minimumFractionDigits = digits
        formatter.maximumFractionDigits = digits
        return formatter.string(from: NSNumber(value: value)) ?? ""
    }
}
