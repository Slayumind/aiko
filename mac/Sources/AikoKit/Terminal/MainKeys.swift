import Foundation

/// The pairs of a page that stands in place of a terminal (D-609): a session that stopped, one that
/// did not start, the question before every session stops. Their keys work while the page is shown,
/// because no terminal takes the keys then. Rows: spec/cases/terminal-window, "mainKeys". The twin
/// of MainKeys.cs.
public enum MainKeys {
    /// The program of the session ended: Enter starts it again where it was.
    public static var resume: KeyPair { KeyPair(InputMap.key(.open), Strings.terminalResume, tone: .ready) }

    /// The session has no terminal: what can be done about it. Nothing brings a folder back, so there the
    /// line has only its own keys: the session closes with the key of every session.
    public static func notStarted(_ problem: StartProblem?) -> [KeyPair] {
        switch problem {
        case .folderGone: return []
        case .failed: return [again, KeyPair(InputMap.key(.openFile), Strings.terminalOpenLog)]
        default: return [again, KeyPair(InputMap.key(.openFile), Strings.terminalHowToInstall)]
        }
    }

    /// Before every session stops: Space held stops them, red as every step that ends work; Esc
    /// keeps them.
    public static func stop(_ question: StopQuestion) -> [KeyPair] {
        [KeyPairs.held(question.stop), KeyPair(InputMap.key(.back), question.keep)]
    }

    private static var again: KeyPair { KeyPair(InputMap.key(.open), Strings.terminalStartAgain, tone: .ready) }
}
