using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// The register of decks and the look of a new deck (D-475, D-476, D-500).
public class OfficeDecksTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 10, 0, 0, TimeSpan.FromHours(1));

    [Fact]
    public void A_code_is_made_from_the_name_the_same_way_on_both_platforms()
    {
        foreach (var row in SpecCases.Json("office-deck-code").GetProperty("cases").EnumerateArray())
        {
            var office = OfficeData.Empty with
            {
                Decks = row.GetProperty("taken").EnumerateArray()
                    .Select(code => new OfficeDeck { Code = code.GetString()!, Name = code.GetString()! })
                    .ToList(),
            };
            var name = row.GetProperty("name").GetString()!;
            var expected = row.GetProperty("code").GetString();
            var elsewhere = row.TryGetProperty("elsewhere", out var other) ? other.EnumerateArray().Select(e => e.GetString()!).ToList() : null;
            var made = OfficeDecks.CodeFor(office, name, elsewhere);

            Assert.True(expected == made, $"{name}: {made}, not {expected}");
        }
    }

    [Fact]
    public void Every_code_made_from_a_name_is_taken_by_AddDeck()
    {
        var office = OfficeData.Empty;
        foreach (var name in new[] { "Aiko", "Aiko", "Здоровье", "Garden Planner App", "2D Art" })
        {
            var code = OfficeDecks.CodeFor(office, name)!;
            var result = OfficeCards.AddDeck(office, new OfficeDeck { Code = code, Name = name }, OfficeActor.Owner);
            Assert.True(result.Done, $"{name}: {result.Refusal}");
            office = result.Office;
        }

        Assert.Equal(["AIKO", "AIKO2", "ZDOR", "GPA", "DA"], office.Decks.Select(d => d.Code));
    }

    [Fact]
    public void The_icons_of_a_deck_are_the_keys_of_the_icon_set()
    {
        var folder = Path.Combine(SpecCases.Repository(), "assets", "icons");
        var keys = File.ReadAllLines(Path.Combine(folder, "DECK-KEYS.txt")).Where(l => l.Trim().Length > 0).Select(l => l.Trim());

        Assert.Equal(keys, OfficeDecks.Icons);
        Assert.Equal(52, OfficeDecks.Icons.Count);
        Assert.All(OfficeDecks.Icons, key => Assert.True(File.Exists(Path.Combine(folder, key + ".svg")), key));
        Assert.Equal(13, OfficeDecks.Colors.Distinct().Count());
        Assert.Equal(OfficeDecks.Colors.Where(color => color != "green"), OfficeDecks.ChoiceColors);
        Assert.Equal("lime", OfficeDecks.SeenColor("green"));
    }

    /// The deck panel edits a deck in place: name, kind, icon and colour change, the code and the
    /// cards stay, and an empty name is refused.
    [Fact]
    public void An_edit_of_a_deck_keeps_its_code_and_cards()
    {
        var office = OfficeData.Empty with { Decks = [new OfficeDeck { Code = "FA", Name = "Family" }] };
        office = Add(office, "FA", "A card", Horizon.Today);

        var edited = OfficeCards.EditDeck(office, "FA", d => d with { Code = "NEW", Name = "Home", Kind = DeckKind.Area, Icon = "heart", Color = "olive" }, OfficeActor.Owner);

        Assert.True(edited.Done);
        var deck = Assert.Single(edited.Office.Decks);
        Assert.Equal(("FA", "Home", DeckKind.Area, "heart", "olive"), (deck.Code, deck.Name, deck.Kind, deck.Icon, deck.Color));
        Assert.Equal("FA", Assert.Single(edited.Office.Cards).Deck);
        Assert.Equal(OfficeRefusal.EmptyTitle, OfficeCards.EditDeck(office, "FA", d => d with { Name = " " }, OfficeActor.Owner).Refusal);
    }

    private static OfficeData Add(OfficeData office, string deck, string title, Horizon when, CardType type = CardType.Task) =>
        OfficeCards.Add(office, deck, title, Now, OfficeActor.Owner, type: type, when: when).Office;
}
