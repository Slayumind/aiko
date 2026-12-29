using System.Globalization;
using System.Text.Json;
using Aiko.Core.Office;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests.Office;

/// The search of the title bar by the rows of spec/cases/office-search: what it finds, the filter,
/// the arrows, Esc and the keys line. OfficeSearchCaseTests on the Mac reads the same file.
public class OfficeSearchCaseTests
{
    private static JsonElement Cases => SpecCases.Json("office-search");

    private static IReadOnlyList<SearchOffice> Offices() =>
        [.. Cases.GetProperty("offices").EnumerateArray().Select(o => new SearchOffice(
            o.GetProperty("environment").GetString()!,
            OfficeRuleCaseTests.ReadOffice(o.GetProperty("office")),
            OfficeRuleCaseTests.ReadArchive(o.GetProperty("archive"))))];

    /// The conversations as the session search gives them for the query: the ones whose name holds
    /// it, or all of them, the recent ones, without a query.
    private static IReadOnlyList<SearchConversation> Conversations(string query) =>
        [.. Cases.GetProperty("conversations").EnumerateArray()
            .Where(c => TextMatch.OneLine(query).Length == 0 || TextMatch.Parts(c.GetProperty("name").GetString()!, query) is not null)
            .Select(c => new SearchConversation(
                new SearchHit(
                    c.GetProperty("id").GetString()!,
                    c.GetProperty("environment").GetString()!,
                    c.GetProperty("folder").GetString()!,
                    [new TextPart(c.GetProperty("name").GetString()!, false)],
                    [],
                    c.GetProperty("lastUsed").GetInt64(),
                    null),
                Sign(c.GetProperty("sign"))))];

    private static SearchFound Find(string query) => SearchFinding.Find(query, Offices(), Conversations(query));

    public static TheoryData<string> Queries() => [.. Cases.GetProperty("finds").EnumerateArray().Select(f => f.GetProperty("query").GetString()!)];

    [Theory]
    [MemberData(nameof(Queries))]
    public void A_query_finds_the_groups_and_rows_of_the_cases(string query)
    {
        var expected = Cases.GetProperty("finds").EnumerateArray().Single(f => f.GetProperty("query").GetString() == query);
        var found = Find(query);

        Assert.Equal(
            expected.GetProperty("groups").EnumerateArray().Select(g => (g[0].GetString()!, string.Join(" ", g[1].EnumerateArray().Select(r => r.GetString())), g[2].GetInt32())),
            found.Groups.Select(g => (g.Group.ToString(), string.Join(" ", g.Items.Select(i => Name(i.Key))), g.Total)));
        var items = found.Groups.SelectMany(g => g.Items).ToDictionary(i => Name(i.Key));
        foreach (var row in expected.GetProperty("rows").EnumerateObject())
        {
            var item = items[row.Name];
            Assert.Equal(row.Value.GetProperty("title").GetString(), Marked(item.Title));
            Assert.Equal(Sign(row.Value.GetProperty("sign")), item.Sign);
            Assert.Equal(row.Value.GetProperty("count").GetString(), item.Count);
            Assert.Equal(Moment(row.Value.GetProperty("when")), item.When);
        }
    }

    [Fact]
    public void Tab_goes_through_the_groups_that_found_something_and_back_to_all()
    {
        var found = Find("nori");
        foreach (var row in Cases.GetProperty("nextFilter").EnumerateArray())
        {
            Assert.Equal(Group(row[1]), SearchMoves.NextFilter(found, Group(row[0])));
        }
    }

    /// A filter that keeps every row found has no count: the line of the query has said that number.
    [Fact]
    public void A_filter_says_its_count_only_when_it_is_not_the_whole()
    {
        foreach (var row in Cases.GetProperty("filterCounts").EnumerateArray())
        {
            int? want = row[2].ValueKind == JsonValueKind.Null ? null : row[2].GetInt32();
            Assert.Equal(want, SearchMoves.FilterCount(Find(row[0].GetString()!), Group(row[1])!.Value));
        }
    }

