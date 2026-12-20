using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Aiko.Core;

namespace Aiko.App.Tests;

public sealed class AgentPlusTests
{
    private static readonly AgentDescription[] Two = [AgentCatalog.Claude, AgentCatalog.Find("codex")!];

    /// A hole between the names let the mouse out on its way, and the names closed under it.
    [Fact]
    public void Every_point_of_the_open_names_belongs_to_a_button() => Window.Run(() =>
    {
        var plus = Open();

        for (var x = 0.5; x < plus.ActualWidth; x++)
        {
            Assert.True(ButtonAt(plus, x) is not null, $"nothing under the mouse at {x} of {plus.ActualWidth}");
        }
    });

    [Fact]
    public void The_agent_of_the_environment_opens_where_the_plus_was() => Window.Run(() =>
    {
        var closed = Window.Laid(new AgentPlus(Two, _ => { })).ActualWidth;
        var plus = Open();

        for (var fromRight = 0.5; fromRight < closed; fromRight++)
        {
            Assert.Equal(string.Format(Strings.TerminalNewSessionWith, "Claude"), ButtonAt(plus, plus.ActualWidth - fromRight)?.ToolTip);
        }
    });

    [Fact]
    public void The_open_names_take_the_place_of_the_buttons_beside_them() => Window.Run(() =>
    {
        var covered = new List<(bool, bool)>();
        var plus = new AgentPlus(Two, _ => { });
        plus.Changed += (open, covers) => covered.Add((open, covers));

        plus.Open(true);
        plus.Open(false);

        Assert.Equal([(true, true), (false, false)], covered);
    });

    private static AgentPlus Open()
    {
        var plus = new AgentPlus(Two, _ => { });
        plus.Open(true);
        return Window.Laid(plus);
    }

    private static Button? ButtonAt(AgentPlus plus, double x)
    {
        var hit = VisualTreeHelper.HitTest(plus, new Point(x, plus.ActualHeight / 2))?.VisualHit;
        while (hit is not null and not Button)
        {
            hit = VisualTreeHelper.GetParent(hit);
        }

        return hit as Button;
    }
}
