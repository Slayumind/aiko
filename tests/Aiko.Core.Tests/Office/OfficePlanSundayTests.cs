using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// On Sunday the week is over: an empty «later this week» is not drawn (D-567). The twin of
/// OfficePlanSundayTests.swift.
public class OfficePlanSundayTests
{
    private static readonly DateOnly Sunday = new(2026, 12, 6);
    private static readonly DateOnly Monday = new(2026, 12, 7);

    private static PlanColumn Empty(int index) => new(index, [], null, []);

    [Fact]
    public void An_empty_later_this_week_hides_on_sunday_only()
    {
        Assert.True(OfficePlan.Hides(PlanScale.Day, Empty(2), Sunday));
        Assert.False(OfficePlan.Hides(PlanScale.Day, Empty(2), Monday));
    }

    [Fact]
    public void Today_tomorrow_and_the_month_scale_always_stand()
    {
        Assert.False(OfficePlan.Hides(PlanScale.Day, Empty(0), Sunday));
        Assert.False(OfficePlan.Hides(PlanScale.Day, Empty(1), Sunday));
        Assert.False(OfficePlan.Hides(PlanScale.Month, Empty(2), Sunday));
    }
}
