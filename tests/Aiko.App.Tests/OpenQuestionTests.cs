using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Guard;
using Aiko.Core.Office;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// A question before a delete or a close keeps the window until it is answered: a press beside it,
/// Tab and the other keys change nothing, and the answers still work.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
public sealed class OpenQuestionTests : IDisposable
{
    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void A_press_beside_the_question_does_nothing_until_it_goes() => Window.Run(() =>
    {
        var beside = new Button { Content = "beside" };
        var strip = new HoldStrip("words");
        Shown(Column(beside, strip), _ =>
        {
            Assert.False(Press(beside));
            Assert.False(Lift(beside));

            strip.Visibility = Visibility.Collapsed;

            Assert.True(Press(beside));
            Assert.True(Lift(beside));
        });
    });

    [Fact]
    public void Every_button_of_the_mouse_waits_for_the_answer() => Window.Run(() =>
    {
        var beside = new Button { Content = "beside" };
        Shown(Column(beside, new HoldStrip("words")), _ =>
        {
            Assert.False(Press(beside, MouseButton.Right));
            Assert.False(Press(beside, MouseButton.XButton1));
        });
    });

    [Fact]
    public void The_question_its_answers_and_the_scroll_take_a_press() => Window.Run(() =>
    {
        var box = new CheckBox();
        var strip = new HoldStrip("words");
        strip.Add(box);
        var line = new KeysLine();
        line.Show([new KeyAction(KeyPairs.HoldToDelete, () => { }, () => { }), new KeyAction(KeyPairs.Cancel, () => { })]);
        var scroll = new ScrollBar { Height = 60 };
        Shown(Column(strip, line, scroll), _ =>
        {
            Assert.True(Press(box));
            Assert.True(Press(Window.All<TextBlock>(line).First(text => text.Text == KeyPairs.Cancel.Verb)));
            Assert.True(Press(scroll));
        });
    });

    [Theory]
    [InlineData(Key.Space, true)]
    [InlineData(Key.Escape, true)]
    [InlineData(Key.Tab, false)]
    [InlineData(Key.Enter, false)]
    [InlineData(Key.Delete, false)]
    [InlineData(Key.Down, false)]
    [InlineData(Key.A, false)]
    public void Only_the_keys_of_the_answer_reach_the_page(Key key, bool reaches) => Window.Run(() =>
    {
        var beside = new Button { Content = "beside" };
        var strip = new HoldStrip("words");
        Shown(Column(beside, strip), _ =>
        {
            Assert.Equal(reaches, Down(beside, key));

            strip.Visibility = Visibility.Collapsed;

            Assert.True(Down(beside, key));
        });
    });

    [Fact]
    public void Keys_with_Ctrl_wait_and_keys_with_Alt_stay_with_Windows()
    {
        Assert.False(OpenQuestion.Passes(Key.W, ModifierKeys.Control | ModifierKeys.Shift));
        Assert.False(OpenQuestion.Passes(Key.Tab, ModifierKeys.Control));
        Assert.False(OpenQuestion.Passes(Key.Space, ModifierKeys.Control));
        Assert.True(OpenQuestion.Passes(Key.F4, ModifierKeys.Alt));
        Assert.True(OpenQuestion.Passes(Key.LeftCtrl, ModifierKeys.Control));
    }

    [Fact]
    public void The_step_of_the_question_runs_after_the_window_is_free() => Window.Run(() =>
    {
        var now = DateTimeOffset.UnixEpoch;
        var fill = new HoldFill(() => now);
        var strip = new HoldStrip(fill, "words");
        Shown(Column(strip), window =>
        {
            bool? held = null;
            strip.Confirmed += () => held = OpenQuestion.Holds(window);
            Assert.True(OpenQuestion.Holds(window));

            strip.Press();
            now += TimeSpan.FromSeconds(1);
            fill.Follow();

            Assert.False(held);
        });
    });

    [Fact]
    public void The_green_strip_asks_nothing() => Window.Run(() =>
        Shown(Column(HoldStrip.Ready("ship", "words")), window => Assert.False(OpenQuestion.Holds(window))));

    [Fact]
    public void The_question_under_another_one_waits_for_its_turn() => Window.Run(() =>
    {
        var first = new HoldStrip("first");
        var second = new HoldStrip("second");
        Shown(Column(first), window =>
        {
            ((StackPanel)window.Content).Children.Add(second);
            window.UpdateLayout();
            Assert.False(Press(first));

            ((StackPanel)window.Content).Children.Remove(second);

            Assert.True(OpenQuestion.Holds(window));
            Assert.True(Press(first));
        });
    });

