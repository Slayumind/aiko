namespace Aiko.Core.Office;

/// ↑ and ↓ on the Plan, a deck and the dashboard (D-585): they select the neighbour row, in the
/// order a person reads the board — a column from the top down, then the next column. With nothing
/// of the kind selected ↓ takes the first row and ↑ the last; at the ends of the board the selection
/// stays. Cases: spec/cases/board-step.
public static class BoardStep
{
    /// The row next to the current one in the order, step −1 or +1. Null only for an empty order.
    public static T? Neighbor<T>(IReadOnlyList<T> order, T? current, int step)
        where T : class
    {
        if (order.Count == 0 || step == 0)
        {
            return order.Count == 0 ? null : current;
        }

        var at = current is null ? -1 : IndexOf(order, current);
        if (at < 0)
        {
            return step > 0 ? order[0] : order[^1];
        }

        return order[Math.Clamp(at + step, 0, order.Count - 1)];
    }

    /// The Plan: the rows of the columns it shows. A card in the day scale, a release in the month
    /// scale. A column or a deck selected counts as no row.
    public static PlanPick? Plan(PlanBoard board, PlanPick? pick, int step, Func<PlanColumn, bool> shown)
    {
        var rows = board.Columns.Where(shown).SelectMany(column => column.Rows).ToList();
        var current = PlanSelection.Work(pick) is { } key ? rows.FirstOrDefault(row => row.Key == key) : null;
        return Neighbor(rows, current, step) is { } row ? PlanSelection.OfRow(row, board.Scale) : pick;
    }

    /// A deck: its cards. A selected release leads into its first card, ↓ or ↑ alike.
    public static DeckPick? Deck(DeckBoard board, DeckPick? pick, int step)
    {
        var cards = board.Columns.SelectMany(column => column.Cards).ToList();
        if (pick is { Kind: DeckPickKind.Release } release && cards.FirstOrDefault(card => card.Group == release.Number) is { } first)
        {
            return DeckPick.OfCard(first.Card.Number);
        }

        var current = pick is { Kind: DeckPickKind.Card } chosen ? cards.FirstOrDefault(card => card.Card.Number == chosen.Number) : null;
        return Neighbor(cards, current, step) is { } next ? DeckPick.OfCard(next.Card.Number) : pick;
    }

    /// A deck by months (D-595): its releases, a column from the top down, then the next column.
    public static DeckPick? Months(IReadOnlyList<DeckMonthColumn> columns, DeckPick? pick, int step)
    {
        var rows = columns.SelectMany(column => column.Rows).ToList();
        var current = pick is { Kind: DeckPickKind.Release } chosen ? rows.FirstOrDefault(row => row.Release.Number == chosen.Number) : null;
        return Neighbor(rows, current, step) is { } next ? DeckPick.OfRelease(next.Release.Number) : pick;
    }

    /// The dashboard: its cards and releases, day by day.
    public static DashPick? Dash(DashBoard board, DashPick? pick, int step)
    {
        var items = board.Items;
        var current = pick is { Kind: DashPickKind.Item, Item: { } key } ? items.FirstOrDefault(item => item.Key == key) : null;
        return Neighbor(items, current, step) is { } next ? DashPick.OfItem(next.Key) : pick;
    }

    private static int IndexOf<T>(IReadOnlyList<T> order, T current)
        where T : class
    {
        for (var i = 0; i < order.Count; i++)
        {
            if (ReferenceEquals(order[i], current) || Equals(order[i], current))
            {
                return i;
            }
        }

        return -1;
    }
}
