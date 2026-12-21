using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// The row of a session in another agent than the one of its environment, and the choice at the
/// plus, show the sign of the agent in place of its name; the name is in the tip.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
public sealed class AgentSignRowTests
{
    private static readonly AgentDescription Codex = AgentCatalog.Find("codex")!;

    [Fact]
    public void A_row_of_another_agent_shows_its_sign_not_its_name() => Window.Run(() =>
    {
        var panel = Shown();

        Assert.DoesNotContain(Window.All<TextBlock>(panel), text => text.Text.Contains(Codex.Name, StringComparison.Ordinal));
        Assert.Contains(Window.All<GlyphMark>(panel), mark => Equals(mark.ToolTip, Codex.Name));
    });

    [Fact]
    public void The_choice_at_the_plus_shows_signs_with_names_in_the_tips() => Window.Run(() =>
    {
        var plus = new AgentPlus([AgentCatalog.Claude, Codex], _ => { });
        plus.Open(true);
        Window.Laid(plus);

        Assert.DoesNotContain(Window.All<TextBlock>(plus), text => text.Text == Codex.Name || text.Text == AgentCatalog.Claude.Name);
        Assert.Contains(Window.All<Button>(plus), button => (button.ToolTip as string)?.Contains(Codex.Name, StringComparison.Ordinal) == true);
    });

    private static TerminalPanel Shown()
    {
        Motion.TurnOff();
        var panel = new TerminalPanel { Width = 1000, Height = 620 };
        var now = DateTimeOffset.Now;
        TabView[] tabs = [new("Aiko", true, SessionCounts.None, null)];
        RowGroup[] groups = [new(@"C:\work\game", "game", [new SessionRow("a1", "Weapon balance", RowState.Read, "", now.ToUnixTimeSeconds()) { Agent = Codex.Name }])];
        panel.Show(new TerminalView(tabs, null, groups, "Aiko", null, null, MainView.NoSessions, null, null, now));
        return Window.Laid(panel, 1000);
    }
}
