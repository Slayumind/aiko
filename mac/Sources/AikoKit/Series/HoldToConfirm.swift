import Foundation

/// Delete and close confirm only by a hold: Enter or the mouse on the red pair, held for two
/// seconds to delete and one to close a session, fills the strip or the row from left to right
/// (D-557, D-561). Released earlier, or Esc, and
/// nothing happens. The clock comes in, so a test holds without waiting. Rows: spec/cases/series,
/// "hold". The twin of HoldToConfirm.cs.
public final class HoldToConfirm {
    /// How long the key must stay down to delete, in seconds: what is deleted does not come back.
    public static let length: TimeInterval = 2

    /// How long the key must stay down to close a session: it can be found again (D-561).
    public static let closeLength: TimeInterval = 1

    /// How long this hold must last, in seconds.
    public let duration: TimeInterval

    private let now: () -> Date
    private var since: Date?

    /// The hold lasted its time. It stays so until the next press.
    public private(set) var confirmed = false

    public init(length: TimeInterval? = nil, now: @escaping () -> Date) {
        self.now = now
        self.duration = length ?? Self.length
    }

    /// The key or the mouse is down and the hold has not ended yet.
    public var holding: Bool { since != nil && !confirmed }

    /// How full the strip is, from 0 to 1.
    public var progress: Double {
        if confirmed { return 1 }
        guard let since else { return 0 }
        return min(max(now().timeIntervalSince(since) / duration, 0), 1)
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
        guard holding, let since, now().timeIntervalSince(since) >= duration else { return false }
        confirmed = true
        return true
    }
}
