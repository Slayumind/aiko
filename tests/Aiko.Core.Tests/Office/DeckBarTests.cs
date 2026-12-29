using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.Core.Tests.Office;

/// The bars over the columns of a deck (AIKO-762): a division is one card, the cards of one release
/// stand together; by months a division is one release, as bright as the share of its criteria.
public sealed class DeckBarTests
{
    [Fact]
    public void A_column_of_cards_has_a_division_per_card_grouped_by_release()
    {
        var first = Release(1, ticked: 0, of: 2);
        var column = new DeckColumn(Horizon.Today, [Group(first, Card(1, done: true), Card(2, done: false)), Group(null, Card(3, done: false))], []);

        var bar = column.Bar;

        Assert.Equal(["1", "1", ""], bar.Select(block => block.Group));
        Assert.Equal([StepBars.Levels - 1, 0, 0], bar.Select(block => block.Level));
    }

    [Fact]
    public void A_column_of_releases_has_a_division_per_release_as_bright_as_its_criteria()
    {
        var column = new DeckMonthColumn(DeckMonth.ThisMonth, [Row(Release(1, ticked: 2, of: 2)), Row(Release(2, ticked: 0, of: 3))]);

        var bar = column.Bar;

        Assert.Equal(2, bar.Count);
        Assert.Equal([StepBars.Levels - 1, 0], bar.Select(block => block.Level));
    }

    private static OfficeCard Card(int number, bool done) =>
        new() { Number = number, Deck = "GAME", Title = "Card " + number, Created = DateTimeOffset.UnixEpoch, When = done ? Horizon.Done : Horizon.Today };

    private static DeckGroup Group(OfficeRelease? release, params OfficeCard[] cards) =>
        new(release, [.. cards.Select(card => new DeckCard(card, StateSign.Open, 0, 0, release?.Number))]);

    private static OfficeRelease Release(int number, int ticked, int of) => new()
    {
        Number = number,
        Deck = "GAME",
        Name = "Release " + number,
        Criteria = [.. Enumerable.Range(0, of).Select(at => new ReleaseCriterion { Id = at, Text = "Criterion", Done = at < ticked })],
    };

    private static DeckMonthRow Row(OfficeRelease release) =>
        new(release, release.Criteria.Count(c => c.Done), release.Criteria.Count, 0, 0);
}
