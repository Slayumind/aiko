using System.Windows.Controls;
using Aiko.Core;

namespace Aiko.App.Tests;

/// The choice at the plus shows the signs of the agents in place of their names; the names are in
/// the tips. The sign in a row is in SessionRowTests.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
public sealed class AgentSignPlusTests
{
    private static readonly AgentDescription Codex = AgentCatalog.Find("codex")!;

    [Fact]
    public void The_choice_at_the_plus_shows_signs_with_names_in_the_tips() => Window.Run(() =>
    {
        var plus = new AgentPlus([AgentCatalog.Claude, Codex], _ => { });
        plus.Open(true);
        Window.Laid(plus);

        Assert.DoesNotContain(Window.All<TextBlock>(plus), text => text.Text == Codex.Name || text.Text == AgentCatalog.Claude.Name);
        Assert.Contains(Window.All<Button>(plus), button => (button.ToolTip as string)?.Contains(Codex.Name, StringComparison.Ordinal) == true);
    });
}
