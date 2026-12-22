import Foundation

/// When the island opens by itself (D-161): for a moment, when a session limit reaches its next step
/// on the way up. The steps are the ones that colour the ring (D-613), so the island opens when the
/// colour changes. The numbers are then in front of the person without a hover.
public enum IslandReveal {
    public static let showFor: TimeInterval = 2

    /// The environments whose limit reached a higher step between two sets of numbers. Going down
    /// after a reset is good news and says nothing. Numbers that were not known before, on the first
    /// report or after they went stale, do not count: the island would otherwise open every time
    /// Claude Code starts talking again.
    public static func risen(_ before: [CardState], _ after: [CardState]) -> [String] {
        after.filter { card in
            guard let was = step(before.first { $0.environment == card.environment }), let now = step(card) else {
                return false
            }
            return now > was
        }.map(\.environment)
    }

    private static func step(_ card: CardState?) -> LimitStep? {
        guard let row = card?.iconRow, row.tone != .unknown else { return nil }
        return BranchChips.tone(row.percent)
    }
}
