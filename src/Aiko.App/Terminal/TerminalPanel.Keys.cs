using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The keys line at the bottom of the sessions and the keys of the input under the terminal
/// (D-557, D-558). Which pairs stand where is the core's (SessionKeys); a pair does what its key
/// does. The actions of the list are done here, the others go to the host.
sealed partial class TerminalPanel
{
    /// The keys line of the sessions, along the bottom of the window under the list and the terminal.
    /// While a row asks «close?» it has the keys, so Enter and Esc come to the window.
    private readonly KeysLine _sessionKeys = new() { Focusable = true, FocusVisualStyle = null };

    /// The keys of the input, quiet at the right under the terminal: they act on what is written.
    private readonly StackPanel _inputKeys = new()
    {
        Orientation = Orientation.Horizontal,
        HorizontalAlignment = HorizontalAlignment.Right,
        Margin = new Thickness(20, 6, 20, 10),
    };

    /// A pair of the keys line whose action is the host's: fold the list, a new session, the
    /// search, and the keys of the input.
    public event Action<SessionKeyAction>? KeyAsked;

    /// A question in a row went with Esc: the keys go back to the terminal.
    public event Action? KeysBackAsked;

    private void WireKeys()
    {
        _sessionKeys.PreviewKeyDown += QuestionKeyDown;
        _sessionKeys.PreviewKeyUp += QuestionKeyUp;
        _sessionKeys.LostKeyboardFocus += (_, _) => QuestionLostKeys();
    }

    /// The pairs of the keys line for what the list is busy with now.
    private void ShowKeys(TerminalView view)
    {
        var mode = _closing is not null ? ListMode.Closing
            : _renaming is not null ? ListMode.Renaming
            : ListMode.Browse;
        var hasSession = view.SessionId is not null && view.Main == MainView.Terminal;
        _sessionKeys.Show([.. SessionKeys.For(mode, hasSession, view.ListFolded).Select(KeyActionOf)]);
    }

    private KeyAction KeyActionOf(SessionKey key) => key.Action switch
    {
        SessionKeyAction.New => new KeyAction(key.Pair, () => CreateAsked?.Invoke()),
        SessionKeyAction.Rename => new KeyAction(key.Pair, StartRename),
        SessionKeyAction.Close => new KeyAction(key.Pair, AskClose),
        SessionKeyAction.Save => new KeyAction(key.Pair, () => _finishRename?.Invoke(true)),
        SessionKeyAction.Cancel => new KeyAction(key.Pair, () => _finishRename?.Invoke(false)),
        SessionKeyAction.HoldClose => new KeyAction(key.Pair, () => _closeFill?.Press(), () => _closeFill?.Release()),
        SessionKeyAction.Keep => new KeyAction(key.Pair, () => DropQuestion(focusBack: true)),
        _ => new KeyAction(key.Pair, () => KeyAsked?.Invoke(key.Action)),
    };

    /// The keys of the input of the chosen session: voice and the editor for Claude Code, a
    /// command and the search in the output for a command line.
    private readonly DrawGate _inputKeysGate = new();

    private void ShowInputKeys(SessionKind kind)
    {
        if (!_inputKeysGate.Changed(kind))
        {
            return;
        }

        _inputKeys.Children.Clear();
        foreach (var key in SessionKeys.Input(kind))
        {
            var pair = KeysLine.Pair(KeyActionOf(key));
            if (_inputKeys.Children.Count > 0)
            {
                pair.Margin = new Thickness(KeysLine.PairGap, 0, 0, 0);
            }

            _inputKeys.Children.Add(pair);
        }
    }

    /// For the snapshot: the keys line as it is drawn now, to find a pair in it.
    internal FrameworkElement KeysLineForCheck => _sessionKeys;

    /// For --try-row-close: the press and the release of a held pair, as the mouse does them.
    internal static void PressPairForCheck(FrameworkElement pair, bool down) =>
        pair.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
        {
            RoutedEvent = down ? UIElement.MouseLeftButtonDownEvent : UIElement.MouseLeftButtonUpEvent,
        });
}
