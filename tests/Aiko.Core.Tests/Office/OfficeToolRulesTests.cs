using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// The small rules behind the Office tools: the form of texts (D-473), the deck of a folder, the day
/// plan (D-491, D-492) and the core functions the tools needed.
public class OfficeToolRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 0, 0, TimeSpan.FromHours(1));

    private static readonly DateOnly Monday = new(2026, 11, 23);

    // ---- the form of texts and references: the tables are in spec/cases/office-text ----

    [Fact]
    public void The_warnings_of_a_card_follow_its_type()
    {
        Assert.Empty(OfficeText.Description("A thought.", CardType.Idea));
        Assert.Equal([OfficeTextWarning.NoChecklist], OfficeText.Description("A thought.", CardType.Task));
        Assert.Equal([OfficeTextWarning.LongComment], OfficeText.Comment(new string('a', OfficeText.MaxCommentLength + 1)));
    }

    // ---- folders ----

    [Fact]
    public void A_folder_inside_a_deck_folder_finds_the_deepest_deck()
    {
        var office = OfficeData.Empty with
        {
            Decks =
            [
                new OfficeDeck { Code = "AIKO", Name = "Aiko", Folders = [@"C:\Projects\aiko\"] },
                new OfficeDeck { Code = "SITE", Name = "Site", Folders = [@"C:\Projects\aiko\site"] },
            ],
        };

        Assert.Equal("AIKO", OfficeRefs.DeckOfFolder(office, @"c:\projects\AIKO")?.Code);
        Assert.Equal("AIKO", OfficeRefs.DeckOfFolder(office, @"C:\Projects\aiko\docs")?.Code);
        Assert.Equal("SITE", OfficeRefs.DeckOfFolder(office, @"C:\Projects\aiko\site\src")?.Code);
        Assert.Null(OfficeRefs.DeckOfFolder(office, @"C:\Projects\aikoish"));
        Assert.Null(OfficeRefs.DeckOfFolder(office, null));
    }

    // ---- the day plan ----

    [Fact]
    public void The_day_plan_fits_the_sum_of_both_norms_minus_what_is_taken()
    {
        var home = Office("AIKO", 4) with { DailyNorm = 2 };
        home = OfficeDay.SetFocus(home, 1, FocusList.Today, OfficeActor.Owner).Office;
        var work = Office("KL", 3) with { DailyNorm = 2 };

        var plan = OfficeDayPlan.Propose([new("home", home, true), new("work", work, false)], Monday);

        Assert.Equal(4, plan.Norm);
        Assert.Equal(1, plan.Taken);
        Assert.Equal(3, plan.Picks.Count);
    }

    [Fact]
    public void The_day_plan_takes_later_this_week_first_then_releases_of_this_month_then_to_do()
    {
        var office = Office("AIKO", 4) with { DailyNorm = 9 };
        office = OfficeReleases.Add(office, "AIKO", "R", "", [], OfficeActor.Owner).Office;
        office = OfficeReleases.Plan(office, 1, RoadmapColumn.ThisMonth, Monday, OfficeActor.Owner).Office;
        office = OfficeCards.SetRelease(office, 3, 1, OfficeActor.Owner).Office;
        office = OfficeDay.SetFocus(office, 4, FocusList.Week, OfficeActor.Owner).Office;
        office = OfficeDay.SetFocus(office, 2, FocusList.Tomorrow, OfficeActor.Owner).Office;

        var plan = OfficeDayPlan.Propose([new("home", office, true)], Monday);

        Assert.Equal([4, 3, 1], plan.Picks.Select(p => p.Card.Number));
        Assert.Equal([DayPlanReason.LaterThisWeek, DayPlanReason.ReleaseThisMonth, DayPlanReason.ToDo], plan.Picks.Select(p => p.Reason));
    }

    [Fact]
    public void The_day_plan_leaves_out_blocked_done_and_backlog_cards_and_a_full_day()
    {
        var office = Office("AIKO", 3);
        office = OfficeCards.Add(office, "AIKO", "Waiting", Now, OfficeActor.Owner).Office;
        office = OfficeCards.Block(office, 4, [1]).Office;
        office = OfficeCards.Done(office, 2, Now).Office;
        office = OfficeCards.Place(office, 3, CardStatus.Backlog, Now, OfficeActor.Owner).Office;

        Assert.Empty(OfficeDayPlan.Propose([new("home", office, true)], Monday).Picks);

        var full = Office("AIKO", 2) with { DailyNorm = 1 };
        full = OfficeDay.SetFocus(full, 1, FocusList.Today, OfficeActor.Owner).Office;
        var plan = OfficeDayPlan.Propose([new("home", full, true)], Monday);
        Assert.Equal(0, plan.Free);
        Assert.Empty(plan.Picks);
    }

    // ---- core functions the tools added ----

    [Fact]
    public void A_criterion_gets_new_words_on_the_owners_word_and_keeps_its_tick()
    {
        var office = OfficeReleases.Add(Office("AIKO", 0), "AIKO", "R", "", ["Old"], OfficeActor.Owner).Office;
        office = OfficeReleases.Tick(office, 1, 1, true, OfficeActor.Agent).Office;

        Assert.Equal(OfficeRefusal.OwnerOnly, OfficeReleases.EditCriterion(office, 1, 1, "New", OfficeActor.Agent).Refusal);
        Assert.Equal(OfficeRefusal.NotFound, OfficeReleases.EditCriterion(office, 1, 7, "New", OfficeActor.AgentOnRequest).Refusal);
        var edited = OfficeReleases.EditCriterion(office, 1, 1, " New ", OfficeActor.AgentOnRequest).Office.FindRelease(1)!.Criteria[0];
        Assert.Equal(new ReleaseCriterion { Id = 1, Text = "New", Done = true }, edited);
    }

    [Fact]
    public void The_next_card_can_skip_the_one_the_session_holds()
    {
        var office = Office("AIKO", 2);
        office = OfficeReleases.Add(office, "AIKO", "R", "", [], OfficeActor.Owner).Office;
        office = OfficeCards.SetRelease(office, 1, 1, OfficeActor.Owner).Office;
        office = OfficeCards.SetRelease(office, 2, 1, OfficeActor.Owner).Office;

        Assert.Equal(1, OfficeSessions.NextCard(office, 1, "s")!.Number);
        Assert.Equal(2, OfficeSessions.NextCard(office, 1, "s", skip: 1)!.Number);
    }

    /// A deck with this many cards in To do, each with a closed checklist.
    private static OfficeData Office(string deck, int cards)
    {
        var office = OfficeData.Empty with { Decks = [new OfficeDeck { Code = deck, Name = deck }] };
        for (var i = 1; i <= cards; i++)
        {
            office = OfficeCards.Add(office, deck, "Card " + i, Now, OfficeActor.Owner, "- [x] Item", status: CardStatus.Todo).Office;
        }

        return office;
    }
}
