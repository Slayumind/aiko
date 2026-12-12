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
    /// terminal and the texts of the session list take the quiet colour of the limit (D-537, D-613). With the Office open
    /// no environment is shown.
    public static func nearLimit(_ tone: LimitTone, office: Bool) -> Bool {
        !office && tone == .critical
    }

    /// The step of the limit of the environment shown, by its percent (D-608, D-613): yellow from
    /// 75 %, orange from 90 %, red at 100 %. Numbers that are old or not there yet
    /// colour nothing, and with the Office open no environment is shown. The views still read
    /// nearLimit: they move to the steps with the window of two branches (AIKO-577).
    public static func step(_ tone: LimitTone, percent: Int?, office: Bool) -> LimitStep {
        guard !office, tone != .unknown, let percent else { return .plain }
        if percent >= TrayMood.asleepAt { return .reached }
        if percent >= TrayMood.tiredAt { return .close }
        if percent >= 75 { return .near }
        return .plain
    }
}

/// The step of a limit (D-608, D-613): none, near (yellow), close (orange), reached (red).
public enum LimitStep: Sendable, Equatable {
    case plain, near, close, reached
}
