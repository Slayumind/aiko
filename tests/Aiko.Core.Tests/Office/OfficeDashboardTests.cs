using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.Core.Tests.Office;

/// What the dashboard decides beside the rows of its cases: a click on a division that stands for
/// a whole deck, and the limit of an environment in the summary.
public class OfficeDashboardTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 10, 0, 0, TimeSpan.FromHours(1));

    [Fact]
    public void A_division_of_one_item_selects_it_and_a_division_of_a_deck_selects_the_deck()
    {
        var items = Enumerable.Range(1, StepBars.MostDivisions + 1)
            .Select(number => new DashItem(new PlanKey("Aiko", number), "SL", 0, "Card", Now, null))
            .ToList();
        var full = Column(items);
        var single = Column([items[0]]);

        Assert.Single(full.Bar);
        Assert.Equal(DashPick.OfDeck("SL"), DashSelection.OfBlock(full, full.Bar[0]));
        Assert.Equal(DashPick.OfItem(new PlanKey("Aiko", 1)), DashSelection.OfBlock(single, single.Bar[0]));
    }

    [Fact]
    public void The_limit_is_the_window_closer_to_its_end_with_its_reset()
    {
        var snapshot = new LimitSnapshot("Aiko", LimitSource.StatusLine, Now,
        [
            new LimitWindow(LimitKind.FiveHour, 42, Now.AddMinutes(143.5)),
            new LimitWindow(LimitKind.SevenDay, 20, Now.AddDays(3)),
        ]);

        var limit = DashWaiting.Limit("Aiko", snapshot, Now);

        Assert.Equal("42% · resets in 2h 23m", limit.Text);
        Assert.Equal(LimitTone.Normal, limit.Tone);
    }

    [Fact]
    public void An_environment_without_limits_has_an_empty_place()
    {
        Assert.Equal(new DashLimit("Work", "", LimitTone.Unknown), DashWaiting.Limit("Work", null, Now));
        Assert.Equal(new DashLimit("Work", "", LimitTone.Unknown), DashWaiting.Limit("Work", LimitSnapshot.NoData("Work"), Now));
    }

    private static DashColumn Column(IReadOnlyList<DashItem> items) => new(
        0,
        new DateOnly(2026, 12, 7),
        Now: true,
        Monday: false,
        [new DashGroup("SL", items)],
        StepBars.Layout([.. items.Select(item => new BarItem(item.Deck, 1))]));
}
