using System.Text.Json;
using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// spec/cases/deck-folder: where a session of a deck starts and which deck a folder belongs to.
public class DeckFolderCaseTests
{
    private static readonly JsonElement Cases = SpecCases.Json("deck-folder");

    private static OfficeData Office() => new()
    {
        Decks = [.. Cases.GetProperty("decks").EnumerateArray().Select(deck => new OfficeDeck
        {
            Code = deck.GetProperty("code").GetString()!,
            Name = deck.GetProperty("name").GetString()!,
            Folders = [.. deck.GetProperty("folders").EnumerateArray().Select(folder => folder.GetString()!)],
        })],
    };

    [Fact]
    public void A_session_of_a_deck_starts_in_the_folder_of_the_cases()
    {
        var office = Office();
        var officeFolder = Cases.GetProperty("office").GetString()!;
        foreach (var row in Cases.GetProperty("start").EnumerateArray())
        {
            Assert.True(OfficeRefs.SessionFolder(office, row[0].GetString(), officeFolder) == row[1].GetString(), row.GetRawText());
        }
    }

    [Fact]
    public void A_folder_belongs_to_the_deck_of_the_cases()
    {
        var office = Office();
        foreach (var row in Cases.GetProperty("of").EnumerateArray())
        {
            Assert.True(OfficeRefs.DeckOfFolder(office, row[0].GetString())?.Code == row[1].GetString(), row.GetRawText());
        }
    }
}
