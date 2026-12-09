using System.Text.Json;
using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// spec/cases/deck-move: a deck moves to the Office of another environment.
public class DeckMoveCaseTests
{
    private static readonly JsonElement Cases = SpecCases.Json("deck-move");
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    public static TheoryData<string> Names() => [.. Cases.GetProperty("cases").EnumerateArray().Select(c => c.GetProperty("name").GetString()!)];

    [Theory]
    [MemberData(nameof(Names))]
    public void The_deck_moves_as_the_case_says(string name)
    {
        var row = Cases.GetProperty("cases").EnumerateArray().First(c => c.GetProperty("name").GetString() == name);
        var actor = row.GetProperty("actor").GetString() switch
        {
            "owner" => OfficeActor.Owner,
            "asked" => OfficeActor.AgentOnRequest,
            _ => OfficeActor.Agent,
        };
        var result = OfficeDeckMove.Move(From(), To(row.GetProperty("taken").GetBoolean()), row.GetProperty("deck").GetString()!, actor);

        var refusal = row.GetProperty("refusal");
        Assert.Equal(refusal.ValueKind == JsonValueKind.Null ? null : Pascal(refusal.GetString()!), result.Refusal?.ToString());

        Assert.Equal(Texts(row, "fromDecks"), result.From.Office.Decks.Select(d => d.Code));
        Assert.Equal(Numbers(row, "fromReleases"), result.From.Office.Releases.Select(r => r.Number));
        Assert.Equal(Numbers(row, "fromArchive"), result.From.Archive.Cards.Select(c => c.Number));
        Assert.Equal(row.GetProperty("fromSessions").GetInt32(), result.From.Office.Sessions.Count);
        Assert.Equal(
            row.GetProperty("fromCards").EnumerateArray().Select(c => $"{c[0].GetInt32()}:{List(c[1])}"),
            result.From.Office.Cards.Select(c => $"{c.Number}:{string.Join(",", c.Blocks)}"));

        Assert.Equal(Texts(row, "toDecks"), result.To.Office.Decks.Select(d => d.Code));
        Assert.Equal(Numbers(row, "toReleases"), result.To.Office.Releases.Select(r => r.Number));
        Assert.Equal(Placed(row, "toCards"), result.To.Office.Cards.Select(Place));
        Assert.Equal(Placed(row, "toArchive"), result.To.Archive.Cards.Select(Place));
        var next = row.GetProperty("next");
        Assert.Equal((next[0].GetInt32(), next[1].GetInt32()), (result.To.Office.FirstFreeCard, result.To.Office.FirstFreeRelease));
        Assert.Equal(
            row.GetProperty("numbers").EnumerateArray().Select(n => $"{n[0].GetInt32()}:{n[1].GetInt32()}"),
            result.Cards.OrderBy(x => x.Key).Select(x => $"{x.Key}:{x.Value}"));

        // What a card carries comes along whole: comments and the repeat.
        if (result.Done)
        {
            var card = result.To.Office.FindCard(result.Cards[5])!;
            Assert.Equal("first", card.Comments.Single().Body);
            Assert.Equal(CardRepeat.Weekly, card.Repeat);
        }
    }

    [Fact]
    public void The_agent_moves_a_deck_on_the_owners_word_and_reads_the_new_numbers()
    {
        static string Call(string to, bool asked) =>
            "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"office_deck_move\",\"arguments\":{\"deck\":\"CO\",\"to\":\"" + to + "\",\"ownerAsked\":" + (asked ? "true" : "false") + "}}}";
        Assert.Equal("Personal", OfficeServer.MoveTarget(Call("Personal", asked: true)));
        Assert.Null(OfficeServer.MoveTarget("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"office_decks","arguments":{}}}"""));
        Assert.Equal("Work", OfficeServer.MoveSource(Call("Personal", asked: true), [new("Personal", ["AIKO"]), new("Work", ["CO", "KL"])]));

        var (line, from, to) = OfficeServer.AnswerMove(Call("Personal", asked: true), From(), "Work", To(taken: false), "Personal");
        var text = JsonDocument.Parse(line!).RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString();
        Assert.Contains("Moved deck CO · Career from Work to Personal. Cards: 3, releases: 1.", text);
        Assert.Contains("CO-5 → CO-12", text);
        Assert.Null(from.Office.FindDeck("CO"));
        Assert.NotNull(to.Office.FindDeck("CO"));

        var (alone, _, kept) = OfficeServer.AnswerMove(Call("Personal", asked: false), From(), "Work", To(taken: false), "Personal");
        Assert.Contains("\"isError\":true", alone);
        Assert.Null(kept.Office.FindDeck("CO"));

        var (same, _, _) = OfficeServer.AnswerMove(Call("Work", asked: true), From(), "Work", From(), "Work");
        Assert.Contains("already in the environment Work", same);
    }

