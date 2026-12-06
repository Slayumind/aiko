using System.Globalization;
using System.Text;

namespace Aiko.Core.Office;

/// One row of the register of decks (D-475): the deck, its nearest release or goal and the counts
/// the owner reads at a glance.
public sealed record DeckRow(
    OfficeDeck Deck,
    OfficeRelease? Next,
    int CriteriaDone,
    int CriteriaAll,
    int Todo,
    int Today,
    int Blockers);

/// The register of decks and what a new deck may look like: its icon, its colour and its code.
public static class OfficeDecks
{
    /// The 52 icons a deck may have, the keys of assets/icons/DECK-KEYS.txt.
    public static readonly IReadOnlyList<string> Icons =
    [
        "add-block", "add-comment", "aiko", "audit-alt", "book-bookmark", "briefcase-blank", "center", "chart-tree",
        "chess-rook-alt", "comment", "comment-block", "copy", "design", "dice-alt", "file", "file-add",
        "file-material", "file-pdf", "file-upload", "fire-flame", "flag", "folder-open", "galaxy-alt", "gallery",
        "gamepad", "hand", "hand-close", "heart", "hexagon", "home-heart", "house-medical", "image",
        "key", "location-crosshairs", "modules", "move-material", "multiple", "paint-roller", "pencil", "pharmacy",
        "play", "plus", "print", "screen", "search", "star", "swatchbook", "table",
        "trash", "trophy", "ufo", "users",
    ];

    /// The 13 deck colours (D-476). The colours of statuses are not among them on purpose.
    public static readonly IReadOnlyList<string> Colors =
    [
        "coral", "olive", "lime", "teal", "cyan", "sky", "steel", "indigo", "orchid", "lavender", "rose", "muted", "foreground",
    ];

    /// One row per deck, in the order of the decks. The nearest release or goal is the first one of
    /// the deck's roadmap; "today" counts the cards of the deck taken for today, done ones included,
    /// as the mockup does; blockers are the open blocker cards of the deck.
    public static IReadOnlyList<DeckRow> Register(OfficeData office, DateOnly today)
    {
        var inToday = OfficeDay.List(office, FocusList.Today);
        return office.Decks.Select(deck =>
        {
            var next = OfficeReleases.Roadmap(office, deck.Code, today).FirstOrDefault();
            return new DeckRow(
                deck,
                next,
                next?.Criteria.Count(c => c.Done) ?? 0,
                next?.Criteria.Count ?? 0,
                OfficeCards.Column(office, deck.Code, CardStatus.Todo).Count,
                inToday.Count(c => c.Deck == deck.Code),
                office.Cards.Count(c => c.Deck == deck.Code && c.Type == CardType.Blocker && c.Status != CardStatus.Done));
        }).ToList();
    }

    /// A free code for a new deck, made from its name: the first letters of its words ("Code
    /// Crawler" is CC), or the first four letters of a name of one word ("Aiko" is AIKO). Russian
    /// letters are written in Latin ones. A taken code gets a digit: CC2. A code is taken in this
    /// Office and in the Offices of the other environments (elsewhere): one code means one deck in
    /// the whole Office (D-529). Null when the name gives fewer than two letters or every digit is
    /// taken.
    public static string? CodeFor(OfficeData office, string name, IReadOnlyCollection<string>? elsewhere = null)
    {
        var words = Latin(name)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => w.TrimStart('0', '1', '2', '3', '4', '5', '6', '7', '8', '9'))
            .Where(w => w.Length > 0)
            .ToList();
        var code = words.Count switch
        {
            0 => "",
            1 => words[0].Length > MaxLetters ? words[0][..MaxLetters] : words[0],
            _ => string.Concat(words.Take(MaxCode).Select(w => w[0])),
        };
        if (code.Length < 2)
        {
            return null;
        }

        bool Free(string candidate) => office.FindDeck(candidate) is null && elsewhere?.Contains(candidate) != true;
        if (Free(code))
        {
            return code;
        }

        var stem = code.Length < MaxCode ? code : code[..(MaxCode - 1)];
        return Enumerable.Range(2, 8)
            .Select(n => stem + n.ToString(CultureInfo.InvariantCulture))
            .FirstOrDefault(Free);
    }

    private const int MaxCode = 6;

    private const int MaxLetters = 4;

    /// The name in capital Latin letters and digits, words split by spaces.
    private static string Latin(string name)
    {
        var text = new StringBuilder();
        foreach (var whole in name.ToLowerInvariant())
        {
            if (Russian.TryGetValue(whole, out var latin))
            {
                text.Append(latin);
                continue;
            }

            // "é" is "e" with a mark: the letter stays, the mark goes.
            foreach (var letter in whole.ToString().Normalize(NormalizationForm.FormD))
            {
                if (letter is >= 'a' and <= 'z' or >= '0' and <= '9')
                {
                    text.Append(letter);
                }
                else if (CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)
                {
                    text.Append(' ');
                }
            }
        }

        return text.ToString().ToUpperInvariant();
    }

    private static readonly Dictionary<char, string> Russian = new()
    {
        ['а'] = "a",
        ['б'] = "b",
        ['в'] = "v",
        ['г'] = "g",
        ['д'] = "d",
        ['е'] = "e",
        ['ё'] = "e",
        ['ж'] = "zh",
        ['з'] = "z",
        ['и'] = "i",
        ['й'] = "y",
        ['к'] = "k",
        ['л'] = "l",
        ['м'] = "m",
        ['н'] = "n",
        ['о'] = "o",
        ['п'] = "p",
        ['р'] = "r",
        ['с'] = "s",
        ['т'] = "t",
        ['у'] = "u",
        ['ф'] = "f",
        ['х'] = "kh",
        ['ц'] = "ts",
        ['ч'] = "ch",
        ['ш'] = "sh",
        ['щ'] = "shch",
        ['ъ'] = "",
        ['ы'] = "y",
        ['ь'] = "",
        ['э'] = "e",
        ['ю'] = "yu",
        ['я'] = "ya",
    };
}
