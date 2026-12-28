using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Aiko.Core;
using Aiko.Core.Terminal;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The palette of sessions and the panels that float over the window.
sealed partial class TerminalPanel
{
    /// The palette at the top of the window, in the middle, over the terminal.
    public void ShowPalette(PaletteView palette)
    {
        _palettePopup.IsOpen = false;
        _palettePopup.Child = palette;
        palette.Width = Math.Max(240, Math.Min(PaletteView.CardWidth, ActualWidth - 32));
        _palettePopup.HorizontalOffset = Math.Max(0, (ActualWidth - palette.Width) / 2 - palette.Margin.Left);
        _palettePopup.VerticalOffset = BarHeight + 8;
        PopupZoom.Fit(_palettePopup);
        Motion.OpenPopup(_palettePopup, palette, above: false);
        palette.FocusField();
    }

    public void ClosePalette() => _palettePopup.IsOpen = false;

    private readonly DrawGate _mainGate = new();

    /// The strip of the question before the agents stop, whose answers the keys line shows.
    private HoldStrip? _askStrip;

    private void ShowMain(TerminalView view)
    {
        // A terminal draws in a window of its own, over anything WPF puts on top of it. So a question
        // or a message takes the place of the terminals rather than covering them.
        var paged = view.Ask is not null || view.Main != MainView.Terminal;
        var terminal = paged ? null : view.Terminal;

        // Until its program draws a letter the terminal is hidden but keeps its place, so the size
        // reaches the pseudo console, and the loader stands over it (D-368).
        foreach (var child in _terminals.Children.OfType<TerminalSurface>())
        {
            child.Visibility = !ReferenceEquals(child, terminal) ? Visibility.Collapsed
                : child.Drawn ? Visibility.Visible
                : Visibility.Hidden;
        }

        if (terminal is not null && !_terminals.Children.Contains(terminal))
        {
            _terminals.Children.Insert(0, terminal);
            terminal.Visibility = terminal.Drawn ? Visibility.Visible : Visibility.Hidden;
        }

        _loader.Visibility = terminal is { Drawn: false } ? Visibility.Visible : Visibility.Collapsed;

        _stopped.Visibility = terminal is not null && view.Stopped ? Visibility.Visible : Visibility.Collapsed;
        // A program that ended takes no text: the bar to continue it stands in place of the editor.
        _editorRoom = terminal is not null && !view.Stopped;
        ShowEditor();
        ShowProblem(paged ? null : view.Problem, view);

        // The page in place of a terminal is drawn again only when what it says changed (DrawGate).
        // A question says the same whatever the sessions do: drawn anew, it would lose a held Space.
        if (paged && !_mainGate.Changed(view.Ask is { } asked ? asked : view with { Tabs = [], Now = default }) && _main.Children.Count == 2)
        {
            return;
        }

        if (!paged)
        {
            _mainGate.Forget();
        }

        // The pairs of the page are made anew with it; a terminal that runs takes the keys itself.
        _mainPairs.Clear();
        if (terminal is not null && view.Stopped)
        {
            _mainPairs.Add(_resume);
        }
        else if (!paged)
        {
            _mainPairs.AddRange(ProblemPairs(view));
        }

        UIElement content = !paged ? _terminalSide
            : view.Ask is { } ask ? Ask(ask)
            : NoSessions(view.Environment);

        // The terminals stay in the tree from one draw to the next: taken out and put back, each
        // would build its window again.
        if (!ReferenceEquals(content, _terminalSide))
        {
            _terminalSide.Visibility = Visibility.Collapsed;
            _main.Children.Clear();
            _main.Children.Add(_terminalSide);
            _main.Children.Add(content);
            return;
        }

        _terminalSide.Visibility = Visibility.Visible;
        if (_main.Children.Count != 1 || !ReferenceEquals(_main.Children[0], _terminalSide))
        {
            _main.Children.Clear();
            _main.Children.Add(_terminalSide);
        }

        // A session with no terminal has the keys of its strip (FocusPage).
        if (terminal is null)
        {
            return;
        }

        if (!view.Stopped && _shownTerminal != view.SessionId)
        {
            // The keys go where the text is typed: the editor, or the line of Claude Code (D-370).
            Dispatcher.BeginInvoke(() =>
            {
                if (Editor.Wanted)
                {
                    Editor.FocusText();
                }
                else
                {
                    terminal.FocusTerminal();
                }
            }, System.Windows.Threading.DispatcherPriority.Input);
        }

        _shownTerminal = view.SessionId;
    }

    private string? _shownTerminal;

    /// The page in place of the terminal, or the bar of a program that ended, has pairs to answer.
    public bool HasPagePairs => _mainPairs.Count > 0;

    /// The keys come to the window, where MainKey reads them.
    public void FocusPage() => Keyboard.Focus(_sessionKeys);

    /// An environment with no open session (D-557, D-665): nothing is wrong, so the frame of the terminal
    /// is quiet, with one line of what to do and where the closed ones are. No buttons: the keys line
    /// has the keys.
    private static TitledFrame NoSessions(string environment)
    {
        var strip = new WordStrip();
        strip.Say(string.Format(CultureInfo.CurrentCulture, Strings.TerminalEmptyTitle, environment), Strings.TerminalEmptyBody, "Hairline");
        strip.Frame.Margin = new Thickness(Tokens.Get<double>("Space20"), Tokens.Get<double>("Space8"), Tokens.Get<double>("Space20"), Tokens.Get<double>("Space14"));
        return strip.Frame;
    }

    /// A key while a page stands in place of a terminal: its open pair runs; a held pair starts its
    /// hold and the key going up ends it (MainKeyUp). True when the page took the key.
    public bool MainKey(KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase || WorkInKeys is not null)
        {
            return false;
        }

        var pressed = (InputKeys.Pressed(e), InputKeys.Held);
        foreach (var action in _mainPairs)
        {
            if (action.Pair.Tone != Aiko.Core.Series.KeyTone.Closed && InputKeys.KeyOf(action.Pair) == pressed)
            {
                if (!(action.Pair.Holds && e.IsRepeat))
                {
                    action.Run();
                }

                return true;
            }
        }

        return false;
    }

    public bool MainKeyUp(KeyEventArgs e)
    {
        foreach (var action in _mainPairs)
        {
            if (action.Pair.Holds && InputKeys.KeyOf(action.Pair)?.Key == InputKeys.Pressed(e))
            {
                action.Release?.Invoke();
                return true;
            }
        }

        return false;
    }

    /// Before every session stops: the red strip of every step that ends work, with what stops in
    /// it (D-561, D-609). It stands where the terminal is, over a quieter page; its answers are in the
    /// keys line, as those of every question.
    private UIElement Ask(AskView ask)
    {
        var strip = new HoldStrip(ask.Body) { Caption = ask.Title };
        strip.Confirmed += () => AskAnswered?.Invoke(true);
        var pairs = MainKeys.Stop(new StopQuestion(ask.Title, ask.Body, ask.Stop, ask.Keep));
        _askStrip = strip;
        _mainPairs.Add(new KeyAction(pairs[0], strip.Press, strip.Release));
        _mainPairs.Add(new KeyAction(pairs[1], () => AskAnswered?.Invoke(false)));

        var column = new StackPanel
        {
            Width = 420,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(20, 24, 20, 0),
        };
        column.Children.Add(strip);

        // What is under the strip is still there, only quieter.
        var cover = new Grid { Background = Tokens.Brush("Scrim") };
        cover.Children.Add(column);
        return cover;
    }
}
