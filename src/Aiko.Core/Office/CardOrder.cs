namespace Aiko.Core.Office;

/// The one order of cards in a row of the Office (D-575): by the place in the row (Today first),
/// then by the order the owner gave them, then by number. Five lists sorted it each on their own.
public static class CardOrder
{
    public static IOrderedEnumerable<OfficeCard> InRow(this IEnumerable<OfficeCard> cards) =>
        cards.OrderBy(c => c.When).ThenBy(c => c.Order).ThenBy(c => c.Number);

    /// The same order inside another one, such as the decks of a search.
    public static IOrderedEnumerable<OfficeCard> ThenInRow(this IOrderedEnumerable<OfficeCard> cards) =>
        cards.ThenBy(c => c.When).ThenBy(c => c.Order).ThenBy(c => c.Number);
}
