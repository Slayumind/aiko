using System.Text.Json;
using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// ↑ and ↓ select the neighbour row of the Plan, a deck and the dashboard (D-585), by the rows of
/// spec/cases/board-step, and across the columns of a real board.
public class BoardStepTests
{
    private static readonly DateOnly Today = new(2026, 12, 7);

    [Fact]
    public void A_step_takes_the_row_of_the_cases()
    {
        foreach (var row in SpecCases.Json("board-step").GetProperty("neighbor").EnumerateArray())
        {
            var order = row.GetProperty("order").EnumerateArray().Select(name => name.GetString()!).ToList();
            var current = row.GetProperty("current").GetString();
            var expect = row.GetProperty("expect").GetString();

            Assert.True(expect == BoardStep.Neighbor(order, current, row.GetProperty("step").GetInt32()), row.GetProperty("name").GetString());
        }
    }

    [Fact]
    public void On_the_plan_the_last_card_of_today_leads_to_tomorrow()
    {
        var board = OfficePlan.Board([new PlanOffice("Aiko", Office())], PlanScale.Day, Today);
        var today = PlanPick.OfCard(new PlanKey("Aiko", 2));

        Assert.Equal(PlanPick.OfCard(new PlanKey("Aiko", 1)), BoardStep.Plan(board, null, 1, _ => true));
        Assert.Equal(PlanPick.OfCard(new PlanKey("Aiko", 3)), BoardStep.Plan(board, today, 1, _ => true));
        Assert.Equal(PlanPick.OfCard(new PlanKey("Aiko", 3)), BoardStep.Plan(board, PlanPick.OfColumn(0), -1, _ => true));
    }

    [Fact]
    public void On_a_deck_a_selected_release_leads_into_its_first_card()
    {
        var board = OfficeBoard.Board(Office(), "AIKO", Today)!;

        Assert.Equal(DeckPick.OfCard(1), BoardStep.Deck(board, DeckPick.OfRelease(7), 1));
        Assert.Equal(DeckPick.OfCard(1), BoardStep.Deck(board, DeckPick.OfRelease(7), -1));
        Assert.Equal(DeckPick.OfCard(3), BoardStep.Deck(board, DeckPick.OfCard(3), 1));
    }

    private static OfficeData Office() => OfficeRuleCaseTests.ReadOffice(JsonDocument.Parse("""
        {
          "decks": [{ "code": "AIKO", "name": "Aiko" }],
          "cards": [
            { "number": 1, "deck": "AIKO", "status": "Todo", "position": 1, "release": 7, "focus": { "list": "Today", "order": 0 } },
            { "number": 2, "deck": "AIKO", "status": "Todo", "position": 2, "focus": { "list": "Today", "order": 1 } },
            { "number": 3, "deck": "AIKO", "status": "Done", "position": 3, "focus": { "list": "Tomorrow", "order": 0 } }
          ],
          "releases": [{ "number": 7, "deck": "AIKO", "name": "Nori", "criteria": [] }]
        }
        """).RootElement);
}
