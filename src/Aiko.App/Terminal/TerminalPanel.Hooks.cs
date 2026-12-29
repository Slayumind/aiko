using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The first talk with an agent that asks the person to review the hooks of Aiko (D-649): a yellow
/// strip over the input says why, Enter puts the command of the list into the line of the agent, and
/// the person lets the hooks run there. Aiko never presses Enter in the agent: in a new folder the
/// agent may be asking something else. Put off, a quiet line says what is missing.
sealed partial class TerminalPanel
{
    private readonly WordStrip _hooksStrip = new();
    private HooksAsk _hooks;
    private string? _hooksOf;

    /// The strip holds the keys: from the moment it comes until Enter or Esc.
    private bool _hooksHold;

    /// True: put the command of the list into the line of the agent. False: later.
    public event Action<bool>? HooksAnswered;

    /// The strip for the open session, by where its review stands; agent is the name people know.
    public void ShowHooks(string? session, HooksAsk ask, string agent)
    {
        if (_hooks == ask && _hooksOf == session)
        {
            return;
        }

        (_hooks, _hooksOf) = (ask, session);
        _hooksHold = ask == HooksAsk.Asking;
        if (ask == HooksAsk.None)
        {
            _hooksStrip.Hide();
        }
        else
        {
            PutStrip(_hooksStrip.Frame);
            _hooksStrip.Say(string.Format(HooksWords.Title(ask), agent), string.Format(HooksWords.Text(ask), agent), ask == HooksAsk.Later ? "Hairline" : "Caution");
        }

        if (_view is { } view)
        {
            ShowKeys(view);
        }

        if (_hooksHold)
        {
            Dispatcher.BeginInvoke(() => Keyboard.Focus(_sessionKeys), DispatcherPriority.Input);
        }
    }

    /// Enter and Esc answer the strip while it holds the keys, before the terminal sees them.
    public bool HooksKey(Key key, bool control)
    {
        if (!_hooksHold || Guarding || _view?.Main != MainView.Terminal || _settingsHost.Content is not null || _officeHost.Content is not null
            || InputKeys.NameOf(key, control ? ModifierKeys.Control : ModifierKeys.None) is not { } name
            || Aiko.Core.Series.InputMap.ActionOf(name, [InputAction.Open, InputAction.Back]) is not { } action)
        {
            return false;
        }

        AnswerHooks(action == InputAction.Open);
        return true;
    }

    private void AnswerHooks(bool show)
    {
        _hooksHold = false;
        HooksAnswered?.Invoke(show);
    }
}
