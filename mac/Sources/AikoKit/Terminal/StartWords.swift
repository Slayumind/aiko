import Foundation

/// What the red strip of a session with no program says (D-421, D-665): what is missing, then why and
/// what became of the talk. Rows: spec/cases/terminal-window, "startWords". The twin of StartWords.cs.
public struct StartWords: Sendable, Equatable {
    public let title: String
    public let text: String

    /// program is the agent of the session in a sentence. The Mac gives no code for a program that is
    /// there and did not run, so such a session has the words of a missing one.
    public static func of(_ problem: StartProblem, shell: Bool, folder: String, program: String) -> StartWords {
        if problem == .folderGone {
            return StartWords(
                title: Strings.format(Strings.terminalFolderGoneTitle, ShellAsk.folderName(folder)),
                text: shell ? Strings.terminalFolderGoneShell : Strings.terminalFolderGoneBody)
        }

        return StartWords(
            title: shell ? Strings.terminalShellNotStartedTitle : Strings.format(Strings.terminalNotStartedTitle, program),
            text: Strings.format(Strings.terminalNotStartedBody, program))
    }
}
