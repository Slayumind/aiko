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
    public void A_program_that_did_not_start_says_so_in_a_head_on_a_mass(StartProblem problem) => Window.Run(() =>
    {
        var mass = Assert.Single(Window.All<Mass>(Shown(problem)));
        Assert.Single(Window.All<Head>(mass));
        Assert.True(mass.ActualHeight >= Mass.FullHeight);
    });

    private static TerminalPanel Shown(StartProblem? problem)
    {
        Motion.TurnOff();
        var panel = new TerminalPanel { Width = 1000, Height = 620 };
        var now = DateTimeOffset.Now;
        TabView[] tabs = [new("Aiko", true, SessionCounts.None, null)];
        RowGroup[] groups = [new(@"C:\work\game", "game", [new SessionRow("a1", "Weapon balance", RowState.Read, "", now.ToUnixTimeSeconds())])];
        panel.Show(new TerminalView(tabs, null, groups, "Aiko", "a1", "Weapon balance", MainView.Terminal, null, null, now) { Problem = problem });
        return Window.Laid(panel, 1000);
    }

    private static IEnumerable<string> Words(TerminalPanel panel) => Window.All<TextBlock>(panel).Select(text => text.Text);
}
