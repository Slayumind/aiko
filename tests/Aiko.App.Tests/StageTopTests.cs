using System.Windows;
using System.Windows.Controls;

namespace Aiko.App.Tests;

/// The second choice of a stage stands twice as far from the first as the other parts, and at the edge
/// when it goes to a new line: its own margin went with it, and it stood 14 to the right of the head.
public sealed class StageTopTests
{
    [Fact]
    public void The_second_choice_keeps_its_distance_on_a_line_and_the_edge_on_a_new_one() => Window.Run(() =>
    {
        var gap = Tokens.Get<double>("Space14");
        var (first, second) = Laid(400);
        Assert.Equal(first + 100 + (2 * gap), second.X, 0.5);
        Assert.Equal(0, second.Y);

        (_, second) = Laid(210);
        Assert.Equal(0, second.X);
        Assert.True(second.Y > 0);
    });

    private static (double First, Point Second) Laid(double width)
    {
        var first = new Border { Width = 100, Height = 20 };
        var second = new Border { Width = 100, Height = 20 };
        var top = new StageTop { Apart = second };
        top.Children.Add(first);
        top.Children.Add(second);
        Window.Laid(top, width);
        return (first.TranslatePoint(default, top).X, second.TranslatePoint(default, top));
    }
}
