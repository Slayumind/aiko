using System.Text.RegularExpressions;
using Aiko.Core.Terminal;

namespace Aiko.Core.Office;

/// What a link in the words of a card opens.
public enum CardLinkKind
{
    Card,
    Decision,
    File,
}

/// A name in the words of a card that leads somewhere: the number of a card, the id of a decision or
/// the whole path of a file with its line. Title says what it is: the title of the card or the
/// decision, the path of the file.
public sealed record CardLink(CardLinkKind Kind, string Target, string Title, int? Line = null);

/// A piece of the words of a card: plain text, or a name that leads somewhere.
public sealed record TextPiece(string Text, CardLink? Link = null);

/// A folder of a deck and the paths of the files in it, with "/".
public sealed record FolderFiles(string Folder, IReadOnlyList<string> Files);

/// What the projects of a deck hold for the links of its cards: their decisions and their files.
public sealed class DeckSources
{
    private readonly Dictionary<string, Decision> _decisions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<string>> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _folders = [];
    private readonly Func<string, bool> _onDisk;

    public static readonly DeckSources None = new([], []);

    /// onDisk asks whether a file is there, for one that git ignores and the lists do not hold.
    public DeckSources(IEnumerable<Decision> decisions, IEnumerable<FolderFiles> folders, Func<string, bool>? onDisk = null)
    {
        _onDisk = onDisk ?? (_ => false);
        foreach (var decision in decisions)
        {
            _decisions.TryAdd(decision.Id, decision);
        }

        foreach (var (folder, files) in folders)
        {
            _folders.Add(FolderPaths.Normal(folder));
            foreach (var file in files)
            {
                var path = FolderPaths.Normal(folder) + "/" + file;
                var name = FileMention.Name(file);
                if (!_files.TryGetValue(name, out var same))
                {
                    _files[name] = same = [];
                }

                if (!same.Contains(path, StringComparer.OrdinalIgnoreCase))
                {
                    same.Add(path);
                }
            }
        }
    }

    public Decision? Decision(string id) => _decisions.GetValueOrDefault(id);

    /// The one file a path names: from the top of a folder of the deck, or whole, or its last folders
    /// and name, or the name alone. Null when the deck has none or several.
    public string? File(string path)
    {
        var asked = path.Replace('\\', '/');
        if (asked.StartsWith("./", StringComparison.Ordinal))
        {
            asked = asked[2..];
        }

        var same = _files.GetValueOrDefault(FileMention.Name(asked)) ?? [];
        if (asked.Contains('/'))
        {
            var tops = _folders.Select(folder => folder + "/" + asked).ToList();
            if (same.Find(file => tops.Contains(file, StringComparer.OrdinalIgnoreCase)) is { } top)
            {
                return top;
            }

            if (tops.Find(file => _onDisk(file)) is { } hidden)
            {
                return hidden;
            }
        }

        var found = same.Where(file => file.Equals(asked, StringComparison.OrdinalIgnoreCase) || file.EndsWith("/" + asked, StringComparison.OrdinalIgnoreCase)).ToList();
        return found.Count == 1 ? found[0] : null;
    }
}

/// The links in the words of a card (D-644): nobody keeps them by hand, the words already name the
/// cards, the decisions and the files. Rows: spec/cases/card-links.
public static partial class CardLinks
{
    /// The words in pieces, in order; joined they give the words back. A name that leads nowhere, or to
    /// the card itself, stays in the plain text. card is null for words that belong to no card.
    public static IReadOnlyList<TextPiece> Split(string text, OfficeData office, int? card, DeckSources sources)
    {
        var pieces = new List<TextPiece>();
        var plain = 0;
        void Add(int from, int length, CardLink link)
        {
            if (from > plain)
            {
                pieces.Add(new TextPiece(text[plain..from]));
            }

            pieces.Add(new TextPiece(text.Substring(from, length), link));
            plain = from + length;
        }

        foreach (Match word in Word().Matches(text))
        {
            var words = word.Value.TrimEnd('.', ',', ';', ':', '!', '?');
            if (FileLink.Parse(words) is { } file && sources.File(file.Path) is { } path)
            {
                Add(word.Index, words.Length, new CardLink(CardLinkKind.File, path, path, file.Line));
                continue;
            }

            foreach (Match name in Name().Matches(words))
            {
                if (Of(name.Value, office, card, sources) is { } link)
                {
                    Add(word.Index + name.Index, name.Length, link);
                }
            }
        }

        if (plain < text.Length)
        {
            pieces.Add(new TextPiece(text[plain..]));
        }

        return pieces;
    }

    /// The cards whose words name this one: open ones first, then the newest.
    public static IReadOnlyList<OfficeCard> Mentions(OfficeData office, int number)
    {
        if (office.FindCard(number) is not { Deck: not null } named)
        {
            return [];
        }

        var reference = OfficeRefs.Of(named);
        return
        [
            .. office.Cards
                .Where(card => card.Number != number && Words(card).Any(words => Names(words, reference)))
                .OrderBy(card => card.Done)
                .ThenByDescending(card => card.Number),
        ];
    }

    private static CardLink? Of(string name, OfficeData office, int? card, DeckSources sources)
    {
        if (sources.Decision(name) is { } decision)
        {
            return new CardLink(CardLinkKind.Decision, decision.Id, decision.Title);
        }

        return OfficeRefs.Find(office, name) is { } named && named.Number != card
            ? new CardLink(CardLinkKind.Card, named.Number.ToString(System.Globalization.CultureInfo.InvariantCulture), named.Title)
            : null;
    }

    private static IEnumerable<string> Words(OfficeCard card) =>
        [card.Title, card.Description, .. card.Comments.Select(comment => comment.Body)];

    /// The plain search first: an Office has hundreds of cards, and few name this one.
    private static bool Names(string words, string reference) =>
        words.Contains(reference, StringComparison.OrdinalIgnoreCase)
        && Name().Matches(words).Any(name => name.Value.Equals(reference, StringComparison.OrdinalIgnoreCase));

    /// A run of characters with no space, quote or bracket in it: a path stands in one.
    [GeneratedRegex("""[^\s"'`«»“”„()\[\]<>{},|*…]+""")]
    private static partial Regex Word();

    [GeneratedRegex(@"(?<![\w-])(?:D-\d{1,5}|[A-Za-z][A-Za-z0-9]{1,5}-\d{1,9})(?![\w-])")]
    private static partial Regex Name();
}
