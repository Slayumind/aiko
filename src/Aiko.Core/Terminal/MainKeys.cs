using Aiko.Core.Series;

namespace Aiko.Core.Terminal;

/// The pairs of a page that stands in place of a terminal (D-609): a session that stopped, one that
/// did not start, the question before every session stops. They were buttons in frames; now they are
/// pairs «key action» as everywhere, and their keys work while the page is shown, because no
/// terminal takes the keys then. Rows: spec/cases/terminal-window, "mainKeys".
public static class MainKeys
{
    /// The program of the session ended: Enter starts it again where it was.
    public static KeyPair Resume => new(InputMap.Key(InputAction.Open), Strings.TerminalResume, KeyTone.Ready);

    /// The session has no terminal: what can be done about it. Nothing brings a folder back, so there the
    /// line has only its own keys: the session closes with the key of every session.
    public static IReadOnlyList<KeyPair> NotStarted(StartProblem? problem) => problem switch
    {
        StartProblem.FolderGone => [],
        StartProblem.Failed => [Again, new(InputMap.Key(InputAction.OpenFile), Strings.TerminalOpenLog)],
        _ => [Again, new(InputMap.Key(InputAction.OpenFile), Strings.TerminalHowToInstall)],
    };

    /// Before every session stops: Space held stops them, red as every step that ends work; Esc
    /// keeps them.
    public static IReadOnlyList<KeyPair> Stop(StopQuestion question) =>
        [KeyPairs.Held(question.Stop), new(InputMap.Key(InputAction.Back), question.Keep)];

    private static KeyPair Again => new(InputMap.Key(InputAction.Open), Strings.TerminalStartAgain, KeyTone.Ready);
}
