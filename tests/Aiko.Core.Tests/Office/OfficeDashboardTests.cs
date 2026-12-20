using Aiko.Core.Office;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests.Office;

/// What the dashboard decides beside the rows of its cases: a click on a division that stands for
/// a whole deck, and the limit of an environment in the summary.
[Collection(StringsCollection.Name)]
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

        var limit = DashWaiting.Limit("Aiko", LimitBadge.For(snapshot, Now), Now);

        Assert.Equal("42% · resets in 2h 23m", limit.Text);
        Assert.Equal(LimitTone.Normal, limit.Tone);

        // Of two agents the line names the one it speaks of.
        Assert.Equal("Codex 42% · resets in 2h 23m", DashWaiting.Limit("Aiko", LimitBadge.For(snapshot, Now)!.Value with { Agent = "codex" }, Now).Text);
    }

    [Fact]
    public void An_environment_without_limits_has_an_empty_place()
    {
        Assert.Equal(new DashLimit("Work", "", LimitTone.Unknown), DashWaiting.Limit("Work", null, Now));
        Assert.Equal(new DashLimit("Work", "", LimitTone.Unknown), DashWaiting.Limit("Work", LimitBadge.For(LimitSnapshot.NoData("Work"), Now), Now));
    }

    [Fact]
    public void Nothing_ever_done_is_not_the_same_as_a_week_that_just_began()
    {
        var empty = new DashOffice("Aiko", new OfficeData(), OfficeArchive.Empty);
        var old = empty with { Office = new OfficeData { Cards = [new OfficeCard { Number = 1, Title = "Card", Created = Now.AddDays(-50), When = Horizon.Done, DoneAt = Now.AddDays(-40) }] } };

        Assert.False(OfficeDashboard.Started([empty]));
        Assert.True(OfficeDashboard.Started([empty, old]));
    }

    [Theory]
    [InlineData(StringLanguage.Russian, "7–13 декабря", "30 ноября – 6 декабря")]
    [InlineData(StringLanguage.English, "December 7–13", "November 30 – December 6")]
    public void The_days_of_a_week_name_a_shared_month_once(StringLanguage language, string one, string two)
    {
        using var _ = TestLanguage.Speak(language);

        Assert.Equal(one, DateWords.Days(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 13)));
        Assert.Equal(two, DateWords.Days(new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 6)));
    }

    private static DashColumn Column(IReadOnlyList<DashItem> items) => new(
        0,
        new DateOnly(2026, 12, 7),
        Now: true,
        Ahead: false,
        [new DashGroup("SL", items)],
        StepBars.Layout([.. items.Select(item => new BarItem(item.Deck, 1))]));
}
