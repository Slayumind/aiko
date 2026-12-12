import AikoKit
import SwiftUI

/// The colour of an environment as its limit runs out (D-537, D-608, D-613), the twin of
/// LimitTint.cs and LimitSteps.cs: yellow from 75 %, orange from 90 %, red at 100 %. The name over
/// the terminal, the frame of the terminal and the names of the folders take their colours from here;
/// the sessions, their signs and their times keep their own. The views animate the change.
enum LimitTint {
    /// The name of the session over the terminal, and of the environment on its tab.
    static func name(_ step: LimitStep) -> Color {
        switch step {
        case .plain: return Theme.ink
        case .near: return Theme.limitNear
        case .close: return Theme.caution
        case .reached: return Theme.destructive
        }
    }

    /// The name of a folder in the list.
    static func folder(_ step: LimitStep) -> Color {
        switch step {
        case .plain: return Theme.quietText
        case .near: return Theme.limitNearMuted
        case .close: return Theme.limitCloseMuted
        case .reached: return Theme.limitEndMuted
        }
    }

    /// The frame of the terminal.
    static func line(_ step: LimitStep) -> Color {
        switch step {
        case .plain: return Theme.hairline
        case .near: return Theme.limitLineNear
        case .close: return Theme.limitLineClose
        case .reached: return Theme.limitLineEnd
        }
    }
}

extension TerminalState {
    /// The step of the limit of the environment shown (WindowSignals.step).
    var limitStep: LimitStep {
        let tab = tabs.first(where: \.selected)
        return WindowSignals.step(tab?.tone ?? .unknown, percent: tab?.limit?.percent, office: office != nil)
    }
}

extension View {
    /// The fade of the colour of a limit that takes a step.
    func limitTint(_ step: LimitStep) -> some View {
        animation(Motion.curve(Motion.standard, Motion.hover), value: step)
    }
}
