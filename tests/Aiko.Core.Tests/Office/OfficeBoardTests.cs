using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

public class OfficeBoardTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 0, 0, TimeSpan.FromHours(1));

    private static readonly DateOnly Today = new(2026, 11, 23);

    [Fact]
    public void A_column_groups_cards_by_releases_in_roadmap_order_then_without_a_release()
    {
        var office = Deck();
        office = OfficeReleases.Plan(office, 2, RoadmapColumn.ThisMonth, Today, OfficeActor.Owner).Office;

        var groups = OfficeBoard.Groups(office, "AIKO", Horizon.Later, Today);

        // Release 2 is this month, release 1 later: the roadmap puts 2 first.
        Assert.Equal([2, 1, (int?)null], groups.Select(g => g.Release?.Number));
        Assert.Equal(["Later card", "Other later card"], groups[1].Cards.Select(c => c.Title));
        Assert.Equal(["Loose card"], groups[2].Cards.Select(c => c.Title));
    }

    [Fact]
    public void Done_ends_with_the_shipped_releases_from_the_newest()
    {
        var office = Deck();
        office = OfficeReleases.Add(office, "AIKO", "Old", "", [], OfficeActor.Owner).Office;
        office = OfficeReleases.Add(office, "AIKO", "New", "", [], OfficeActor.Owner).Office;
        office = OfficeCards.Add(office, "AIKO", "Old card", Now, OfficeActor.Owner, when: Horizon.Done, release: 3).Office;
        office = OfficeCards.Add(office, "AIKO", "New card", Now, OfficeActor.Owner, when: Horizon.Done, release: 4).Office;
        office = OfficeCards.Add(office, "AIKO", "Done loose card", Now, OfficeActor.Owner, when: Horizon.Done).Office;
        office = OfficeReleases.Ship(office, 3, Now.AddDays(-10), OfficeActor.Owner).Office;
        office = OfficeReleases.Ship(office, 4, Now, OfficeActor.Owner).Office;

        var groups = OfficeBoard.Groups(office, "AIKO", Horizon.Done, Today);

        Assert.Equal([null, 4, (int?)3], groups.Select(g => g.Release?.Number));
    }

    /// The summary of a shipped release (D-591): its cards, and the days from the first card made
    /// to the ship; a release shipped the day it began took one day.
    [Fact]
    public void A_shipped_release_sums_up_its_cards_and_days()
    {
        var office = Deck();
        office = OfficeReleases.Add(office, "AIKO", "Duet", "", [], OfficeActor.Owner).Office;
        office = OfficeCards.Add(office, "AIKO", "First", Now.AddDays(-13), OfficeActor.Owner, when: Horizon.Done, release: 3).Office;
        office = OfficeCards.Add(office, "AIKO", "Last", Now.AddDays(-1), OfficeActor.Owner, when: Horizon.Done, release: 3).Office;
        Assert.Null(OfficeReleases.Summary(office, 3));

        office = OfficeReleases.Ship(office, 3, Now, OfficeActor.Owner).Office;
        Assert.Equal(new ShipSummary(2, 13, new DateOnly(2026, 11, 10)), OfficeReleases.Summary(office, 3));

        office = OfficeReleases.Add(office, "AIKO", "Quick", "", [], OfficeActor.Owner).Office;
        office = OfficeReleases.Ship(office, 4, Now, OfficeActor.Owner).Office;
        Assert.Equal(new ShipSummary(0, 1, Today), OfficeReleases.Summary(office, 4));
    }

    [Fact]
    public void A_group_with_no_cards_in_the_column_is_not_shown()
    {
        var groups = OfficeBoard.Groups(Deck(), "AIKO", Horizon.Today, Today);

        Assert.Empty(groups);
    }

    [Fact]
    public void The_order_inside_a_group_follows_the_place_in_the_column()
    {
        var office = Deck();
        office = OfficeCards.Move(office, 3, Horizon.Later, Now, before: 2).Office;

        var group = OfficeBoard.Groups(office, "AIKO", Horizon.Later, Today).Single(g => g.Release?.Number == 1);

        Assert.Equal(["Other later card", "Later card"], group.Cards.Select(c => c.Title));
    }

    [Fact]
    public void A_card_let_go_at_the_end_of_its_group_lands_after_its_group_not_at_the_end_of_the_column()
    {
        // Later by order: 1 (none), 2 and 3 (release 1), 4 (release 2).
        var office = Deck();

        var dropped = OfficeBoard.Drop(office, 2, Horizon.Later, null, Now);

        Assert.True(dropped.Done);
        Assert.Equal([1, 3, 2, 4], OfficeBoard.Cards(dropped.Office, "AIKO", Horizon.Later).Select(c => c.Number));
    }

    [Fact]
    public void A_card_let_go_at_the_end_of_the_last_group_of_its_own_column_goes_to_the_end()
    {
        var office = Deck();

        var dropped = OfficeBoard.Drop(office, 4, Horizon.Later, null, Now).Office;
        dropped = OfficeBoard.Drop(dropped, 1, Horizon.Later, null, Now).Office;

        Assert.Equal([2, 3, 4, 1], OfficeBoard.Cards(dropped, "AIKO", Horizon.Later).Select(c => c.Number));
    }

    [Fact]
    public void A_card_let_go_in_another_column_changes_its_horizon_and_keeps_the_checklist_rule()
    {
        var office = Deck();
        office = OfficeCards.Edit(office, 2, description: "- [ ] Open").Office;

        var refused = OfficeBoard.Drop(office, 2, Horizon.Done, null, Now);
        var moved = OfficeBoard.Drop(office, 3, Horizon.Today, null, Now);

        Assert.Equal(OfficeRefusal.OpenChecklist, refused.Refusal);
        Assert.Equal(1, refused.Count);
        Assert.Equal(Horizon.Today, moved.Office.FindCard(3)!.When);
    }

    [Fact]
    public void A_release_of_another_deck_puts_the_card_among_the_cards_without_a_release()
    {
        var office = Deck();
        office = OfficeReleases.Add(office, "CC", "Crawler release", "", [], OfficeActor.Owner).Office;
        office = office with { Cards = office.Cards.Select(c => c.Number == 1 ? c with { Release = 3 } : c).ToList() };

        var groups = OfficeBoard.Groups(office, "AIKO", Horizon.Later, Today);

        Assert.Null(OfficeBoard.GroupOf(office, office.FindCard(1)!));
        Assert.Contains(groups, g => g.Release is null && g.Cards.Any(c => c.Number == 1));
    }

    [Fact]
    public void A_card_is_blocked_only_by_a_blocker_that_is_not_done()
    {
        var office = Deck();
        office = OfficeCards.Block(office, 1, [2]).Office;

        Assert.True(OfficeBoard.IsBlocked(office, 2));
        Assert.False(OfficeBoard.IsBlocked(office, 1));

        office = OfficeCards.Done(office, 1, Now).Office;
        Assert.False(OfficeBoard.IsBlocked(office, 2));
    }

    /// Card 1 has no release, cards 2 and 3 are in release 1 (later), card 4 in release 2.
    private static OfficeData Deck()
    {
        var office = OfficeData.Empty with
        {
            Decks = [new OfficeDeck { Code = "AIKO", Name = "Aiko" }, new OfficeDeck { Code = "CC", Name = "Code Crawler" }],
        };
        office = OfficeReleases.Add(office, "AIKO", "Later", "", [], OfficeActor.Owner).Office;
        office = OfficeReleases.Add(office, "AIKO", "Soon", "", [], OfficeActor.Owner).Office;
        office = OfficeCards.Add(office, "AIKO", "Loose card", Now, OfficeActor.Owner).Office;
        office = OfficeCards.Add(office, "AIKO", "Later card", Now, OfficeActor.Owner, release: 1).Office;
        office = OfficeCards.Add(office, "AIKO", "Other later card", Now, OfficeActor.Owner, release: 1).Office;
        office = OfficeCards.Add(office, "AIKO", "Soon card", Now, OfficeActor.Owner, release: 2).Office;
        return OfficeCards.Add(office, "CC", "Card of another deck", Now, OfficeActor.Owner).Office;
    }
}
