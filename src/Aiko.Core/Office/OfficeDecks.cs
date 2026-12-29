using System.Globalization;
using System.Text;
using Aiko.Core.Series;

namespace Aiko.Core.Office;

/// A deck by its environment and its code. A code is one deck in the whole Office (D-529), but two
/// Offices made apart may still both have it: the environment tells them apart.
public sealed record DeckId(string Environment, string Code);

/// One deck in the register of decks (D-554): the cards by status, the releases or goals that are
/// not shipped in roadmap order, how many are shipped, and Now, the release or goal of this month:
/// the first of this month's column of the roadmap, a promise from a month that is over included.
/// Counts are the cards of the deck in each horizon of the row (D-588), in the order of
/// OfficeBoard.Row; Today holds the cards done today.
public sealed record DeckLine(string Environment, OfficeDeck Deck, IReadOnlyList<int> Counts, IReadOnlyList<OfficeRelease> Releases, int Shipped, OfficeRelease? Now)
{
    public int Count(Horizon when) => Counts[Array.IndexOf(OfficeBoard.Row, when)];

    public int Total => Counts.Sum();

    public bool Area => Deck.Kind == DeckKind.Area;

    public DeckId Id => new(Environment, Deck.Code);

    public int Ticked => Now?.Criteria.Count(c => c.Done) ?? 0;

    public int Criteria => Now?.Criteria.Count ?? 0;

    /// The bar of Now: one division per criterion in the colour of the deck, a ticked one at full
    /// brightness (D-551). Empty without Now.
    public IReadOnlyList<BarBlock> Bar => Now is null ? [] : StepBars.Layout([.. Now.Criteria.Select(c => new BarItem(Deck.Code, c.Done ? 1 : 0))]);
}

/// The decks of one environment, in the order of its Office.
public sealed record DeckEnvironment(string Environment, IReadOnlyList<DeckLine> Decks);

/// The register of the decks of all environments.
public sealed record DecksRegister(IReadOnlyList<DeckEnvironment> Environments)
{
    public IReadOnlyList<DeckLine> Decks => [.. Environments.SelectMany(environment => environment.Decks)];

    public int Count => Environments.Sum(environment => environment.Decks.Count);

    public DeckLine? Find(DeckId? id) => id is null ? null : Decks.FirstOrDefault(deck => deck.Id == id);
}

/// The register of decks and what a new deck may look like: its icon, its colour and its code.
public static partial class OfficeDecks
{
    /// Whether no environment has a deck yet: the first run, before the first deck (D-602). The
    /// Office then says how to make one, on the column, the Plan, the dashboard and the keys line.
    public static bool NoneIn(IEnumerable<OfficeData> offices) => offices.All(office => office.Decks.Count == 0);

    /// The pair «N новая колода» of an Office with no deck yet (D-602).
    public static Series.KeyPair NewDeckPair => Series.InputMap.Pair(Series.InputAction.New, Strings.KeysNewDeck);

    /// A folder of a deck is a full path: C:\… or \\server\… on Windows, /… on the Mac.
    public static bool IsFolder(string folder) => FullPath().IsMatch(folder.Trim());

    /// The folders of a deck with this one first, where its sessions start (D-481); the same folder
    /// written another way is not kept twice. An empty folder takes them all away.
    public static IReadOnlyList<string> WithFolder(IReadOnlyList<string> folders, string folder) =>
        folder.Trim().Length == 0
            ? []
            : [folder.Trim(), .. folders.Where(f => !FolderPaths.Same(f, folder))];

    [System.Text.RegularExpressions.GeneratedRegex(@"^(?:[A-Za-z]:[\\/]|\\\\[^\\]|/)")]
    private static partial System.Text.RegularExpressions.Regex FullPath();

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

    /// The 13 deck colours (D-476, D-619). The green, the orange and the red of
    /// the statuses are not among them on purpose: green is an older name that looks as the lime.
    public static readonly IReadOnlyList<string> Colors =
    [
        "coral", "olive", "lime", "green", "teal", "cyan", "sky", "indigo", "violet", "orchid", "rose", "muted", "foreground",
    ];

    /// The colour the eye sees: green looks as the lime, for the green of the statuses says «done».
    public static string SeenColor(string color) => color == "green" ? "lime" : color;

    /// The colours to choose from: every look once.
    public static readonly IReadOnlyList<string> ChoiceColors = [.. Colors.Where(color => SeenColor(color) == color)];

    /// The colour of a deck as a file has it: two colours left the set (D-619), and a deck that
    /// still has one of them takes its nearest neighbour.
    public static string StoredColor(string color) => color switch
    {
        "steel" => "sky",
        "lavender" => "orchid",
        _ => color,
    };

    /// The register of decks (D-554): the decks of every environment in the order of its Office.
    /// Cases: spec/cases/office-decks.
    public static DecksRegister Register(IReadOnlyList<PlanOffice> offices, DateOnly today) =>
        new([.. offices.Select(source => new DeckEnvironment(source.Environment, [.. source.Office.Decks.Select(deck => Line(source, deck, today))]))]);

    private static DeckLine Line(PlanOffice source, OfficeDeck deck, DateOnly today)
    {
        var office = source.Office;
        return new DeckLine(
            source.Environment,
            deck,
            [.. OfficeBoard.Row.Select(when => OfficeBoard.Cards(office, deck.Code, when).Count)],
            OfficeReleases.Roadmap(office, deck.Code, today),
            office.Releases.Count(r => r.Deck == deck.Code && r.Shipped),
            OfficeReleases.Column(office, RoadmapColumn.ThisMonth, today, deck.Code).FirstOrDefault());
    }

    /// The first sentence of a deck's description, for the panels of the decks: a description goes
    /// on in markdown for the agent, the panel says only what the deck is. The first line up to the
    /// end of its first sentence, or the whole first line.
    public static string Lead(string description)
    {
        var line = description.Trim().Split('\n')[0].Trim();
        for (var at = 0; at < line.Length; at++)
        {
            if (line[at] is '.' or '!' or '?' && (at + 1 == line.Length || char.IsWhiteSpace(line[at + 1])))
            {
                return line[..(at + 1)];
            }
        }

        return line;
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
