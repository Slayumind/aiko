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

    [Fact]
    public void A_long_name_leaves_the_time_and_the_sign_whole_in_the_row() => Window.Run(() =>
    {
        const string longest = "Проверить, что длинное русское название сессии не вытесняет время и знак агента";
        var panel = Shown(longest, asleepSince: DateTimeOffset.Now.AddHours(-3));

        var sign = Assert.Single(Window.All<GlyphMark>(panel), mark => Equals(mark.ToolTip, Codex.Name));
        var name = Assert.Single(Window.All<TextBlock>(panel), text => text.Text == longest);
        // The line of the row: the dock that holds the name and, at its right, the time and the sign.
        System.Windows.DependencyObject at = sign;
        while (at is not DockPanel)
        {
            at = System.Windows.Media.VisualTreeHelper.GetParent(at)!;
        }

        var line = (DockPanel)at;
        var lineRight = line.TranslatePoint(new System.Windows.Point(line.ActualWidth, 0), panel).X;
        var signLeft = sign.TranslatePoint(new System.Windows.Point(0, 0), panel).X;
        var signRight = sign.TranslatePoint(new System.Windows.Point(sign.ActualWidth, 0), panel).X;
        var nameRight = name.TranslatePoint(new System.Windows.Point(name.ActualWidth, 0), panel).X;

        Assert.True(signRight <= lineRight + 0.5, $"sign ends at {signRight}, the line at {lineRight}");
        Assert.True(nameRight <= signLeft, $"name ends at {nameRight}, sign starts at {signLeft}");
        Assert.Contains(Window.All<TextBlock>(line), text => text.Text == "3ч" || text.Text == "3h");
    });

    private static TerminalPanel Shown(string name = "Weapon balance", DateTimeOffset? asleepSince = null)
    {
        Motion.TurnOff();
        var panel = new TerminalPanel { Width = 1000, Height = 620 };
        var now = DateTimeOffset.Now;
        TabView[] tabs = [new("Aiko", true, SessionCounts.None, null)];
        RowGroup[] groups = [new(@"C:\work\game", "game", [new SessionRow("a1", name, asleepSince is null ? RowState.Read : RowState.Asleep, "", now.ToUnixTimeSeconds()) { Agent = Codex.Name, Since = asleepSince?.ToUnixTimeSeconds() ?? 0 }])];
        panel.Show(new TerminalView(tabs, null, groups, "Aiko", null, null, MainView.NoSessions, null, null, now));
        return Window.Laid(panel, 1000);
    }
}
