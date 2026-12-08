using System.Globalization;
using System.Text.Json;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.Core.Tests.Office;

/// The register of decks and the deck screen by the rows of spec/cases/office-decks (D-554): the
/// counts and «сейчас», the summary, the groups with the shipped releases folded, where a dragged
/// card lands, the selection, Esc and the keys lines. OfficeDecksCaseTests on the Mac reads the same
/// file.
public class OfficeDecksCaseTests
{
    private static JsonElement Cases => SpecCases.Json("office-decks");

    private static DateOnly Today => DateOnly.ParseExact(Cases.GetProperty("today").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static IReadOnlyList<PlanOffice> Offices() =>
        [.. Cases.GetProperty("offices").EnumerateArray().Select(o => new PlanOffice(o.GetProperty("environment").GetString()!, OfficeRuleCaseTests.ReadOffice(o.GetProperty("office"))))];

    private static DeckBoard Board() => OfficeBoard.Board(Offices()[0].Office, Cases.GetProperty("board").GetProperty("deck").GetString()!, Today)!;

    [Fact]
    public void The_register_counts_every_deck_and_names_its_release_of_this_month()
    {
        var register = OfficeDecks.Register(Offices(), Today);
        var expected = Cases.GetProperty("register").EnumerateArray().ToList();

        Assert.Equal(expected.Select(e => e.GetProperty("environment").GetString()), register.Environments.Select(e => e.Environment));
        foreach (var (want, environment) in expected.Zip(register.Environments))
        {
            var decks = want.GetProperty("decks").EnumerateArray().ToList();
            Assert.Equal(decks.Count, environment.Decks.Count);
            foreach (var (deck, line) in decks.Zip(environment.Decks))
            {
                var name = deck.GetProperty("code").GetString()!;
                Assert.Equal(name, line.Deck.Code);
                Assert.True(deck.GetProperty("counts").EnumerateArray().Select(c => c.GetInt32()).SequenceEqual(line.Counts), name);
                Assert.Equal(Numbers(deck.GetProperty("releases")), line.Releases.Select(r => (int?)r.Number));
                Assert.True(deck.GetProperty("shipped").GetInt32() == line.Shipped, name);
                Assert.True(Maybe(deck.GetProperty("now")) == line.Now?.Number, name);
                Assert.True(deck.GetProperty("ticked").GetInt32() == line.Ticked, name);
                Assert.True(deck.GetProperty("criteria").GetInt32() == line.Criteria, name);
                Assert.Equal(
                    deck.GetProperty("bar").EnumerateArray().Select(b => (b[0].GetString(), b[1].GetInt32(), b[2].GetInt32())),
                    line.Bar.Select(b => (b.Group, b.Width, b.Level)));
            }
        }
    }

    [Fact]
    public void The_register_counts_its_decks()
    {
        var register = OfficeDecks.Register(Offices(), Today);

        Assert.Equal(Cases.GetProperty("summary").GetProperty("count").GetInt32(), register.Count);
    }

    [Fact]
    public void A_deck_groups_its_cards_by_release_and_folds_the_shipped_ones_in_done()
    {
        var expected = Cases.GetProperty("board");
        var board = Board();

        var columns = expected.GetProperty("columns").EnumerateArray().ToList();
        Assert.Equal(columns.Count, board.Columns.Count);
        foreach (var (want, column) in columns.Zip(board.Columns))
        {
            Assert.Equal(want.GetProperty("when").GetString(), column.When.ToString());
            Assert.Equal(
                want.GetProperty("groups").EnumerateArray().Select(g => Maybe(g[0]) + ":" + string.Join(",", Numbers(g[1]))),
                column.Groups.Select(g => g.Release?.Number + ":" + string.Join(",", g.Cards.Select(c => c.Card.Number))));
            Assert.Equal(
                want.GetProperty("shipped").EnumerateArray().Select(s => (s[0].GetInt32(), s[1].GetInt32())),
                column.Shipped.Select(s => (s.Release.Number, s.Cards)));
            Assert.Equal(want.GetProperty("count").GetInt32(), column.Count);
            Assert.Equal(want.GetProperty("total").GetInt32(), column.Total);
        }

        Assert.Equal(expected.GetProperty("total").GetInt32(), board.Total);
        Assert.Equal(Numbers(expected.GetProperty("releases")), board.Releases.Select(r => (int?)r.Number));
        Assert.Equal(Numbers(expected.GetProperty("shippedReleases")), board.Shipped.Select(r => (int?)r.Number));
        foreach (var sign in expected.GetProperty("signs").EnumerateObject())
        {
            Assert.Equal(Enum.Parse<StateSign>(sign.Value.GetString()!), board.Find(int.Parse(sign.Name, CultureInfo.InvariantCulture))!.Sign);
        }

        foreach (var meta in expected.GetProperty("meta").EnumerateObject())
        {
            Assert.Equal(meta.Value.GetString(), board.Find(int.Parse(meta.Name, CultureInfo.InvariantCulture))!.Meta);
        }

        var groups = board.Columns.SelectMany(c => c.Groups).ToList();
        foreach (var meta in expected.GetProperty("groupMeta").EnumerateObject())
        {
            var group = groups.First(g => (g.Release?.Number.ToString(CultureInfo.InvariantCulture) ?? "null") == meta.Name);
            Assert.Equal(meta.Value.GetString(), group.Meta);
        }
    }

    [Fact]
    public void A_dragged_card_lands_above_the_next_card_of_its_own_group()
    {
        var board = Board();
        foreach (var row in Cases.GetProperty("before").EnumerateArray())
        {
            var moved = board.Find(row[0].GetInt32())!;
            var before = OfficeBoard.Before(board.Columns[row[1].GetInt32()], moved, Maybe(row[2]));
            Assert.True(Maybe(row[3]) == before, row.GetRawText());
        }

        foreach (var row in Cases.GetProperty("next").EnumerateArray())
        {
            var next = board.Columns[row[0].GetInt32()].NextInGroup(board.Find(row[1].GetInt32())!);
            Assert.True(Maybe(row[2]) == next, row.GetRawText());
        }
    }

    [Fact]
    public void A_selection_keeps_the_cards_and_decks_of_the_cases_bright()
    {
        var board = Board();
        var cards = board.Columns.SelectMany(c => c.Cards).ToList();
        foreach (var row in Cases.GetProperty("lit").EnumerateArray())
        {
            var pick = Pick(row.GetProperty("pick"));
            Assert.True(Numbers(row.GetProperty("cards")).SequenceEqual(cards.Where(c => DeckSelection.Lit(pick, c)).Select(c => (int?)c.Card.Number)), row.GetRawText());
        }

        var register = OfficeDecks.Register(Offices(), Today);
        foreach (var row in Cases.GetProperty("litDecks").EnumerateArray())
        {
            var pick = row.GetProperty("pick").GetString()?.Split(':') is [var environment, var code] ? new DeckId(environment, code) : null;
            var lit = register.Decks.Where(d => DeckSelection.Lit(pick, d)).Select(d => d.Deck.Code).ToList();
            Assert.True(row.GetProperty("decks").EnumerateArray().Select(d => d.GetString()).SequenceEqual(lit), row.GetRawText());
            Assert.True(pick is null || register.Find(pick)?.Deck.Code == lit.FirstOrDefault(), row.GetRawText());
        }

        foreach (var row in Cases.GetProperty("on").EnumerateArray())
        {
            Assert.True(row[1].GetBoolean() == DeckSelection.On(Pick(row[0]), board), row.GetRawText());
        }

        var head = board.Columns[0].Groups[0];
        Assert.True(DeckSelection.Selected(DeckPick.OfRelease(10), head));
        Assert.False(DeckSelection.Selected(DeckPick.OfCard(10), head));
    }

    [Fact]
    public void Esc_clears_the_selection_first_and_then_goes_back_to_the_register()
    {
        foreach (var row in Cases.GetProperty("escape").EnumerateArray())
        {
            Assert.Equal(row[2].GetString(), DeckSelection.Escape(row[0].GetBoolean(), row[1].GetBoolean()).ToString());
        }
    }

    [Fact]
    public void The_keys_lines_say_what_the_keys_do_here()
    {
        var keys = Cases.GetProperty("keys");

        Assert.Equal(Keys(keys, "register"), DeckSelection.RegisterKeys(false).Select(k => k.Key));
        Assert.Equal(Keys(keys, "registerSelected"), DeckSelection.RegisterKeys(true).Select(k => k.Key));
        Assert.Equal(Keys(keys, "deck"), DeckSelection.DeckKeys(false).Select(k => k.Key));
        Assert.Equal(Keys(keys, "deckSelected"), DeckSelection.DeckKeys(true).Select(k => k.Key));
        Assert.Equal(Strings.KeysPick, DeckSelection.RegisterKeys(false)[0].Verb);
        Assert.Equal(Strings.DecksKeyOpenDeck, DeckSelection.RegisterKeys(true)[1].Verb);
        Assert.Equal(Strings.PlanKeyScale, DeckSelection.DeckKeys(false)[1].Verb);
        Assert.Equal(Strings.PlanKeyClear, DeckSelection.DeckKeys(true)[5].Verb);
        Assert.Equal(Strings.KeysNewRelease, DeckSelection.DeckKeys(false)[3].Verb);
        Assert.Equal(Strings.KeysNewGoal, DeckSelection.DeckKeys(false, area: true)[3].Verb);
    }

    [Fact]
    public void A_panel_shows_the_first_sentence_of_a_description()
    {
        foreach (var row in Cases.GetProperty("lead").EnumerateArray())
        {
            Assert.Equal(row[1].GetString(), OfficeDecks.Lead(row[0].GetString()!));
        }
    }

    [Fact]
    public void A_second_click_on_the_same_thing_clears_the_selection()
    {
        Assert.Null(DeckSelection.Toggle(DeckPick.OfCard(1), DeckPick.OfCard(1)));
        Assert.Equal(DeckPick.OfRelease(1), DeckSelection.Toggle(DeckPick.OfCard(1), DeckPick.OfRelease(1)));
        Assert.Null(DeckSelection.Toggle("AIKO", "AIKO"));
        Assert.Equal("FA", DeckSelection.Toggle("AIKO", "FA"));
    }

    [Fact]
    public void A_deck_of_another_office_has_no_board() =>
        Assert.Null(OfficeBoard.Board(Offices()[0].Office, "GPA", Today));

    [Fact]
    public void A_deck_by_months_lays_its_releases_along_the_row_of_a_release()
    {
        var want = Cases.GetProperty("months");
        var board = DeckMonths.Board(Offices()[0].Office, want.GetProperty("deck").GetString()!, Today);
        var columns = want.GetProperty("columns").EnumerateArray().ToList();

        Assert.Equal(columns.Count, board.Count);
        foreach (var (rows, column) in columns.Zip(board))
        {
            Assert.Equal(
                rows.EnumerateArray().Select(r => (r[0].GetInt32(), r[1].GetInt32(), r[2].GetInt32(), r[3].GetInt32(), r[4].GetInt32())),
                column.Rows.Select(r => (r.Release.Number, r.Ticked, r.Criteria, r.CardsDone, r.Cards)));
        }

        Assert.Equal(
            want.GetProperty("bars").EnumerateArray().Select(n => n.GetInt32()),
            board.SelectMany(column => column.Rows).Where(row => row.Bar.Count > 0).Select(row => row.Release.Number));
    }

    /// ↑↓ on a deck by months go through its releases in reading order, the shipped ones last (D-595).
    [Fact]
    public void Arrows_on_a_deck_by_months_step_through_its_releases()
    {
        var board = DeckMonths.Board(Offices()[0].Office, "AIKO", Today);

        Assert.Equal(DeckPick.OfRelease(12), BoardStep.Months(board, null, 1));
        Assert.Equal(DeckPick.OfRelease(11), BoardStep.Months(board, DeckPick.OfRelease(10), 1));
        Assert.Equal(DeckPick.OfRelease(13), BoardStep.Months(board, null, -1));
        Assert.Equal(DeckPick.OfRelease(13), BoardStep.Months(board, DeckPick.OfRelease(13), 1));
    }

    [Fact]
    public void The_column_of_decks_weighs_each_deck_on_its_screen()
    {
        var want = Cases.GetProperty("weights");
        var plan = DeckWeights.OfPlan(OfficePlan.Board(Offices(), PlanScale.Day, Today));
        Assert.Equal(Weights(want.GetProperty("plan")), plan.OrderBy(p => p.Key.ToString()).ToList());
        Assert.Equal(DeckWeights.Empty, DeckWeights.Of(plan, new DeckId("Aiko", "SL")));

        foreach (var row in want.GetProperty("spend").EnumerateArray())
        {
            var spend = row.GetProperty("spend").EnumerateObject().ToDictionary(p => Deck(p.Name), p => p.Value.GetDouble());
            Assert.Equal(Weights(row.GetProperty("shares")), DeckWeights.OfSpend(spend).OrderBy(p => p.Key.ToString()).ToList());
        }
    }

    private static DeckId Deck(string name) => name.Split(':') is [var environment, var code] ? new DeckId(environment, code) : throw new FormatException(name);

    private static List<KeyValuePair<DeckId, string>> Weights(JsonElement weights) =>
        [.. weights.EnumerateObject().Select(p => KeyValuePair.Create(Deck(p.Name), p.Value.GetString()!)).OrderBy(p => p.Key.ToString())];

    private static int? Maybe(JsonElement element) => element.ValueKind == JsonValueKind.Null ? null : element.GetInt32();

    private static List<int?> Numbers(JsonElement list) => [.. list.EnumerateArray().Select(Maybe)];

    private static List<string> Keys(JsonElement keys, string name) => [.. keys.GetProperty(name).EnumerateArray().Select(k => k.GetString()!)];

    private static DeckPick? Pick(JsonElement element) => element.ValueKind == JsonValueKind.Null ? null : element.GetString()!.Split(':') switch
    {
        ["card", var n] => DeckPick.OfCard(int.Parse(n, CultureInfo.InvariantCulture)),
        ["release", var n] => DeckPick.OfRelease(int.Parse(n, CultureInfo.InvariantCulture)),
        _ => throw new FormatException(element.GetRawText()),
    };
}
