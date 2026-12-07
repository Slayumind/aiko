using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.Core.Tests.Office;

/// A card with an open session carries the sign of that session on every board (D-578): the
/// deck, the Plan and the search take it from OfficeSessions.SignOf, a done card stays done.
public class OfficeSessionSignTests
{
    private static readonly DateOnly Today = new(2026, 12, 7);

    private static OfficeData Office() => OfficeRuleCaseTests.ReadOffice(System.Text.Json.JsonDocument.Parse("""
        {
          "decks": [{ "code": "AIKO", "name": "Aiko" }],
          "cards": [
            { "number": 1, "deck": "AIKO", "status": "Todo", "position": 1, "focus": { "list": "Today", "order": 0 } },
            { "number": 2, "deck": "AIKO", "status": "Done", "position": 2, "focus": { "list": "Today", "order": 1 } },
            { "number": 3, "deck": "AIKO", "status": "Todo", "position": 3, "focus": { "list": "Today", "order": 2 } }
          ],
          "releases": [],
          "sessions": [
            { "session": "live", "deck": "AIKO", "card": 1, "since": "2026-12-07T09:00:00+01:00" },
            { "session": "done", "deck": "AIKO", "card": 2, "since": "2026-12-07T09:00:00+01:00" },
            { "session": "closed", "deck": "AIKO", "card": 3, "since": "2026-12-07T09:00:00+01:00" }
          ]
        }
        """).RootElement);

    private static StateSign? Signs(string id) => id is "live" or "done" ? StateSign.YourTurn : null;

    [Fact]
    public void A_deck_shows_the_sign_of_an_open_session()
    {
        var board = OfficeBoard.Board(Office(), "AIKO", Today, Signs)!;

        Assert.Equal(StateSign.YourTurn, board.Find(1)!.Sign);
        Assert.Equal(StateSign.Done, board.Find(2)!.Sign);
        Assert.Equal(StateSign.Open, board.Find(3)!.Sign);
    }

    [Fact]
    public void The_plan_shows_the_sign_of_an_open_session_and_none_without_a_window()
    {
        var office = Office();
        var withWindow = OfficePlan.Board([new PlanOffice("Aiko", office) { Sessions = Signs }], PlanScale.Day, Today);
        var without = OfficePlan.Board([new PlanOffice("Aiko", office)], PlanScale.Day, Today);

        Assert.Equal(StateSign.YourTurn, withWindow.Find(new PlanKey("Aiko", 1))?.Sign);
        Assert.Equal(StateSign.Open, without.Find(new PlanKey("Aiko", 1))?.Sign);
    }
}
