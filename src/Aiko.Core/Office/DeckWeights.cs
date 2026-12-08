using System.Globalization;

namespace Aiko.Core.Office;

/// The lens of the Office the column of decks is a legend for (D-595).
public enum OfficeLens
{
    Plan,
    Dashboard,
    Spend,
    Deck,
}

/// The weight of each deck on the right of the column of decks (D-595): on the Plan the cards (or
/// releases) the Plan shows, on the dashboard the things done in its window, in Spend the share.
/// A deck without weight shows «·». A deck screen shows no weights. Rows: spec/cases/deck-weights.
public static class DeckWeights
{
    /// The mark of a deck that weighs nothing.
    public const string Empty = "·";

    public static IReadOnlyDictionary<DeckId, string> OfPlan(PlanBoard board) =>
        Counted(board.Rows.Select(row => new DeckId(row.Key.Environment, row.Deck)));

    public static IReadOnlyDictionary<DeckId, string> OfDashboard(DashBoard board) =>
        Counted(board.Items.Select(item => new DeckId(item.Key.Environment, item.Deck)));

    /// Shares of the spend: «50%», «<1%» for a share under one percent but not zero.
    public static IReadOnlyDictionary<DeckId, string> OfSpend(IReadOnlyDictionary<DeckId, double> spend)
    {
        var all = spend.Values.Sum();
        return all <= 0
            ? new Dictionary<DeckId, string>()
            : spend.Where(pair => pair.Value > 0).ToDictionary(
                pair => pair.Key,
                pair => pair.Value * 100 / all is var share && share >= 1
                    ? Math.Round(share, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture) + "%"
                    : "<1%");
    }

    /// The weight of one deck, «·» when it has none.
    public static string Of(IReadOnlyDictionary<DeckId, string> weights, DeckId deck) =>
        weights.TryGetValue(deck, out var weight) ? weight : Empty;

    private static Dictionary<DeckId, string> Counted(IEnumerable<DeckId> decks) =>
        decks.Where(deck => deck.Code.Length > 0)
            .GroupBy(deck => deck)
            .ToDictionary(group => group.Key, group => group.Count().ToString(CultureInfo.InvariantCulture));
}
