/// The key of a hold that was confirmed is spent until it goes up. The step it confirmed hands the
/// keys to something else, the next session or a field, and the system goes on repeating the key
/// that is still down. Rows: spec/cases/series, "spent". The twin of SpentHold.cs.
public struct SpentHold: Sendable {
    /// The key is spent: its repeats belong to nobody.
    public private(set) var spent = false

    public init() {}

    /// A hold was confirmed, by the key or by the mouse: only a key that is down is spent.
    public mutating func confirm(keyDown: Bool) {
        spent = keyDown
    }

    /// The key went down, or the system repeated it. True when nobody must get it. A first press
    /// means the key went up unseen, in another window.
    public mutating func down(isRepeat: Bool) -> Bool {
        spent = spent && isRepeat
        return spent
    }

    public mutating func up() {
        spent = false
    }
}
