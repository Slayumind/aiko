namespace Aiko.Core.Terminal;

/// What the red strip of a session with no program says (D-421, D-665): what is missing, then why and
/// what became of the talk. Rows: spec/cases/terminal-window, "startWords".
public sealed record StartWords(string Title, string Text)
{
    /// program is the agent of the session in a sentence; error is what Windows gave for a program that
    /// is there and did not run.
    public static StartWords Of(StartProblem problem, bool shell, string folder, string program, int? error = null)
    {
        if (problem == StartProblem.FolderGone)
        {
            return new(string.Format(Strings.TerminalFolderGoneTitle, ShellAsk.FolderName(folder)), shell ? Strings.TerminalFolderGoneShell : Strings.TerminalFolderGoneBody);
        }

        return new(
            shell ? Strings.TerminalShellNotStartedTitle : string.Format(Strings.TerminalNotStartedTitle, program),
            problem == StartProblem.Failed && error is { } code ? string.Format(Strings.TerminalStartFailedBody, code) : string.Format(Strings.TerminalNotStartedBody, program));
    }
}
