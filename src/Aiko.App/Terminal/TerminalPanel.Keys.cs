using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The one keys line at the bottom of the sessions, with the keys of the input at its end (D-557,
/// D-589). Which pairs stand where is the core's (SessionKeys); a pair does what its key does. The
/// actions of the list are done here, the others go to the host.
sealed partial class TerminalPanel
{
    /// The keys line of the sessions, along the bottom of the window under the list and the terminal.
    /// While a row asks «close?» it has the keys, so Space and Esc come to the window.
    private readonly KeysLine _sessionKeys = new() { Focusable = true, FocusVisualStyle = null };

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

    /// The keys line is drawn again only when its pairs change (DrawGate).
    private readonly DrawGate _keysGate = new();

    /// The pairs of the keys line for what the list is busy with now.
    private void ShowKeys(TerminalView view)
    {
        // The question before the agents stop stands in place of the page: only its answers.
        if (view.Ask is not null)
        {
            if (_keysGate.Changed(_askStrip))
            {
                _sessionKeys.Show([.. _mainPairs]);
            }

            return;
        }

        // The question of the guard comes first: the agent stands until it is answered (D-594).
        var mode = Guarding && view.Main == MainView.Terminal ? ListMode.Guarding
            : _closing is not null ? ListMode.Closing
            : _renaming is not null ? ListMode.Renaming
            : view.Main != MainView.Terminal ? ListMode.Browse
            : _hooksHold ? ListMode.Hooks
            : view.Problem is not null ? ListMode.NotStarted
            : ListMode.Browse;
        var hasSession = view.SessionId is not null && view.Main == MainView.Terminal;

        // The keys of the input stand while the program of the session takes text: not when it
        // stopped, and not when it did not start.
        var input = SessionKeys.InputOf(view.Shell ? SessionKind.Shell : SessionKind.Agent, hasSession && !view.Stopped && view.Problem is null, view.FullScreen);
        var work = WorkInKeys;
        if (!_keysGate.Changed(mode, hasSession, ColumnFolded(view), input, view.ProgramRenames, Strings.Language, work, _workKeys, view.Problem, view.SessionId))
        {
            return;
        }

        if (work is not null && mode != ListMode.Guarding)
        {
            _sessionKeys.Show(work.KeyActions);
            return;
        }

        var window = SessionKeys.For(mode, hasSession, ColumnFolded(view), input, view.ProgramRenames).Select(KeyActionOf);
        _sessionKeys.Show([.. mode == ListMode.NotStarted ? ProblemPairs(view) : [], .. window]);
    }

    private KeyAction KeyActionOf(SessionKey key) => key.Action switch
    {
        SessionKeyAction.New => new KeyAction(key.Pair, () => CreateAsked?.Invoke()),
        SessionKeyAction.Close => new KeyAction(key.Pair, AskClose),
        SessionKeyAction.Save => new KeyAction(key.Pair, () => _finishRename?.Invoke(true)),
        SessionKeyAction.Cancel => new KeyAction(key.Pair, () => _finishRename?.Invoke(false)),
        SessionKeyAction.HoldClose => new KeyAction(key.Pair, () => _closeFill?.Press(), () => _closeFill?.Release()),
        SessionKeyAction.Keep => new KeyAction(key.Pair, () => DropQuestion(focusBack: true)),
        SessionKeyAction.AllowOnce => new KeyAction(key.Pair, () => Answer(GuardReply.Once)),
        SessionKeyAction.AllowSession => new KeyAction(key.Pair, () => Answer(GuardReply.Session)),
        SessionKeyAction.Refuse => new KeyAction(key.Pair, () => Answer(GuardReply.Refuse)),
        SessionKeyAction.ShowHooks => new KeyAction(key.Pair, () => AnswerHooks(show: true)),
        SessionKeyAction.HooksLater => new KeyAction(key.Pair, () => AnswerHooks(show: false)),
        SessionKeyAction.Later => new KeyAction(key.Pair, () => KeysBackAsked?.Invoke()),
        _ => new KeyAction(key.Pair, () => KeyAsked?.Invoke(key.Action)),
    };

    /// For the snapshot: the keys line as it is drawn now, to find a pair in it.
    internal FrameworkElement KeysLineForCheck => _sessionKeys;

    /// Whether the keys line has a pair with this verb now.
    internal bool KeysLineSaysForCheck(string verb) => _sessionKeys.PairsForCheck.Any(pair => pair.Verb == verb);

    internal bool PageHasKeysForCheck => _mainPairs.Count > 0 && _sessionKeys.IsKeyboardFocused;

    /// For --try-row-close: the press and the release of a held pair, as the mouse does them.
    internal static void PressPairForCheck(FrameworkElement pair, bool down) =>
        pair.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
        {
            RoutedEvent = down ? UIElement.MouseLeftButtonDownEvent : UIElement.MouseLeftButtonUpEvent,
        });
}