    [Fact]
    public void A_field_gives_its_keys_to_the_question() => Window.Run(() => Window.Behind(() =>
    {
        var field = new TextBox();
        var strip = new HoldStrip("words") { Visibility = Visibility.Collapsed };
        Shown(Column(field, strip), _ =>
        {
            Keyboard.Focus(field);
            Assert.Same(field, Keyboard.FocusedElement);

            strip.Visibility = Visibility.Visible;

            Assert.Same(strip, Keyboard.FocusedElement);
        });
    }));

    [Fact]
    public void A_question_of_the_settings_holds_the_window_each_time_it_is_asked() => Window.Run(() =>
    {
        var keys = new PageKeys();
        var question = new SettingsQuestion(keys, "remove", "words") { StaysAfter = true };
        Shown(Column(question), window =>
        {
            Assert.False(OpenQuestion.Holds(window));

            question.Ask();
            window.UpdateLayout();
            Assert.True(OpenQuestion.Holds(window));

            keys.Cancel();
            Assert.False(OpenQuestion.Holds(window));

            question.Ask();
            Assert.True(OpenQuestion.Holds(window));
        });
    });

    [Fact]
    public void A_strip_that_stays_after_its_answer_holds_nothing_until_it_is_asked_again() => Window.Run(() =>
    {
        // Removing Aiko can fail and leave its strip with the reason.
        var now = DateTimeOffset.UnixEpoch;
        var fill = new HoldFill(() => now);
        var strip = new HoldStrip(fill, "words");
        Shown(Column(strip), window =>
        {
            strip.Press();
            now += TimeSpan.FromSeconds(1);
            fill.Follow();

            Assert.True(strip.IsVisible);
            Assert.False(OpenQuestion.Holds(window));

            strip.Ask();
            Assert.True(OpenQuestion.Holds(window));
        });
    });

    [Fact]
    public void A_question_scrolled_away_answers_its_keys_and_comes_back_with_a_press_beside_it() => Window.Run(() =>
    {
        var strip = new HoldStrip("words");
        var beside = new Button { Content = "beside", Height = 2000, Width = 200 };
        var scroll = new ScrollViewer { Height = 200, Content = Column(strip, beside) };
        Shown(scroll, window =>
        {
            scroll.ScrollToEnd();
            window.UpdateLayout();
            Assert.True(scroll.VerticalOffset > strip.ActualHeight);

            Assert.True(Down(beside, Key.Space));
            Assert.True(Down(beside, Key.Escape));
            Assert.False(Press(beside));
            window.UpdateLayout();

            Assert.Equal(0, scroll.VerticalOffset);
        });
    });

