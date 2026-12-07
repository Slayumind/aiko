using System.Globalization;
using System.Text.Json;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.Core.Tests.Office;

/// The Plan by the rows of spec/cases/office-plan: the boards of both scales, the selection, the
/// change of scale and the moves of a drag. OfficePlanCaseTests on the Mac reads the same file.
public class OfficePlanCaseTests
{
    private static JsonElement Cases => SpecCases.Json("office-plan");

    private static DateOnly Today => DateOnly.ParseExact(Cases.GetProperty("today").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static IReadOnlyList<PlanOffice> Offices() =>
        [.. Cases.GetProperty("offices").EnumerateArray().Select(o => new PlanOffice(o.GetProperty("environment").GetString()!, OfficeRuleCaseTests.ReadOffice(o.GetProperty("office"))))];

    private static PlanBoard Board(PlanScale scale) => OfficePlan.Board(Offices(), scale, Today);

    [Theory]
    [InlineData(PlanScale.Day, "day")]
    [InlineData(PlanScale.Month, "month")]
    public void A_board_has_the_decks_columns_and_bars_of_the_cases(PlanScale scale, string key)
    {
        var expected = Cases.GetProperty(key);
        var board = Board(scale);

        Assert.Equal(Strings(expected.GetProperty("decks")), board.Decks);
        var columns = expected.GetProperty("columns").EnumerateArray().ToList();
        Assert.Equal(columns.Count, board.Columns.Count);
        foreach (var (want, column) in columns.Zip(board.Columns))
        {
            Assert.Equal(Strings(want.GetProperty("rows")), column.Rows.Select(Name));
            Assert.Equal(want.GetProperty("count").GetInt32(), column.Count);
            Assert.Equal(want.GetProperty("done").GetInt32(), column.Done);
            Assert.Equal(want.GetProperty("norm").ValueKind == JsonValueKind.Null ? null : want.GetProperty("norm").GetInt32(), column.Norm);
            Assert.Equal(want.GetProperty("over").GetBoolean(), column.Over);
            Assert.Equal(
                want.GetProperty("bar").EnumerateArray().Select(b => (b[0].GetString(), b[1].GetInt32(), b[2].GetInt32())),
                column.Bar.Select(b => (b.Group, b.Width, b.Level)));
        }
    }

    [Fact]
    public void The_day_counts_today_against_the_norm_of_both_environments()
    {
        var expected = Cases.GetProperty("day");
        var board = Board(PlanScale.Day);

        Assert.Equal(expected.GetProperty("norm").GetInt32(), board.Norm);
        Assert.Equal(expected.GetProperty("taken").GetInt32(), board.Taken);
        Assert.Equal(expected.GetProperty("done").GetInt32(), board.Done);
        Assert.Equal(expected.GetProperty("free").GetInt32(), board.Free);
        Assert.Equal(
            expected.GetProperty("loads").EnumerateArray().Select(l => (l[0].GetString()!, l[1].GetInt32(), l[2].GetInt32())),
            board.Loads.Select(l => (l.Environment, l.Taken, l.Norm)));
        Assert.Equal(
            expected.GetProperty("deckLines").EnumerateArray().Select(l => (l[0].GetString()!, l[1].GetInt32(), l[2].GetInt32())),
            board.DeckLines.Select(l => (l.Deck, l.First, l.All)));
        foreach (var sign in expected.GetProperty("signs").EnumerateObject())
        {
            Assert.Equal(Enum.Parse<StateSign>(sign.Value.GetString()!), board.Rows.Single(r => Name(r) == sign.Name).Sign);
        }

        Assert.Equal(Strings(expected.GetProperty("must")), board.Rows.Where(r => r.Must).Select(Name));
    }

    [Fact]
    public void The_month_counts_releases_goals_and_criteria_of_this_month()
    {
        var expected = Cases.GetProperty("month");
        var board = Board(PlanScale.Month);

        Assert.Equal(expected.GetProperty("releases").GetInt32(), board.Releases);
        Assert.Equal(expected.GetProperty("goals").GetInt32(), board.Goals);
        Assert.Equal(expected.GetProperty("ticked").GetInt32(), board.Ticked);
        Assert.Equal(expected.GetProperty("criteria").GetInt32(), board.Criteria);
        Assert.Equal(Strings(expected.GetProperty("goalRows")), board.Rows.Where(r => r.Goal).Select(Name));
        Assert.All(board.Rows, row => Assert.Null(row.Sign));
    }

    [Fact]
    public void A_selection_keeps_the_rows_of_the_cases_bright()
    {
        foreach (var row in Cases.GetProperty("lit").EnumerateArray())
        {
            var scale = Enum.Parse<PlanScale>(row.GetProperty("scale").GetString()!);
            var pick = Pick(row.GetProperty("pick"));
            var lit = Board(scale).Rows.Where(r => PlanSelection.Lit(pick, r, scale)).Select(Name);
            Assert.True(Strings(row.GetProperty("rows")).SequenceEqual(lit), row.GetRawText());
        }
    }

    [Fact]
    public void A_division_is_bright_when_a_row_it_stands_for_is_lit()
    {
        var board = Board(PlanScale.Day);
        var today = board.Columns[0];
        var pick = PlanPick.OfDeck("GPA");

        Assert.Equal([false, false, true, false, true], today.Bar.Select(block => PlanSelection.Lit(pick, today, block, PlanScale.Day)));
    }

    [Fact]
    public void The_month_scale_selects_the_release_of_a_card()
    {
        var day = Board(PlanScale.Day);
        foreach (var row in Cases.GetProperty("rescale").EnumerateArray())
        {
            Assert.True(Pick(row[1]) == PlanSelection.Rescale(Pick(row[0]), day), row.GetRawText());
        }
    }

    [Fact]
    public void A_dropped_row_lands_above_the_next_row_of_its_environment()
    {
        var day = Board(PlanScale.Day);
        foreach (var row in Cases.GetProperty("before").EnumerateArray())
        {
            var column = day.Columns[row.GetProperty("column").GetInt32()];
            var letGo = row.GetProperty("letGo").ValueKind == JsonValueKind.Null ? null : Key(row.GetProperty("letGo").GetString()!);
            var before = OfficePlan.Before(column, Key(row.GetProperty("moved").GetString()!), letGo);
            var expected = row.GetProperty("before");
            Assert.True((expected.ValueKind == JsonValueKind.Null ? null : expected.GetInt32()) == before, row.GetRawText());
        }
    }

    [Fact]
    public void A_drag_changes_the_day_of_a_card_or_the_month_of_a_release()
    {
        var offices = Offices();
        foreach (var row in Cases.GetProperty("moves").EnumerateArray())
        {
            var office = offices.Single(o => o.Environment == row.GetProperty("environment").GetString()).Office;
            var number = row.GetProperty("number").GetInt32();
            var scale = Enum.Parse<PlanScale>(row.GetProperty("scale").GetString()!);
            var result = OfficePlan.Move(office, scale, number, row.GetProperty("column").GetInt32(), Today);

            Assert.Null(result.Refusal);
            if (scale == PlanScale.Day)
            {
                Assert.Equal(row.GetProperty("focus").GetString(), result.Office.FindCard(number)!.Focus?.List.ToString());
            }
            else
            {
                Assert.Equal(row.GetProperty("month").GetString(), result.Office.FindRelease(number)!.Month);
            }
        }
    }

    [Fact]
    public void A_second_click_on_the_same_thing_clears_the_selection()
    {
        var deck = PlanPick.OfDeck("SL");

        Assert.Null(PlanSelection.Toggle(deck, PlanPick.OfDeck("SL")));
        Assert.Equal(PlanPick.OfColumn(1), PlanSelection.Toggle(deck, PlanPick.OfColumn(1)));
        Assert.Equal(deck, PlanSelection.Toggle(null, deck));
    }

    [Fact]
    public void Enter_opens_only_a_card_or_a_release()
    {
        var card = new PlanKey("Aiko", 1);

        Assert.Equal(card, PlanSelection.Openable(PlanPick.OfCard(card)));
        Assert.Equal(card, PlanSelection.Openable(PlanPick.OfRelease(card)));
        Assert.Null(PlanSelection.Openable(PlanPick.OfDeck("SL")));
        Assert.Null(PlanSelection.Openable(null));
        Assert.Equal(["Tab", "Enter", "Esc", "/"], PlanSelection.Keys(PlanScale.Day).Select(pair => pair.Key));
        Assert.Equal(["Tab", "Enter", "N", "Esc", "/"], PlanSelection.Keys(PlanScale.Month).Select(pair => pair.Key));
        Assert.Equal(Aiko.Core.Strings.KeysNewRelease, PlanSelection.Keys(PlanScale.Month)[2].Verb);
        Assert.Equal(Aiko.Core.Strings.KeysNewGoal, PlanSelection.Keys(PlanScale.Month, goal: true)[2].Verb);
    }

    [Fact]
    public void A_new_release_goes_to_the_selected_deck()
    {
        var month = Board(PlanScale.Month);
        foreach (var row in Cases.GetProperty("newIn").EnumerateArray())
        {
            Assert.True(row[1].GetString() == PlanSelection.DeckOf(Pick(row[0]), month), row.GetRawText());
        }
    }

    private static string Name(PlanRow row) => row.Key.Environment + ":" + row.Key.Number.ToString(CultureInfo.InvariantCulture);

    private static PlanKey Key(string name) => name.Split(':') is [var environment, var number]
        ? new PlanKey(environment, int.Parse(number, CultureInfo.InvariantCulture))
        : throw new FormatException(name);

    private static PlanPick? Pick(JsonElement element) => element.ValueKind == JsonValueKind.Null ? null : element.GetString()!.Split(':', 2) switch
    {
        ["card", var key] => PlanPick.OfCard(Key(key)),
        ["release", var key] => PlanPick.OfRelease(Key(key)),
        ["deck", var deck] => PlanPick.OfDeck(deck),
        ["column", var column] => PlanPick.OfColumn(int.Parse(column, CultureInfo.InvariantCulture)),
        _ => throw new FormatException(element.GetRawText()),
    };

    private static List<string> Strings(JsonElement list) => [.. list.EnumerateArray().Select(item => item.GetString()!)];
}
