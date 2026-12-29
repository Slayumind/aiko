using System.Windows;
using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// The keys of the input stand in the keys line only while the program of the session takes text:
/// a program that did not start takes none.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
public sealed class InputKeysTests
{
    [Fact]
    public void A_running_agent_offers_dictation() => Window.Run(() =>
    {
        Assert.Contains(Words(Shown(problem: null)), text => text == Strings.KeysDictate);
    });

    [Theory]
    [InlineData(StartProblem.NoClaude)]
    [InlineData(StartProblem.Failed)]
    [InlineData(StartProblem.FolderGone)]
    public void A_program_that_did_not_start_offers_no_input(StartProblem problem) => Window.Run(() =>
    {
        var words = Words(Shown(problem)).ToList();

        Assert.DoesNotContain(Strings.KeysDictate, words);
        Assert.DoesNotContain(Strings.KeysEditor, words);
    });

    [Theory]
    [InlineData(StartProblem.NoClaude)]
    [InlineData(StartProblem.Failed)]
    [InlineData(StartProblem.FolderGone)]
    public void A_program_that_did_not_start_says_so_in_a_red_strip(StartProblem problem) => Window.Run(() =>
    {
        var panel = Shown(problem);
        var said = StartWords.Of(problem, shell: false, @"C:\work\game", "Claude Code", error: 0);

        var strip = Assert.Single(Window.All<TitledFrame>(panel), frame => frame.Visibility == Visibility.Visible && ReferenceEquals(frame.Line, Tokens.Brush("Destructive")));
        Assert.Equal([said.Title, said.Text], Window.All<TextBlock>(strip).Select(text => text.Text));
        Assert.Empty(Window.All<Mass>(panel));
        Assert.Empty(Window.All<Head>(panel));
    });

    /// The actions are pairs of the keys line, before those of the window; a new agent waits.
    [Theory]
    [InlineData(StartProblem.NoClaude)]
    [InlineData(StartProblem.Failed)]
    [InlineData(StartProblem.FolderGone)]
    public void The_keys_line_says_what_can_be_done(StartProblem problem) => Window.Run(() =>
    {
        var panel = Shown(problem);

        var words = Window.All<TextBlock>(panel.KeysLineForCheck).Select(text => text.Text).ToList();
        Assert.All(MainKeys.NotStarted(problem), pair => Assert.Single(words, pair.Verb));
        Assert.Contains(Strings.KeysClose, words);
        Assert.DoesNotContain(Strings.KeysNewAgent, words);
        Assert.All(MainKeys.NotStarted(problem), pair => Assert.Single(Words(panel), pair.Verb));
    });

    [Fact]
    public void Enter_starts_the_session_again() => Window.Run(() =>
    {
        var panel = Shown(StartProblem.NoClaude);
        using var source = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("keys") { WindowStyle = 0 });
        var asked = 0;
        panel.RetryAsked += () => asked++;

        Assert.True(panel.MainKey(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, source, 0, System.Windows.Input.Key.Enter)));
        Assert.Equal(1, asked);
    });

    /// One key for one action: a session closes with the key of every session, and no pair of the strip does it too.
    [Theory]
    [InlineData(StartProblem.NoClaude)]
    [InlineData(StartProblem.Failed)]
    [InlineData(StartProblem.FolderGone)]
    public void No_key_of_the_strip_closes_the_session(StartProblem problem) => Window.Run(() =>
    {
        var panel = Shown(problem);
        using var source = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("keys") { WindowStyle = 0 });
        var closed = 0;
        panel.RowClosed += _ => closed++;

        foreach (var key in new[] { System.Windows.Input.Key.Enter, System.Windows.Input.Key.O, System.Windows.Input.Key.Delete })
        {
            panel.MainKey(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, source, 0, key));
        }

        Assert.Equal(0, closed);
    });

    /// With no program to type to, the window takes the keys, also where the strip has no pair of its own:
    /// left alone, they would stay with the session shown before.
    [Theory]
    [InlineData(MainView.Terminal, StartProblem.NoClaude)]
    [InlineData(MainView.Terminal, StartProblem.Failed)]
    [InlineData(MainView.Terminal, StartProblem.FolderGone)]
    [InlineData(MainView.NoSessions, null)]
    public void The_window_takes_the_keys_when_no_program_does(MainView main, StartProblem? problem) => Window.Run(() =>
        Assert.True(Drawn(main, problem).NoProgramTakesKeys));

    /// Nothing is wrong in an environment with no agents: a quiet frame, and no colour.
    [Fact]
    public void An_environment_with_no_agents_says_it_in_a_quiet_frame() => Window.Run(() =>
    {
        var panel = Drawn(MainView.NoSessions, problem: null);

        var title = string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.TerminalEmptyTitle, "Aiko");
        var frame = Assert.Single(Window.All<TitledFrame>(panel), frame => Window.All<TextBlock>(frame).Any(text => text.Text == title));
        Assert.Same(Tokens.Brush("Hairline"), frame.Line);
        var body = Assert.Single(Window.All<TextBlock>(frame), text => text.Text == Strings.TerminalEmptyBody);
        Assert.Equal(VerticalAlignment.Top, body.VerticalAlignment);
        Assert.Empty(Window.All<Mass>(panel));
    });

    private static TerminalPanel Shown(StartProblem? problem) => Drawn(MainView.Terminal, problem);

    private static TerminalPanel Drawn(MainView main, StartProblem? problem)
    {
        Motion.TurnOff();
        var panel = new TerminalPanel { Width = 1000, Height = 620 };
        var now = DateTimeOffset.Now;
        TabView[] tabs = [new("Aiko", true, SessionCounts.None, null)];
        RowGroup[] groups = [new(@"C:\work\game", "game", [new SessionRow("a1", "Weapon balance", RowState.Read, "", now.ToUnixTimeSeconds())])];
        panel.Show(new TerminalView(tabs, null, groups, "Aiko", main == MainView.Terminal ? "a1" : null, "Weapon balance", main, null, null, now) { Problem = problem });
        return Window.Laid(panel, 1000);
    }

    private static IEnumerable<string> Words(TerminalPanel panel) => Window.All<TextBlock>(panel).Select(text => text.Text);
}