    [Fact]
    public void A_question_that_leaves_with_its_page_or_its_window_is_forgotten() => Window.Run(() =>
    {
        var before = OpenQuestion.CountForCheck;
        var strip = new HoldStrip("words");
        Shown(Column(strip), window =>
        {
            Assert.Equal(before + 1, OpenQuestion.CountForCheck);

            window.Content = new TextBlock();
            window.UpdateLayout();
            Assert.Equal(before, OpenQuestion.CountForCheck);
        });

        Shown(Column(new HoldStrip("words")), _ => { });
        var panel = Sessions();
        Shown(panel, _ => panel.AskClose());
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);

        Assert.Equal(before, OpenQuestion.CountForCheck);
    });

    [Fact]
    public void The_question_of_the_guard_is_answered_while_a_session_asks_to_close() => Window.Run(() => Window.Behind(() =>
    {
        var panel = Sessions();
        panel.ShowGuardForSnapshot(new GuardAsk("g1", GuardKind.Push, "git push", "C:/work", 0), "Main");
        Shown(panel, window =>
        {
            var replies = new List<GuardReply>();
            panel.GuardAnswered += replies.Add;
            panel.AskClose();
            window.UpdateLayout();

            Assert.True(panel.GuardKey(Key.Y, control: false));
            Assert.Equal([GuardReply.Once], replies);

            Assert.True(OpenQuestion.Holds(window));
            Assert.True(panel.FocusQuestion());
            panel.KeysLineForCheck.RaiseEvent(KeyOf(panel, Key.Escape));
            Assert.Null(panel.ClosingForCheck);
        });
    }));

    [Fact]
    public void The_keys_line_of_a_card_that_asks_has_only_the_answers() => Window.Run(() =>
    {
        Motion.TurnOff();
        var folder = Path.Combine(_home.Root, "office");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "office.json"), """
            {
              "decks": [{ "code": "GAME", "name": "Game" }],
              "cards": [{ "number": 1, "deck": "GAME", "title": "The card", "created": "2026-12-01T09:00:00+01:00" }]
            }
            """);
        var store = new OfficeStore(new AikoEnvironment("Main", ["main"]) { OfficeFolder = folder }, Dispatcher.CurrentDispatcher);
        var scene = new OfficeScene([store]);
        var page = new OfficeCardPage(scene, store, 1, () => { });
        Shown(page, window =>
        {
            Assert.True(scene.KeysOf(page).Count > 2);

            page.AskDelete();
            window.UpdateLayout();

            Assert.Equal([KeyPairs.HoldToDelete, KeyPairs.Cancel], scene.KeysOf(page).Select(key => key.Pair));
            Assert.True(OpenQuestion.Holds(window));
            Assert.False(Press(Window.All<TextBox>(page).First()));

            page.CloseQuestion();
            Assert.False(OpenQuestion.Holds(window));
        });
    });

    [Fact]
    public void A_session_that_asks_keeps_its_question_when_the_keys_leave() => Window.Run(() => Window.Behind(() =>
    {
        var panel = Sessions();
        var elsewhere = new TextBox();
        Shown(Column(elsewhere, panel), window =>
        {
            panel.AskClose();
            window.UpdateLayout();
            Assert.True(panel.FocusQuestion());
            Assert.False(Press(elsewhere));

            Keyboard.Focus(elsewhere);

            Assert.Equal("a1", panel.ClosingForCheck);
            Assert.True(panel.FocusQuestion());

            panel.KeysLineForCheck.RaiseEvent(KeyOf(panel, Key.Escape));

            Assert.Null(panel.ClosingForCheck);
            Assert.False(OpenQuestion.Holds(window));
            Assert.True(Press(elsewhere));
        });
    }));

    [Fact]
    public void The_question_about_the_agents_has_its_answers_once_in_the_keys_line() => Window.Run(() =>
    {
        var panel = Sessions(StopQuestion.For(StopReason.Quit));
        Shown(panel, window =>
        {
            var question = StopQuestion.For(StopReason.Quit);
            var strip = Assert.Single(Window.All<HoldStrip>(panel));
            var line = Window.All<TextBlock>(panel.KeysLineForCheck).Select(text => text.Text).ToList();
            var keep = Assert.Single(Window.All<TextBlock>(panel), text => text.Text == question.Keep);

            Assert.True(OpenQuestion.Holds(window));
            Assert.Equal([KeyPairs.Held(question.Stop).Key, question.Stop, InputMap.Key(InputAction.Back), question.Keep], line);
            Assert.True(Press(strip));
            Assert.True(Press(keep));
            Assert.All(panel.Buttons, button => Assert.True(Press(button)));
        });
    });

    /// The window of the terminals with one session chosen, or with the question before the agents stop.
    private static TerminalPanel Sessions(StopQuestion? stop = null)
    {
        var now = DateTimeOffset.Now;
        var panel = new TerminalPanel { Width = 1000, Height = 620 };
        panel.Show(new TerminalView(
            [new TabView("Main", true, new SessionCounts(1, 0, 0, 0, null), null)],
            null,
            [new RowGroup("C:/work", "work", [new SessionRow("a1", "The session", RowState.Working, "", now.ToUnixTimeSeconds())])],
            "Main",
            "a1",
            "The session",
            MainView.Terminal,
            stop is null ? null : new AskView(stop.Title, stop.Body, stop.Stop, stop.Keep),
            null,
            now));
        return panel;
    }

    private static StackPanel Column(params UIElement[] parts)
    {
        var column = new StackPanel();
        foreach (var part in parts)
        {
            column.Children.Add(part);
        }

        return column;
    }

    /// The content in a window far off the screen that takes no keys from the program in front.
    private static void Shown(UIElement content, Action<System.Windows.Window> test)
    {
        var window = new System.Windows.Window
        {
            Left = -10000,
            Top = -10000,
            SizeToContent = SizeToContent.WidthAndHeight,
            ShowInTaskbar = false,
            ShowActivated = false,
            WindowStyle = WindowStyle.None,
            Content = content,
        };
        window.Show();
        try
        {
            window.UpdateLayout();
            test(window);
        }
        finally
        {
            window.Close();
        }
    }

    /// Whether a press, a release or a key gets past the window to the part.
    private static bool Press(UIElement on, MouseButton button = MouseButton.Left) => Reaches(on, button, Mouse.PreviewMouseDownEvent);

    private static bool Lift(UIElement on) => Reaches(on, MouseButton.Left, Mouse.PreviewMouseUpEvent);

    private static bool Reaches(UIElement on, MouseButton button, RoutedEvent moment)
    {
        var press = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, button) { RoutedEvent = moment };
        on.RaiseEvent(press);
        return !press.Handled;
    }

    private static bool Down(UIElement on, Key key)
    {
        var down = KeyOf(on, key);
        on.RaiseEvent(down);
        return !down.Handled;
    }

    private static KeyEventArgs KeyOf(UIElement on, Key key) =>
        new(Keyboard.PrimaryDevice, PresentationSource.FromVisual(on)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
}
