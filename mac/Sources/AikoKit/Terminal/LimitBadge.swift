import Foundation

/// The one percentage in the title bar of the terminal: the limit that is closer to its end (D-296).
/// The tab of an environment names it only near the end (D-569).
public struct LimitBadge: Sendable, Equatable {
    public let kind: LimitKind
    public let percent: Int
    public let tone: LimitTone

    /// When the named window turns over; nil when it is not known.
    public var resetsAt: Date?

    public init(kind: LimitKind, percent: Int, tone: LimitTone, resetsAt: Date? = nil) {
        self.kind = kind
        self.percent = percent
        self.tone = tone
        self.resetsAt = resetsAt
    }

    private static let kinds: [LimitKind] = [.fiveHour, .sevenDay]

    /// From the percent where the limit takes its colour, the tab names it: one border for the
    /// number and the colour. Below it the tab keeps only its name, and the card under the mouse has
    /// both limits.
    public var near: Bool { percent >= CardState.cautionFrom }

    /// Nil when nothing is known. When both windows are equally full, the five hour one is named:
    /// it is the one that turns over first.
    public static func forSnapshot(_ snapshot: LimitSnapshot, _ now: Date) -> LimitBadge? {
        var fullest: LimitStatus?
        for kind in kinds {
            if let status = snapshot.statusAt(now, kind), status.percent > (fullest?.percent ?? -1) {
                fullest = status
            }
        }

        guard let chosen = fullest else { return nil }
        return LimitBadge(
            kind: chosen.kind,
            percent: chosen.percent,
            tone: CardState.toneFor(chosen.percent, snapshot.freshnessAt(now)),
            resetsAt: chosen.isReset ? nil : snapshot.windowResetsAt(chosen.kind))
    }

    /// What the tab says of its limit: nothing while it is far from the end; then «82%», and in the
    /// widest tab also when the limit is free again, «82% до 16:40» or «91% до пт». The time says
    /// which limit it is: hours are the five hour window, a day is the week.
    public func label(_ form: TitleTabForm, _ now: Date, _ timeZone: TimeZone = .current) -> String? {
        guard near else { return nil }

        let text = "\(percent)%"
        guard form == .full, let reset = resetsAt, reset > now else { return text }
        return text + " " + Strings.format(Strings.limitUntil, Self.until(reset, now, timeZone))
    }

    /// The moment a limit is free again: the clock when it is today, the day of the week otherwise.
    public static func until(_ reset: Date, _ now: Date, _ timeZone: TimeZone = .current) -> String {
        var calendar = Calendar(identifier: .gregorian)
        calendar.timeZone = timeZone
        guard !calendar.isDate(reset, inSameDayAs: now) else { return CardText.clock(reset, timeZone) }

        switch calendar.component(.weekday, from: reset) {
        case 2: return Strings.dayMonShort
        case 3: return Strings.dayTueShort
        case 4: return Strings.dayWedShort
        case 5: return Strings.dayThuShort
        case 6: return Strings.dayFriShort
        case 7: return Strings.daySatShort
        default: return Strings.daySunShort
        }
    }
}
