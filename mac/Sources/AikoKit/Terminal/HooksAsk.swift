import Foundation

/// Where the review of the hooks of Aiko stands in one session (D-649).
public enum HooksAsk: Sendable, Equatable {
    /// Nothing to ask: the agent asks nothing, or its hooks have run.
    case none

    /// The person has not answered yet.
    case asking

    /// The command of the list is in the line of the agent; the person goes on there.
    case opened

    /// Put off: the agent answers without the rules of Aiko.
    case later
}

/// The words of the strip over the input.
///
/// The twin of HooksAsk.cs.
public enum HooksWords {
    /// What the person would type to see the list of hooks. Enter is theirs to press.
    public static let command = "/hooks"

    public static func title(_ ask: HooksAsk, _ agent: String) -> String {
        switch ask {
        case .opened: Strings.format(Strings.hooksOpenedTitle, agent)
        case .later: Strings.format(Strings.hooksLaterTitle, agent)
        default: Strings.format(Strings.hooksAskTitle, agent)
        }
    }

    public static func text(_ ask: HooksAsk, _ agent: String) -> String {
        switch ask {
        case .opened: Strings.format(Strings.hooksOpenedText, agent)
        case .later: Strings.format(Strings.hooksLaterText, agent)
        default: Strings.format(Strings.hooksAskText, agent)
        }
    }
}
