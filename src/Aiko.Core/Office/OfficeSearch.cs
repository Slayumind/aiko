using System.Globalization;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.Core.Office;

/// The groups of the search of the title bar, in the order the screen shows them: the archive
/// last (D-555).
public enum SearchGroup
{
    Conversations,
    Releases,
    Cards,
    Archive,
}

/// A conversation the session search found (SessionSearch), with the sign of its session: null
/// for a session the person has read.
public sealed record SearchConversation(SearchHit Hit, StateSign? Sign);

/// The Office and the archive of one environment, as the search reads them. Sessions gives the
/// sign of an open session by its id (OfficeSessions.SignOf), null without a window.
public sealed record SearchOffice(string Environment, OfficeData Office, OfficeArchive Archive)
{
    public Func<string, StateSign?>? Sessions { get; init; }
}

/// What a found thing is: its group, its environment and its id, the number of a card or a release
/// or the id of a conversation.
public sealed record SearchKey(SearchGroup Group, string Environment, string Id)
{
    /// The number of a card or a release.
    public int Number => int.Parse(Id, CultureInfo.InvariantCulture);
}

/// One row of the search. Title is cut at the matches, so they can be drawn brighter. Sign is the
/// state left of the title; a release has Count there instead, its criteria as «0/6». Deck is the
/// code of the deck, Folder the folder of a conversation, Horizon where a card stands in the row, Month the
/// month of a release. When is the date at the right.
public sealed record SearchItem(
    SearchKey Key,
    IReadOnlyList<TextPart> Title,
    StateSign? Sign,
    string? Count,
    string? Deck,
    string? Folder,
    Horizon? Horizon,
    DateOnly? Month,
    DateTimeOffset? When)
{
    public SearchGroup Group => Key.Group;
}

/// The found things of one group, all of them.
public sealed record SearchFoundGroup(SearchGroup Group, IReadOnlyList<SearchItem> Items)
{
    public int Total => Items.Count;

    /// The rows the screen shows: among all groups at most SearchFinding.GroupLimit, every row when
    /// the filter keeps this group alone.
    public IReadOnlyList<SearchItem> Rows(bool alone) => alone ? Items : [.. Items.Take(SearchFinding.GroupLimit)];
}

/// What the search found, in its groups. A group with nothing found is not there. An empty query
/// lists the recent conversations and the archive.
public sealed record SearchFound(string Query, IReadOnlyList<SearchFoundGroup> Groups)
{
    public int Count => Groups.Sum(group => group.Total);

    public bool Empty => Query.Length == 0;

    /// How many the group has, 0 when it found nothing.
    public int CountOf(SearchGroup group) => Groups.FirstOrDefault(found => found.Group == group)?.Total ?? 0;
}

/// The search of the title bar (D-555, D-556): the names and first messages of conversations of
/// both environments, as the palette found them; the names and goals of releases; the titles and
/// checklists of cards and the name of their deck; and the archive by title, checklist, the name of
/// the release and of the deck. In each group the things whose title matches come first, then the
/// latest. Without a query: the conversations the session search gives for none (open, recently
/// closed and recently started outside Aiko) and the whole archive. Cases: spec/cases/office-search.
public static class SearchFinding
{
    /// How many rows a group shows among all groups: a short query can match a thousand cards.
    public const int GroupLimit = 100;

    public static SearchFound Find(string query, IReadOnlyList<SearchOffice> offices, IReadOnlyList<SearchConversation> conversations)
    {
        var wanted = TextMatch.OneLine(query);
        if (wanted.Length == 0)
        {
            return new SearchFound("", Groups(
            [
                (SearchGroup.Conversations, [.. conversations.Select(Conversation)]),
                (SearchGroup.Archive, Archive(offices, null)),
            ]));
        }

        return new SearchFound(wanted, Groups(
        [
            (SearchGroup.Conversations, [.. conversations.Select(Conversation)]),
            (SearchGroup.Releases, Releases(offices, wanted)),
            (SearchGroup.Cards, Cards(offices, wanted)),
            (SearchGroup.Archive, Archive(offices, wanted)),
        ]));
    }

    private static List<SearchFoundGroup> Groups(IReadOnlyList<(SearchGroup Group, IReadOnlyList<SearchItem> Items)> groups) =>
        [.. groups.Where(group => group.Items.Count > 0).Select(group => new SearchFoundGroup(group.Group, group.Items))];

    /// The conversations keep the order of the session search: open sessions, closed ones, then the
    /// ones started outside Aiko.
    private static SearchItem Conversation(SearchConversation found)
    {
        var hit = found.Hit;
        return new SearchItem(
            new SearchKey(SearchGroup.Conversations, hit.Environment, hit.Id),
            hit.Name,
            found.Sign,
            null,
            null,
            hit.Folder,
            null,
            null,
            DateTimeOffset.FromUnixTimeSeconds(hit.LastUsed));
    }

