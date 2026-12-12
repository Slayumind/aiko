import Foundation

/// A line of the feed of a release: the day a card was done, its title and what it changed for the
/// person, when the one who closed it said so.
public struct FeedLine: Sendable, Equatable {
    public let card: Int
    public let day: DateOnly
    public let title: String
    public let changed: String?
}

/// The feed of a release (D-553, AIKO-626): what each done card gave, in the order they were done,
/// and the draft of the notes of the release made from it. Cases: spec/cases/release-feed. The twin
/// of ReleaseFeed.cs.
public enum ReleaseFeed {
    /// The done cards of the release, the first done first. A day is the day on the clock of the
    /// offset given.
    public static func lines(_ office: OfficeData, _ number: Int, offsetMinutes: Int) -> [FeedLine] {
        office.cards
            .compactMap { card in card.release == number && card.done ? card.doneAt.map { (card: card, at: $0) } : nil }
            .stableSorted { ($0.at, $0.card.number) < ($1.at, $1.card.number) }
            .map { card, at in
                FeedLine(
                    card: card.number, day: OfficeMoment(ticks: at.ticks, offsetMinutes: offsetMinutes).day,
                    title: card.title, changed: card.changed)
            }
    }

    /// The draft of the notes: the name of the release as a heading, then a point per card, its line
    /// of what changed or, without one, its title. Empty when nothing is done.
    public static func draft(_ name: String, _ lines: [FeedLine]) -> String {
        if lines.isEmpty {
            return ""
        }

        return "## \(name)\n\n" + lines.map { "- \($0.changed ?? $0.title)\n" }.joined()
    }
}
