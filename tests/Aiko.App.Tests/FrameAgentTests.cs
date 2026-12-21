using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// The top line of the terminal names the agent of the session after its name, so Claude Code and
/// Codex side by side are told apart; a command line names no agent.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
public sealed class FrameAgentTests
{
    [Fact]
    public void The_frame_names_the_agent_after_the_session() => Window.Run(() =>
    {
        var words = Words(Shown(shell: false, program: "Codex")).ToList();

        var name = words.IndexOf("Weapon balance");
        Assert.True(name >= 0);
        Assert.Contains("Codex", words);
    });

    [Fact]
    public void A_command_line_names_no_agent() => Window.Run(() =>
    {
        Assert.DoesNotContain("Codex", Words(Shown(shell: true, program: "Codex")));
    });

    private static TerminalPanel Shown(bool shell, string program)
    {
        Motion.TurnOff();
        var panel = new TerminalPanel { Width = 1000, Height = 620 };
        var now = DateTimeOffset.Now;
        TabView[] tabs = [new("Aiko", true, SessionCounts.None, null)];
        RowGroup[] groups = [new(@"C:\work\game", "game", [new SessionRow("a1", "Weapon balance", RowState.Read, "", now.ToUnixTimeSeconds()) { Kind = shell ? SessionKind.Shell : SessionKind.Agent }])];
        panel.Show(new TerminalView(tabs, null, groups, "Aiko", "a1", "Weapon balance", MainView.Terminal, null, null, now) { Shell = shell, Program = program });
        return Window.Laid(panel, 1000);
    }

    private static IEnumerable<string> Words(TerminalPanel panel) => Window.All<TextBlock>(panel).Select(text => text.Text);
}
