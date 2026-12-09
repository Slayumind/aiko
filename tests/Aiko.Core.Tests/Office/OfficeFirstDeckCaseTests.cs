using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.Core.Tests.Office;

/// The Office with no deck yet by the rows of spec/cases/office-first-deck (D-602).
public class OfficeFirstDeckCaseTests
{
    [Fact]
    public void Every_row_says_whether_the_Office_has_no_deck()
    {
        foreach (var row in SpecCases.Json("office-first-deck").GetProperty("rows").EnumerateArray())
        {
            var offices = row.GetProperty("decks").EnumerateArray().Select(count => Office(count.GetInt32())).ToList();
            Assert.True(row.GetProperty("noDecks").GetBoolean() == OfficeDecks.NoneIn(offices), row.GetProperty("name").GetString());
        }
    }

    [Fact]
    public void The_first_deck_is_the_new_key_of_the_shared_map() =>
        Assert.Equal(InputMap.Pair(InputAction.New, "").Key, OfficeDecks.NewDeckPair.Key);

    private static OfficeData Office(int decks) =>
        new() { Decks = [.. Enumerable.Range(1, decks).Select(n => new OfficeDeck { Code = "D" + n, Name = "Deck " + n })] };
}
