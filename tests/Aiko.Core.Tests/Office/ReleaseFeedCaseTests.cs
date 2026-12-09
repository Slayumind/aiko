using System.Globalization;
using System.Text.Json;
using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// The feed of a shipped release and its draft of notes by the rows of spec/cases/release-feed.
public class ReleaseFeedCaseTests
{
    private static JsonElement Cases => SpecCases.Json("release-feed");

    [Fact]
    public void A_feed_lists_the_done_cards_of_the_release_and_makes_the_draft()
    {
        var office = OfficeRuleCaseTests.ReadOffice(Cases.GetProperty("office"));
        var offset = TimeSpan.Parse(Cases.GetProperty("offset").GetString()!.TrimStart('+'), CultureInfo.InvariantCulture);
        foreach (var want in Cases.GetProperty("feeds").EnumerateArray())
        {
            var number = want.GetProperty("release").GetInt32();
            var lines = ReleaseFeed.Lines(office, number, offset);

            Assert.Equal(
                want.GetProperty("lines").EnumerateArray().Select(l => new FeedLine(
                    l[0].GetInt32(),
                    DateOnly.ParseExact(l[1].GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    l[2].GetString()!,
                    l[3].ValueKind == JsonValueKind.Null ? null : l[3].GetString())),
                lines);
            var name = office.FindRelease(number)?.Name ?? "";
            Assert.Equal(want.GetProperty("draft").GetString(), ReleaseFeed.Draft(name, lines));
        }
    }
}
