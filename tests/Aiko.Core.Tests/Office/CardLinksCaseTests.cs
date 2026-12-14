using System.Text.Json;
using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// The links in the words of a card (D-644): the table of spec/cases/card-links, which
/// CardLinksCaseTests on the Mac reads the same way.
public class CardLinksCaseTests
{
    private static readonly JsonElement Cases = SpecCases.Json("card-links");

    [Fact]
    public void A_log_gives_its_decisions()
    {
        foreach (var row in Rows("logs"))
        {
            var expected = row.GetProperty("decisions").EnumerateArray()
                .Select(d => new Decision(Text(d, "id")!, Text(d, "title")!, Text(d, "date"), Text(d, "body")!));

            Assert.Equal(expected, DecisionLog.Read(Text(row, "text")!));
        }
    }

    [Fact]
    public void A_log_is_known_by_its_path()
    {
        foreach (var row in Rows("isLog"))
        {
            Assert.Equal(row.GetProperty("log").GetBoolean(), DecisionLog.IsLog(Text(row, "path")!));
        }
    }

    [Fact]
    public void The_words_of_a_card_lead_to_what_they_name()
    {
        var (office, sources) = (Office(), Sources());
        foreach (var row in Rows("texts"))
        {
            var text = Text(row, "text")!;
            var expected = row.GetProperty("links").EnumerateArray().Select(link =>
                string.Join(" | ", link.EnumerateArray().Select(part => part.ToString())));

            var pieces = CardLinks.Split(text, office, row.GetProperty("card").GetInt32(), sources);

            Assert.Equal(text, string.Concat(pieces.Select(piece => piece.Text)));
            Assert.Equal(expected, pieces.Where(piece => piece.Link is not null).Select(Words));
        }
    }

    [Fact]
    public void A_card_knows_who_names_it()
    {
        var office = Office();
        foreach (var row in Rows("mentions"))
        {
            Assert.Equal(
                row.GetProperty("by").EnumerateArray().Select(number => number.GetInt32()),
                CardLinks.Mentions(office, row.GetProperty("card").GetInt32()).Select(card => card.Number));
        }
    }

    [Fact]
    public void A_link_says_what_it_opens()
    {
        var pieces = CardLinks.Split("TEA-14 D-1", Office(), 12, Sources());

        Assert.Equal(["Buy a kettle", "Green tea only"], pieces.Where(piece => piece.Link is not null).Select(piece => piece.Link!.Title));
    }

    private static string Words(TextPiece piece) => string.Join(" | ", new[]
    {
        piece.Text, piece.Link!.Kind.ToString().ToLowerInvariant(), piece.Link.Target, piece.Link.Line?.ToString(),
    }.OfType<string>());

    private static OfficeData Office() => OfficeData.Empty with
    {
        Decks = [.. new[] { "TEA", "CUP" }.Select(code => new OfficeDeck { Code = code, Name = code })],
        Cards = [.. Cases.GetProperty("office").GetProperty("cards").EnumerateArray().Select(Card)],
    };

    private static OfficeCard Card(JsonElement card) => new()
    {
        Number = card.GetProperty("number").GetInt32(),
        Deck = Text(card, "deck"),
        Title = Text(card, "title")!,
        Created = DateTimeOffset.UnixEpoch,
        Description = Text(card, "description")!,
        When = Enum.Parse<Horizon>(Text(card, "when")!),
        Comments = card.TryGetProperty("comments", out var comments)
            ? [.. comments.EnumerateArray().Select(body => new OfficeComment { At = DateTimeOffset.UnixEpoch, Author = "agent", Body = body.GetString()! })]
            : [],
    };

    private static DeckSources Sources() => new(
        Rows("logs").SelectMany(row => DecisionLog.Read(Text(row, "text")!)),
        Rows("folders").Select(row => new FolderFiles(Text(row, "folder")!, [.. row.GetProperty("files").EnumerateArray().Select(file => file.GetString()!)])),
        Cases.GetProperty("hidden").EnumerateArray().Select(file => file.GetString()!).ToList().Contains);

    private static List<JsonElement> Rows(string name)
    {
        var rows = Cases.GetProperty(name).EnumerateArray().ToList();
        Assert.NotEmpty(rows);
        return rows;
    }

    private static string? Text(JsonElement row, string name) => row.GetProperty(name).GetString();
}
