import Foundation

/// Delete and close confirm only by a hold: Space or the mouse on the red pair, held for half a
/// second, fills the strip or the row from left to right (D-557, D-589). Released earlier, or Esc, and
/// nothing happens. The clock comes in, so a test holds without waiting. Rows: spec/cases/series,
/// "hold". The twin of HoldToConfirm.cs.
public final class HoldToConfirm {
    /// How long the key must stay down, in seconds, to delete and to close alike: one gesture (D-589).
    public static let length: TimeInterval = 0.5

    private let now: () -> Date
    private var since: Date?

    /// The hold lasted its time. It stays so until the next press.
    public private(set) var confirmed = false

    public init(now: @escaping () -> Date) {
        self.now = now
    }

    /// The key or the mouse is down and the hold has not ended yet.
    public var holding: Bool { since != nil && !confirmed }

    /// How full the strip is, from 0 to 1.
    public var progress: Double {
        if confirmed { return 1 }
        guard let since else { return 0 }
        return min(max(now().timeIntervalSince(since) / Self.length, 0), 1)
    }

    /// The key went down. The repeats of a held key change nothing.
    public func press() {
        if since != nil && !confirmed { return }
        confirmed = false
        since = now()
    }

    /// The key went up, or Esc: a hold that has not ended is dropped and the strip is empty again.
    public func release() {
        if !confirmed { since = nil }
    }

    /// Asked on every frame while held: true once, at the moment the hold lasted its time.
    @discardableResult
    public func tick() -> Bool {
        guard holding, let since, now().timeIntervalSince(since) >= Self.length else { return false }
        confirmed = true
        return true
    }
}