    private static List<SearchItem> Releases(IReadOnlyList<SearchOffice> offices, string wanted) =>
        Ordered(offices.SelectMany(source => source.Office.Releases
            .Select(release => (Release: release, Title: TextMatch.Parts(release.Name, wanted)))
            .Where(found => found.Title is not null || Has(found.Release.Goal, wanted))
            .Select(found => (ReleaseItem(source, found.Release, found.Title), found.Title is not null))));

    /// A release has its criteria as «0/6» left of the name; with an open session, its sign too.
    private static SearchItem ReleaseItem(SearchOffice source, OfficeRelease release, IReadOnlyList<TextPart>? title)
    {
        var ticked = release.Criteria.Count(criterion => criterion.Done);
        return new SearchItem(
            new SearchKey(SearchGroup.Releases, source.Environment, Id(release.Number)),
            title ?? Plain(release.Name),
            OfficeSessions.SignOf(source.Office, WorkKind.Release, release.Number, source.Sessions),
            string.Format(CultureInfo.InvariantCulture, "{0}/{1}", ticked, release.Criteria.Count),
            release.Deck,
            null,
            null,
            MonthOf(release.Month),
            release.ShippedAt);
    }

    private static List<SearchItem> Cards(IReadOnlyList<SearchOffice> offices, string wanted) =>
        Ordered(offices.SelectMany(source => source.Office.Cards
            .Select(card => (Card: card, Title: TextMatch.Parts(card.Title, wanted)))
            .Where(found => found.Title is not null || InChecklist(found.Card, wanted) || InDeck(source.Office, found.Card, wanted))
            .Select(found => (CardItem(SearchGroup.Cards, source, found.Card, found.Title), found.Title is not null))));

    /// The archive, newest first. Without a query all of it, as the archive screen listed it.
    private static List<SearchItem> Archive(IReadOnlyList<SearchOffice> offices, string? wanted) =>
        Ordered(offices.SelectMany(source => source.Archive.Cards
            .Select(card => (Card: card, Title: wanted is null ? null : TextMatch.Parts(card.Title, wanted)))
            .Where(found => wanted is null || found.Title is not null || InChecklist(found.Card, wanted) || InRelease(source.Office, found.Card, wanted) || InDeck(source.Office, found.Card, wanted))
            .Select(found => (CardItem(SearchGroup.Archive, source, found.Card, found.Title), wanted is null || found.Title is not null))));

    private static SearchItem CardItem(SearchGroup group, SearchOffice source, OfficeCard card, IReadOnlyList<TextPart>? title)
    {
        var blocked = group == SearchGroup.Cards && OfficeCards.BlockersOf(source.Office, card.Number).Count > 0;
        var when = group == SearchGroup.Archive ? card.ArchivedAt : card.DoneAt ?? card.Created;
        return new SearchItem(
            new SearchKey(group, source.Environment, Id(card.Number)),
            title ?? Plain(card.Title),
            StateSigns.OfWork(card.Done, blocked, group == SearchGroup.Cards ? OfficeSessions.SignOf(source.Office, WorkKind.Card, card.Number, source.Sessions) : null, OfficeJudge.NotAccepted(card)),
            null,
            card.Deck,
            null,
            card.When,
            null,
            when);
    }

    private static bool InChecklist(OfficeCard card, string wanted) =>
        Checklist.Items(card.Description).Any(item => Has(item.Text, wanted));

    private static bool InRelease(OfficeData office, OfficeCard card, string wanted) =>
        card.Release is { } number && office.FindRelease(number) is { } release && Has(release.Name, wanted);

    private static bool InDeck(OfficeData office, OfficeCard card, string wanted) =>
        card.Deck is { } code && office.FindDeck(code) is { } deck && Has(deck.Name, wanted);

    /// Whether the text on one line holds the query.
    private static bool Has(string text, string wanted) => TextMatch.IndexOf(TextMatch.OneLine(text), wanted, 0) >= 0;

    /// The things whose title matches first, then the latest; of two alike, the one seen first.
    private static List<SearchItem> Ordered(IEnumerable<(SearchItem Item, bool ByTitle)> found) =>
        [.. found
            .OrderBy(pair => pair.ByTitle ? 0 : 1)
            .ThenByDescending(pair => pair.Item.When ?? DateTimeOffset.MinValue)
            .Select(pair => pair.Item)];

    private static IReadOnlyList<TextPart> Plain(string text) => [new TextPart(text, false)];

    private static string Id(int number) => number.ToString(CultureInfo.InvariantCulture);

    /// "2026-12" as the first day of its month; null for "later".
    private static DateOnly? MonthOf(string? month) =>
        DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;
}
