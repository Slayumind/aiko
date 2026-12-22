using Aiko.Core;

namespace Aiko.Core.Tests;

public class IslandRevealTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 14, 12, 0, 0, TimeSpan.Zero);

    private static CardState Card(string environment, int percent, bool stale = false) =>
        CardState.From(
            new LimitSnapshot(environment, LimitSource.StatusLine, stale ? Now.AddHours(-2) : Now, [new LimitWindow(LimitKind.FiveHour, percent, Now.AddHours(3))]),
            Now);

    [Theory]
    [InlineData(65, 76, true)]
    [InlineData(80, 91, true)]
    [InlineData(40, 95, true)]
    [InlineData(74, 75, true)]
    [InlineData(95, 100, true)]
    [InlineData(65, 71, false)]
    [InlineData(76, 80, false)]
    [InlineData(91, 20, false)]
    [InlineData(40, 60, false)]
    public void The_island_opens_when_a_limit_reaches_its_next_step(int before, int after, bool opens)
    {
        Assert.Equal(opens ? ["Work"] : [], IslandReveal.Risen([Card("Work", before)], [Card("Work", after)]));
    }

    [Fact]
    public void The_first_numbers_and_numbers_after_a_silence_do_not_open_it()
    {
        Assert.Empty(IslandReveal.Risen([], [Card("Work", 92)]));
        Assert.Empty(IslandReveal.Risen([Card("Work", 50, stale: true)], [Card("Work", 92)]));
    }

    [Fact]
    public void Only_the_environment_that_reached_a_step_is_named()
    {
        var before = new[] { Card("Aiko", 30), Card("Work", 65) };
        var after = new[] { Card("Aiko", 31), Card("Work", 78) };

        Assert.Equal(["Work"], IslandReveal.Risen(before, after));
    }
}
