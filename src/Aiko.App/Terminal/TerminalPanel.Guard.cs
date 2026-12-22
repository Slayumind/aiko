using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Guard;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The question of the guard before a command that cannot be undone (D-594): a yellow strip over
/// the input of the session that asks, with the command, where it runs and what cannot be undone.
/// The keys line has Y, N and Esc while it stands; Y and N answer, Esc gives the keys back to the
/// terminal and the question stays. The keys are the question's wherever the keyboard of the window
/// is, so the first Y answers even when the window came to the front with the terminal in focus.
/// A clock ticks only while a question is shown: its minutes move.
sealed partial class TerminalPanel
{
    private readonly TitledFrame _guardFrame = new() { Padding = new Thickness(14, 8, 14, 10), Margin = new Thickness(Tokens.Get<double>("Space20"), Tokens.Get<double>("Space14"), Tokens.Get<double>("Space20"), 0), Visibility = Visibility.Collapsed };
    private readonly TextBlock _guardTitle = Widgets.Text("", "TextSmall", "Ink", FontWeights.Normal);
    private readonly TextBlock _guardExpires = Widgets.Text("", "TextSmall", "QuietText", FontWeights.Normal);
    private readonly Grid _guardRows = new();
    private DispatcherTimer? _guardClock;
    private GuardAsk? _guardAsk;

    /// The question holds the keys: from the moment it comes until Y, N or Esc.
    private bool _guardHolds;

    /// The owner answered the question of the open session.
    public event Action<GuardReply>? GuardAnswered;

    /// Whether the open session waits for an answer to the guard.
    private bool Guarding => _guardAsk is not null;

    /// The strip for the question of the open session, or none. where: «Aiko · Aiko/ · ветка main».
    public void ShowGuard(GuardAsk? ask, string where)
    {
        var came = ask is not null && ask.Id != _guardAsk?.Id;
        var changed = ask?.Id != _guardAsk?.Id;
        _guardAsk = ask;
        if (came)
        {
            _guardHolds = true;
        }
        else if (ask is null)
        {
            _guardHolds = false;
        }

        if (ask is null)
        {
            _guardFrame.Visibility = Visibility.Collapsed;
            _guardClock?.Stop();
            _guardClock = null;
        }
        else
        {
            EnsureGuardFrame();
            FillGuardRows(ask, where);
            ShowGuardTimes();
            _guardFrame.Visibility = Visibility.Visible;
            if (_guardClock is null)
            {
                _guardClock = new DispatcherTimer(TimeSpan.FromSeconds(30), DispatcherPriority.Background, (_, _) => ShowGuardTimes(), Dispatcher);
                _guardClock.Start();
            }
        }

        if (changed && _view is { } view)
        {
            ShowKeys(view);
        }

        // A new question takes the keys, so Y and N answer it and do not reach the program.
        if (came)
        {
            Dispatcher.BeginInvoke(() => Keyboard.Focus(_sessionKeys), DispatcherPriority.Input);
        }
    }

    /// The strip stands over the input: between the terminal and the editor.
    private void EnsureGuardFrame()
    {
        if (_guardFrame.Parent is not null || _terminalSide is not DockPanel side)
        {
            return;
        }

        _guardFrame.Line = Tokens.Brush("Caution");
        _guardFrame.Title = _guardTitle;
        _guardFrame.Aside = _guardExpires;
        _guardFrame.Content = _guardRows;
        _guardRows.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _guardRows.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        DockPanel.SetDock(_guardFrame, Dock.Bottom);
        side.Children.Insert(side.Children.IndexOf(_terminalFrame), _guardFrame);
    }

    private void FillGuardRows(GuardAsk ask, string where)
    {
        _guardRows.Children.Clear();
        _guardRows.RowDefinitions.Clear();
        var rows = new (string Key, string Value, string Tone)[]
        {
            (Strings.GuardCommand, ask.Command, "Ink"),
            (Strings.GuardWhere, where, "Muted"),
            (Strings.GuardLoses, GuardWords.Loses(ask.Kind), "Muted"),
        };
        foreach (var (key, value, tone) in rows.Where(row => row.Value.Length > 0))
        {
            var at = _guardRows.RowDefinitions.Count;
            _guardRows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var name = Widgets.Text(key, "TextSmall", "QuietText", FontWeights.Normal);
            name.Margin = new Thickness(0, at == 0 ? 0 : Tokens.Get<double>("Space2"), Tokens.Get<double>("Space20"), 0);
            var text = Widgets.Text(value, "TextSmall", tone, FontWeights.Normal);
            text.Margin = new Thickness(0, at == 0 ? 0 : Tokens.Get<double>("Space2"), 0, 0);
            text.TextWrapping = TextWrapping.Wrap;
            Grid.SetRow(name, at);
            Grid.SetRow(text, at);
            Grid.SetColumn(text, 1);
            _guardRows.Children.Add(name);
            _guardRows.Children.Add(text);
        }
    }

    /// «Разрешение · ждёт 4 м» in the gap of the line, «истечёт через 26 м» at its right end.
    private void ShowGuardTimes()
    {
        if (_guardAsk is not { } ask)
        {
            return;
        }

        var now = DateTimeOffset.Now.ToUnixTimeMilliseconds();
        _guardTitle.Inlines.Clear();
        _guardTitle.Inlines.Add(new Run(Strings.GuardCaption));
        _guardTitle.Inlines.Add(new Run(" · " + GuardWords.Waits(ask, now)) { Foreground = Tokens.Brush("Caution") });
        _guardExpires.Text = GuardWords.Expires(ask, now);
    }

    /// Y, Ctrl+Y and N answer while the question holds the keys; Esc gives them back to the
    /// terminal. The window calls it for every key without Alt or Shift, before the terminal or a
    /// field sees it (WindowKeys): a real terminal in focus never shows its keys to WPF.
    public bool GuardKey(Key key, bool control)
    {
        // The question before the agents stop hides the strip of the guard: it answers after that one.
        if (!_guardHolds || !Guarding || _view?.Ask is not null || _view?.Main != MainView.Terminal || _settingsHost.Content is not null || _officeHost.Content is not null
            || InputKeys.NameOf(key, control ? ModifierKeys.Control : ModifierKeys.None) is not { } name)
        {
            return false;
        }

        switch (Aiko.Core.Series.InputMap.ActionOf(name, [InputAction.AllowOnce, InputAction.AllowSession, InputAction.Refuse, InputAction.Back]))
        {
            case InputAction.AllowOnce:
                Answer(GuardReply.Once);
                return true;
            case InputAction.AllowSession:
                Answer(GuardReply.Session);
                return true;
            case InputAction.Refuse:
                Answer(GuardReply.Refuse);
                return true;
            case InputAction.Back:
                _guardHolds = false;
                KeysBackAsked?.Invoke();
                return true;
            default:
                return false;
        }
    }

    private void Answer(GuardReply reply)
    {
        _guardHolds = false;
        GuardAnswered?.Invoke(reply);
    }

    /// For the snapshot: the strip of a question, as the window shows it.
    internal void ShowGuardForSnapshot(GuardAsk ask, string where) => ShowGuard(ask, where);
}

/// The owner's answer to the guard: once, for the rest of the session (D-598), or no.
enum GuardReply
{
    Once,
    Session,
    Refuse,
}
