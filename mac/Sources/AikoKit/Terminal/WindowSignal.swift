import Foundation

/// What the colour of the terminal window says about the chosen environment (D-435, D-441).
public enum WindowSignal: Sendable, Equatable {
    /// Nothing needs the person and nothing runs: the window has no colour.
    case quiet
    case working
    case stopped
    case waiting
}

public enum WindowSignals {
    /// A question has to be answered now, so it goes first, then a session that stopped by itself,
    /// then work. A limit near its end does not colour the window: see nearLimit (D-537).
    public static func of(_ sessions: [RowState]) -> WindowSignal {
        if sessions.contains(.waiting) { return .waiting }
        if sessions.contains(.stopped) { return .stopped }
        if sessions.contains(.working) { return .working }
        return .quiet
    }

    /// The environment shown is near the end of its limit, from 90 %: its name, the frame of the
    /// terminal and the texts of the session list turn quiet violet (D-537). With the Office open
    /// no environment is shown.
    public static func nearLimit(_ tone: LimitTone, office: Bool) -> Bool {
        !office && tone == .critical
    }
}
