using System.Windows.Controls;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// A session whose program did not start (D-421, D-665): the frame of its terminal stays, and a red
/// strip in the place of its input says what is missing and why. What can be done stands first in the
/// keys line.
sealed partial class TerminalPanel
{
    private readonly WordStrip _problemStrip = new();

    private void ShowProblem(StartProblem? problem, TerminalView view)
    {
        if (problem is not { } reason)
        {
            _problemStrip.Hide();
            return;
        }

        PutStrip(_problemStrip.Frame);
        var words = StartWords.Of(reason, view.Shell, FolderOf(view), view.Program, view.ProblemCode);
        _problemStrip.Say(words.Title, words.Text, "Destructive");
    }

    /// The pairs of a session with no program; none for a session that runs.
    private IReadOnlyList<KeyAction> ProblemPairs(TerminalView view)
    {
        if (view.Problem is not { } problem)
        {
            return [];
        }

        Action Run(KeyPair pair) => Aiko.Core.Series.InputMap.ActionOf(pair.Key, [InputAction.Open, InputAction.Delete, InputAction.OpenFile]) switch
        {
            InputAction.Delete => () => RowClosed?.Invoke(view.SessionId!),
            InputAction.OpenFile when problem == StartProblem.Failed => () => LogAsked?.Invoke(),
            InputAction.OpenFile => () => InstallPageAsked?.Invoke(),
            _ => () => RetryAsked?.Invoke(),
        };
        return [.. MainKeys.NotStarted(problem).Select(pair => new KeyAction(pair, Run(pair)))];
    }

    private static string FolderOf(TerminalView view) =>
        view.Groups.FirstOrDefault(group => group.Rows.Any(row => row.Id == view.SessionId))?.Folder ?? "";

    /// A strip stands over the input: between the terminal and the editor. False: it stood there already.
    private bool PutStrip(TitledFrame strip)
    {
        if (strip.Parent is not null || _terminalSide is not DockPanel side)
        {
            return false;
        }

        DockPanel.SetDock(strip, Dock.Bottom);
        side.Children.Insert(side.Children.IndexOf(_terminalFrame), strip);
        return true;
    }
}