    [Fact]
    public void The_arrows_walk_the_rows_and_wrap_at_the_ends()
    {
        var shown = SearchMoves.Shown(Find("nori"), null);
        foreach (var row in Cases.GetProperty("step").EnumerateArray())
        {
            var from = row[0].ValueKind == JsonValueKind.Null ? null : shown.Single(i => Name(i.Key) == row[0].GetString()).Key;
            Assert.Equal(row[2].GetString(), Name(SearchMoves.Step(shown, from, row[1].GetInt32())!));
        }
    }

    [Fact]
    public void Esc_cancels_clears_the_selection_the_query_and_then_goes_back()
    {
        foreach (var row in Cases.GetProperty("esc").EnumerateArray())
        {
            var pick = row[1].ValueKind == JsonValueKind.Null ? null : Key(row[1].GetString()!);
            Assert.Equal(Enum.Parse<SearchEsc>(row[3].GetString()!), SearchMoves.Esc(row[0].GetBoolean(), pick, row[2].GetString()!));
        }
    }

    [Fact]
    public void The_keys_line_follows_the_selected_row()
    {
        foreach (var row in Cases.GetProperty("keys").EnumerateArray())
        {
            var pick = Group(row[0]) is { } group ? new SearchKey(group, "Work", "1") : null;
            var keys = SearchMoves.Keys(pick, found: row[1].GetBoolean(), asking: row[2].GetBoolean()).Select(pair => pair.Key.Split(' ')[0]);
            Assert.Equal(row[3].EnumerateArray().Select(k => k.GetString()!), keys);
        }
    }

    [Fact]
    public void A_filter_that_found_nothing_is_no_filter_and_the_rows_follow_the_filter()
    {
        var found = Find("light");

        Assert.Null(SearchMoves.Filter(found, SearchGroup.Archive));
        Assert.Equal(SearchGroup.Cards, SearchMoves.Filter(found, SearchGroup.Cards));
        Assert.All(SearchMoves.Shown(Find("nori"), SearchGroup.Releases), item => Assert.Equal(SearchGroup.Releases, item.Group));
        Assert.Equal(7, Find("nori").Count);
    }

    [Fact]
    public void A_group_shows_at_most_its_limit_among_all_and_every_row_alone()
    {
        var cards = Enumerable.Range(1, SearchFinding.GroupLimit + 5)
            .Select(n => new OfficeCard { Number = n, Title = "Nori " + n, Created = DateTimeOffset.UnixEpoch.AddDays(n) })
            .ToList();
        var office = new SearchOffice("Aiko", new OfficeData { Cards = cards }, OfficeArchive.Empty);

        var group = Assert.Single(SearchFinding.Find("nori", [office], []).Groups);

        Assert.Equal(SearchFinding.GroupLimit, group.Rows(alone: false).Count);
        Assert.Equal(SearchFinding.GroupLimit + 5, group.Rows(alone: true).Count);
        Assert.Equal(SearchFinding.GroupLimit + 5, group.Total);
        Assert.Equal("Nori 105", string.Concat(group.Items[0].Title.Select(p => p.Text)));
        var found = SearchFinding.Find("nori", [office], []);
        Assert.Equal(SearchFinding.GroupLimit, SearchMoves.Shown(found, null).Count);
        Assert.Equal(SearchFinding.GroupLimit + 5, SearchMoves.Shown(found, SearchGroup.Cards).Count);
    }

    private static string Name(SearchKey key) => $"{key.Group}:{key.Environment}:{key.Id}";

    private static SearchKey Key(string name) => name.Split(':') is [var group, var environment, var id]
        ? new SearchKey(Enum.Parse<SearchGroup>(group), environment, id)
        : throw new FormatException(name);

    private static SearchGroup? Group(JsonElement value) =>
        value.ValueKind == JsonValueKind.Null ? null : Enum.Parse<SearchGroup>(value.GetString()!);

    private static StateSign? Sign(JsonElement value) =>
        value.ValueKind == JsonValueKind.Null ? null : Enum.Parse<StateSign>(value.GetString()!);

    private static DateTimeOffset? Moment(JsonElement value) =>
        value.ValueKind == JsonValueKind.Null ? null : DateTimeOffset.Parse(value.GetString()!, CultureInfo.InvariantCulture);

    /// The title with its matches in brackets: "Build the [Nori] model".
    private static string Marked(IReadOnlyList<TextPart> parts) => string.Concat(parts.Select(p => p.Match ? "[" + p.Text + "]" : p.Text));
}
