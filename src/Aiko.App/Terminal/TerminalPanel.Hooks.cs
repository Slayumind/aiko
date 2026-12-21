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
    private readonly TitledFrame _hooksFrame = new() { Padding = new Thickness(14, 8, 14, 10), Margin = new Thickness(Tokens.Get<double>("Space20"), Tokens.Get<double>("Space14"), Tokens.Get<double>("Space20"), 0), Visibility = Visibility.Collapsed };
    private readonly TextBlock _hooksTitle = Widgets.Text("", "TextSmall", "Ink", FontWeights.Normal);
    private readonly TextBlock _hooksText = Widgets.Text("", "TextSmall", "Muted", FontWeights.Normal);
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
            _hooksFrame.Visibility = Visibility.Collapsed;
        }
        else
        {
            PutHooksFrame();
            _hooksFrame.Line = Tokens.Brush(ask == HooksAsk.Later ? "Hairline" : "Caution");
            _hooksTitle.Text = string.Format(HooksWords.Title(ask), agent);
            _hooksText.Text = string.Format(HooksWords.Text(ask), agent);
            _hooksFrame.Visibility = Visibility.Visible;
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

    private void PutHooksFrame()
    {
        if (_hooksFrame.Parent is not null || _terminalSide is not DockPanel side)
        {
            return;
        }

        _hooksText.TextWrapping = TextWrapping.Wrap;
        _hooksFrame.Title = _hooksTitle;
        _hooksFrame.Content = _hooksText;
        DockPanel.SetDock(_hooksFrame, Dock.Bottom);
        side.Children.Insert(side.Children.IndexOf(_terminalFrame), _hooksFrame);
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
