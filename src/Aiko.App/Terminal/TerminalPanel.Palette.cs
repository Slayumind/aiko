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

    public bool PaletteOpen => _palettePopup.IsOpen;

    private readonly DrawGate _mainGate = new();

    private void ShowMain(TerminalView view)
    {
        // A terminal draws in a window of its own, over anything WPF puts on top of it. So a question
        // or a message takes the place of the terminals rather than covering them.
        var terminal = view.Main == MainView.Terminal && view.Ask is null ? view.Terminal : null;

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

        // The page in place of a terminal is drawn again only when what it says changed (DrawGate).
        // A question says the same whatever the sessions do: drawn anew, it would lose a held Space.
        if (terminal is null && !_mainGate.Changed(view.Ask is { } asked ? asked : view with { Tabs = [], Now = default }) && _main.Children.Count == 2)
        {
            return;
        }

        if (terminal is not null)
        {
            _mainGate.Forget();
        }

        // The pairs of the page are made anew with it; a terminal that runs takes the keys itself.
        _mainPairs.Clear();
        if (terminal is not null && view.Stopped)
        {
            _mainPairs.Add(_resume);
        }

        UIElement content = terminal is not null ? _terminalSide
            : view.Ask is { } ask ? Ask(ask)
            : view.Main == MainView.Terminal ? NotStarted(view)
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
                    terminal!.FocusTerminal();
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

    /// The mass of the empty screen is as tall as on its mockup.
    private const double EmptyMassHeight = 200;

    /// An environment with no open session (D-557, Keyline): a mass with the name of the environment
    /// in its hole, then one quiet line of what to do and where the closed ones are. No buttons: the
    /// keys line has the keys.
    private static StackPanel NoSessions(string environment)
    {
        var head = new Head
        {
            Text = string.Format(CultureInfo.CurrentCulture, Strings.TerminalEmptyTitle, environment),
            Narrowest = true,
        };
        var space = Tokens.Get<double>("Space16");
        var mass = new Mass
        {
            Height = EmptyMassHeight,
            Child = new Hole
            {
                Child = head,
                Margin = new Thickness(space),
                Padding = new Thickness(Tokens.Get<double>("HoleInset"), Tokens.Get<double>("Space10"), Tokens.Get<double>("HoleInset"), Tokens.Get<double>("HoleInsetShort")),
            },
        };
        var body = Text(Strings.TerminalEmptyBody, "TextSmall", "Muted", FontWeights.Normal);
        body.TextWrapping = TextWrapping.Wrap;
        body.Margin = new Thickness(0, space, 0, 0);
        return new StackPanel
        {
            Margin = new Thickness(space),
            VerticalAlignment = VerticalAlignment.Top,
            Children = { mass, body },
        };
    }

    /// A session without its terminal says why and what to do about it (D-421), with the pairs of
    /// MainKeys under the words (D-609).
    private UIElement NotStarted(TerminalView view)
    {
        var pairs = MainKeys.NotStarted(view.Problem);
        Action Run(Aiko.Core.Series.KeyPair pair) => Aiko.Core.Series.InputMap.ActionOf(pair.Key, [Aiko.Core.Series.InputAction.Open, Aiko.Core.Series.InputAction.Delete, Aiko.Core.Series.InputAction.OpenFile]) switch
        {
            Aiko.Core.Series.InputAction.Delete => () => RowClosed?.Invoke(view.SessionId!),
            Aiko.Core.Series.InputAction.OpenFile when view.Problem == StartProblem.Failed => () => LogAsked?.Invoke(),
            Aiko.Core.Series.InputAction.OpenFile => () => InstallPageAsked?.Invoke(),
            _ => () => RetryAsked?.Invoke(),
        };

        var row = MainPairs([.. pairs.Select(pair => new KeyAction(pair, Run(pair)))]);
        return view.Problem switch
        {
            StartProblem.FolderGone => Message(
                string.Format(CultureInfo.CurrentCulture, Strings.TerminalFolderGoneTitle, ShellAsk.FolderName(FolderOf(view))),
                view.Shell ? Strings.TerminalFolderGoneShell : Strings.TerminalFolderGoneBody,
                row),
            StartProblem.Failed => Message(
                view.Shell ? Strings.TerminalShellNotStartedTitle : string.Format(CultureInfo.CurrentCulture, Strings.TerminalNotStartedTitle, view.Program),
                string.Format(CultureInfo.CurrentCulture, Strings.TerminalStartFailedBody, view.ProblemCode),
                row),
            _ => Message(
                string.Format(CultureInfo.CurrentCulture, Strings.TerminalNotStartedTitle, view.Program),
                string.Format(CultureInfo.CurrentCulture, Strings.TerminalNotStartedBody, view.Program),
                row),
        };
    }

    private static string FolderOf(TerminalView view) =>
        view.Groups.FirstOrDefault(group => group.Rows.Any(row => row.Id == view.SessionId))?.Folder ?? "";

    /// The pairs of the page in a row, each registered so its key works while the page is shown.
    private StackPanel MainPairs(IReadOnlyList<KeyAction> actions)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var action in actions)
        {
            var pair = KeysLine.Pair(action);
            if (row.Children.Count > 0)
            {
                pair.Margin = new Thickness(KeysLine.PairGap, 0, 0, 0);
            }

            row.Children.Add(pair);
            _mainPairs.Add(action);
        }

        return row;
    }

    /// A key while a page stands in place of a terminal: its open pair runs; a held pair starts its
    /// hold and the key going up ends it (MainKeyUp). True when the page took the key.
    public bool MainKey(KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase)
        {
            return false;
        }

        var pressed = (InputKeys.Pressed(e), Keyboard.Modifiers);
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
    private static UIElement Message(string? title, string body, UIElement? button)
    {
        var column = new StackPanel { MaxWidth = 520, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(40, 0, 40, 0) };
        if (title is not null)
        {
            var head = Text(title, "TextBody", "Ink", FontWeights.Medium);
            head.FontSize = Tokens.Get<double>("TextTitle");
            head.TextWrapping = TextWrapping.Wrap;
            head.Margin = new Thickness(0, 0, 0, 8);
            column.Children.Add(head);
        }

        var text = Text(body, "TextBody", "Muted", FontWeights.Normal);
        text.TextWrapping = TextWrapping.Wrap;
        PlanLook.Lined(text);
        column.Children.Add(text);

        if (button is FrameworkElement element)
        {
            element.Margin = new Thickness(0, 14, 0, 0);
            element.HorizontalAlignment = HorizontalAlignment.Left;
            column.Children.Add(element);
        }

        return column;
    }

    /// Before every session stops: the red strip of every step that ends work, with what stops in
    /// it, and «Space hold stop · Esc keep» under it (D-561, D-609). It stands where the terminal is,
    /// over a quieter page.
    private UIElement Ask(AskView ask)
    {
        var strip = new HoldStrip(ask.Body) { Caption = ask.Title };
        strip.Confirmed += () => AskAnswered?.Invoke(true);
        var pairs = MainKeys.Stop(new StopQuestion(ask.Title, ask.Body, ask.Stop, ask.Keep));
        var row = MainPairs(
        [
            new KeyAction(pairs[0], strip.Press, strip.Release),
            new KeyAction(pairs[1], () => AskAnswered?.Invoke(false)),
        ]);
        row.Margin = new Thickness(0, 12, 0, 0);
        row.HorizontalAlignment = HorizontalAlignment.Right;

        var column = new StackPanel
        {
            Width = 420,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(20, 28, 20, 0),
        };
        column.Children.Add(strip);
        column.Children.Add(row);

        // What is under the strip is still there, only quieter.
        var cover = new Grid { Background = Tokens.Brush("Scrim") };
        cover.Children.Add(column);
        return cover;
    }
}
