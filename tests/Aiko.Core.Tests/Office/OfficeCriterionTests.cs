using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// A card in a release of another deck and on a criterion (D-564). The hold of a criterion by a
/// blocker is in spec/cases/office-release, "tick".
public class OfficeCriterionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.FromHours(1));

    private static OfficeData Office()
    {
        var office = OfficeData.Empty with
        {
            Decks = [new OfficeDeck { Code = "AIKO", Name = "Aiko" }, new OfficeDeck { Code = "SP", Name = "Space" }],
        };
        office = OfficeReleases.Add(office, "AIKO", "Cards", "", ["Works", "Ships"], OfficeActor.Owner).Office;
        return OfficeCards.Add(office, "SP", "Waits for the API", Now, OfficeActor.Owner, type: CardType.Blocker).Office;
    }

    [Fact]
    public void A_card_goes_into_a_release_of_another_deck_and_names_its_criterion()
    {
        var result = OfficeCards.SetRelease(Office(), 1, 1, OfficeActor.AgentOnRequest, criterion: 2);

        Assert.True(result.Done);
        Assert.Equal(1, result.Office.FindCard(1)!.Release);
        Assert.Equal(2, result.Office.FindCard(1)!.Criterion);
    }

    [Fact]
    public void A_criterion_the_release_does_not_have_is_not_found()
    {
        var result = OfficeCards.SetRelease(Office(), 1, 1, OfficeActor.Owner, criterion: 9);

        Assert.Equal(OfficeRefusal.NotFound, result.Refusal);
    }

    [Fact]
    public void Taking_the_card_out_of_its_release_takes_the_criterion_too()
    {
        var office = OfficeCards.SetRelease(Office(), 1, 1, OfficeActor.Owner, criterion: 2).Office;
        var result = OfficeCards.SetRelease(office, 1, null, OfficeActor.Owner);

        Assert.Null(result.Office.FindCard(1)!.Release);
        Assert.Null(result.Office.FindCard(1)!.Criterion);
    }

    [Fact]
    public void The_criterion_goes_through_the_file()
    {
        var office = OfficeCards.SetRelease(Office(), 1, 1, OfficeActor.Owner, criterion: 2).Office;

        Assert.Equal(2, OfficeFile.ReadOffice(OfficeFile.Write(office)).Value.FindCard(1)!.Criterion);
    }
}
