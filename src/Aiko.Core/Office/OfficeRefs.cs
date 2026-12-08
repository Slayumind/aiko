using System.Text.RegularExpressions;

namespace Aiko.Core.Office;

/// A card reference as a person or an agent types it: "AIKO-571", "#571" or "571". The deck part
/// is a check: numbers are unique in the Office of an environment, so the number finds the card.
public sealed record CardRef(string? Deck, int Number);

/// Card references and the deck of a folder.
public static partial class OfficeRefs
{
    public static CardRef? Parse(string? text)
    {
        if (text is null || Pattern().Match(text.Trim()) is not { Success: true } match
            || !int.TryParse(match.Groups["number"].Value, out var number) || number <= 0)
        {
            return null;
        }

        var deck = match.Groups["deck"].Success ? match.Groups["deck"].Value.ToUpperInvariant() : null;
        return new CardRef(deck, number);
    }

    /// The card a reference names. A deck part that is not the card's deck finds nothing: the
    /// agent may mean another card.
    public static OfficeCard? Find(OfficeData office, string? text) =>
        Parse(text) is { } reference && office.FindCard(reference.Number) is { } card
        && (reference.Deck is null || string.Equals(reference.Deck, card.Deck, StringComparison.OrdinalIgnoreCase))
            ? card
            : null;

    /// "AIKO-571", or "#571" for a card in the inbox.
    public static string Of(OfficeCard card) => card.Deck is { } deck ? $"{deck}-{card.Number}" : $"#{card.Number}";

    /// The folder a session of a deck starts in: the first folder of the deck, or the Office folder
    /// when the deck has none or is not known (D-481). Rows: spec/cases/deck-folder.
    public static string SessionFolder(OfficeData office, string? deck, string officeFolder) =>
        office.FindDeck(deck)?.Folders.FirstOrDefault(f => !string.IsNullOrWhiteSpace(f)) ?? officeFolder;

    /// The deck whose folder holds this one: the folder itself or a folder inside it. The deepest
    /// match wins, so a project inside another project finds its own deck.
    public static OfficeDeck? DeckOfFolder(OfficeData office, string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            return null;
        }

        var path = Normal(folder);
        return office.Decks
            .SelectMany(deck => deck.Folders.Select(f => (Deck: deck, Folder: Normal(f))))
            .Where(p => p.Folder.Length > 0 && (path.Equals(p.Folder, StringComparison.OrdinalIgnoreCase)
                || path.StartsWith(p.Folder + "/", StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(p => p.Folder.Length)
            .Select(p => p.Deck)
            .FirstOrDefault();
    }

    /// A folder written one way for comparing: forward slashes, no slash at the end.
    internal static string Normal(string folder) => folder.Trim().Replace('\\', '/').TrimEnd('/');

    [GeneratedRegex(@"^(?:(?<deck>[A-Za-z][A-Za-z0-9]{1,5})-|#)?(?<number>\d{1,9})$")]
    private static partial Regex Pattern();
}
