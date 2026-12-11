import AikoKit
import SwiftUI

/// The quiet orange of an environment near the end of its limit (D-537, D-538, D-613), the twin of
/// LimitTint.cs. The session list, the frame of the terminal and the tab of the environment take
/// their colours from here; the views animate the change over Motion.unfold. Icons and the colours
/// of states keep their own.
enum LimitTint {
    /// The name of a session, of the environment on its tab, and of the session over the terminal.
    static func name(_ near: Bool) -> Color { near ? Theme.caution : Theme.ink }

    /// The second line of a row and the key of a new session.
    static func second(_ near: Bool) -> Color { near ? Theme.limitCloseMuted : Theme.muted }

    /// The name of a folder in the list.
    static func folder(_ near: Bool) -> Color { near ? Theme.limitCloseMuted : Theme.muted }

    /// The name and the second line of a sleeping session (D-538).
    static func asleep(_ near: Bool) -> Color { near ? Theme.limitCloseMuted : Theme.quietText }

    /// The frame of the terminal.
    static func line(_ near: Bool) -> Color { near ? Theme.limitLineClose : Theme.hairline }
}

extension TerminalState {
    /// The environment shown is near the end of its limit (WindowSignals.nearLimit).
    var nearLimit: Bool {
        WindowSignals.nearLimit(tabs.first(where: \.selected)?.tone ?? .unknown, office: office != nil)
    }
}

extension View {
    /// The fade of the colour of a limit near its end.
    func limitTint(_ near: Bool) -> some View {
        animation(Motion.curve(Motion.standard, Motion.unfold), value: near)
    }
}
