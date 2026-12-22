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
    /// The most important state of the sessions in the one order of the signs (D-584): a session
    /// that stopped by itself first, then a question, then work. A turn ended and asleep sessions
    /// leave the window quiet. A limit near its end does not colour the window: see step (D-537).
    public static func of(_ sessions: [RowState]) -> WindowSignal {
        let signs = sessions.filter { [.stopped, .waiting, .working].contains($0) }.compactMap(StateSigns.of)
        switch StateSigns.mostImportant(signs) {
        case .stopped: return .stopped
        case .asksYou: return .waiting
        case .working: return .working
        default: return .quiet
        }
    }

    /// The step of the limit of the environment shown, by its percent (D-537, D-608, D-613): the
    /// names of the folders, the frame of the terminal and its title. Numbers that are old or not
    /// there yet colour nothing, and with the Office open no environment is shown.
    public static func step(_ tone: LimitTone, percent: Int?, office: Bool) -> LimitStep {
        office || tone == .unknown ? .plain : BranchChips.tone(percent)
    }
}

/// The step of a limit (D-608, D-613): none, near (yellow), close (orange), reached (red).
public enum LimitStep: Sendable, Comparable {
    case plain, near, close, reached
}