    /// A card half way into the archive is in both files: it moves once, as its Office copy.
    [Fact]
    public void A_card_in_both_files_moves_once()
    {
        var book = From();
        book = book with { Archive = book.Archive with { Cards = [.. book.Archive.Cards, Card(6, "CO") with { ArchivedAt = Now }] } };

        var result = OfficeDeckMove.Move(book, To(taken: false), "CO", OfficeActor.Owner);

        Assert.Equal(3, result.Cards.Count);
        Assert.Single(result.To.Office.Cards, c => c.Title == "Card 6");
        Assert.DoesNotContain(result.To.Archive.Cards, c => c.Title == "Card 6");
    }

    /// A card of another deck in a release of the deck that moves lets go of the release.
    [Fact]
    public void A_card_that_stays_lets_go_of_a_release_that_moved()
    {
        var book = From();
        book = book with { Office = book.Office with { Cards = [.. book.Office.Cards.Select(c => c.Number == 9 ? c with { Release = 2, Wave = 1, Criterion = 1 } : c)] } };

        var left = OfficeDeckMove.Move(book, To(taken: false), "CO", OfficeActor.Owner).From.Office.FindCard(9)!;

        Assert.Null(left.Release);
        Assert.Null(left.Wave);
        Assert.Null(left.Criterion);
    }

    private static string Place(OfficeCard c) => $"{c.Number}:{c.Release}:{c.Wave}:{string.Join(",", c.Blocks)}";

    private static IEnumerable<string> Placed(JsonElement row, string key) =>
        row.GetProperty(key).EnumerateArray().Select(c => $"{c[0].GetInt32()}:{Id(c[1])}:{Id(c[2])}:{List(c[3])}");

    private static IEnumerable<string> Texts(JsonElement row, string key) => row.GetProperty(key).EnumerateArray().Select(x => x.GetString()!);

    private static IEnumerable<int> Numbers(JsonElement row, string key) => row.GetProperty(key).EnumerateArray().Select(x => x.GetInt32());

    private static string List(JsonElement list) => string.Join(",", list.EnumerateArray().Select(x => x.GetInt32()));

    private static int? Id(JsonElement value) => value.ValueKind == JsonValueKind.Null ? null : value.GetInt32();

    private static string Pascal(string name) => char.ToUpperInvariant(name[0]) + name[1..];

    private static OfficeCard Card(int number, string deck, int? release = null, int? wave = null, int[]? blocks = null) => new()
    {
        Number = number,
        Deck = deck,
        Title = "Card " + number,
        Created = Now,
        Release = release,
        Wave = wave,
        Blocks = blocks ?? [],
    };

    private static OfficeBook From() => new(
        new OfficeData
        {
            NextCard = 10,
            NextRelease = 4,
            Decks = [new OfficeDeck { Code = "CO", Name = "Career" }, new OfficeDeck { Code = "KL", Name = "Kodiaks" }],
            Releases =
            [
                new OfficeRelease { Number = 2, Deck = "CO", Name = "Next step", Waves = [new ReleaseWave { Id = 1, Name = "CV" }] },
                new OfficeRelease { Number = 3, Deck = "KL", Name = "Plan" },
            ],
            Cards =
            [
                Card(5, "CO", release: 2, wave: 1, blocks: [6]) with
                {
                    Repeat = CardRepeat.Weekly,
                    Comments = [new OfficeComment { At = Now, Author = "agent", Body = "first" }],
                },
                Card(6, "CO", blocks: [9]),
                Card(9, "KL", blocks: [5]),
            ],
            Sessions =
            [
                new SessionLink { Session = "a", Deck = "CO", Since = Now },
                new SessionLink { Session = "b", Deck = "KL", Since = Now },
            ],
        },
        new OfficeArchive { Cards = [Card(7, "CO", release: 2) with { ArchivedAt = Now }] });

    private static OfficeBook To(bool taken) => new(
        new OfficeData
        {
            NextCard = 12,
            NextRelease = 5,
            Decks = [new OfficeDeck { Code = "AIKO", Name = "Aiko" }, .. taken ? [new OfficeDeck { Code = "CO", Name = "Other" }] : Array.Empty<OfficeDeck>()],
            Releases = [new OfficeRelease { Number = 4, Deck = "AIKO", Name = "Cards" }],
            Cards = [Card(10, "AIKO", release: 4)],
        },
        OfficeArchive.Empty);
}
