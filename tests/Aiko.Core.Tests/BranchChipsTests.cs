using System.Text.Json;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests;

/// The chips of the left column of the window (D-595), by the rows of spec/cases/branch-chips.
[Collection(StringsCollection.Name)]
public class BranchChipsTests
{
    private static JsonElement Cases => SpecCases.Json("branch-chips");

    private static SessionCounts Counts(JsonElement row) => new(
        row.GetProperty("working").GetInt32(),
        row.GetProperty("waiting").GetInt32(),
        row.GetProperty("done").GetInt32(),
        row.GetProperty("stopped").GetInt32(),
        null);

    private static int? Maybe(JsonElement value) => value.ValueKind == JsonValueKind.Null ? null : value.GetInt32();

    [Fact]
    public void The_agents_chip_takes_the_face_of_the_most_important_state()
    {
        foreach (var row in Cases.GetProperty("faces").EnumerateArray())
        {
            var want = row.GetProperty("face");
            AikoFace? expected = want.ValueKind == JsonValueKind.Null ? null : Enum.Parse<AikoFace>(want.GetString()!);
            Assert.Equal(expected, BranchChips.Face(Counts(row), Maybe(row.GetProperty("limit")), row.GetProperty("persona").GetBoolean()));
        }
    }

    [Fact]
    public void A_chip_shows_one_sign_and_everyone_who_waits()
    {
        foreach (var row in Cases.GetProperty("marks").EnumerateArray())
        {
            var mark = row.TryGetProperty("waitingOnly", out var only) && only.GetBoolean() ? BranchChips.Waiting(Counts(row)) : BranchChips.Mark(Counts(row));
            var sign = row.GetProperty("sign");
            if (sign.ValueKind == JsonValueKind.Null)
            {
                Assert.Null(mark);
                continue;
            }

            Assert.Equal(new ChipMark(Enum.Parse<StateSign>(sign.GetString()!), row.GetProperty("count").GetInt32()), mark);
        }
    }

    [Theory]
    [InlineData(StringLanguage.English, "en")]
    [InlineData(StringLanguage.Russian, "ru")]
    public void The_tip_says_the_whole_row(StringLanguage language, string column)
    {
        using var _ = Speak(language);
        foreach (var row in Cases.GetProperty("rows").EnumerateArray())
        {
            Assert.Equal(row.GetProperty(column).GetString(), BranchChips.Row(Counts(row)));
        }

        foreach (var row in Cases.GetProperty("where").EnumerateArray())
        {
            var branch = Enum.Parse<WindowBranch>(row.GetProperty("branch").GetString()!);
            Assert.Equal(row.GetProperty(column).GetString(), BranchChips.Where(branch, row.GetProperty("folded").GetBoolean(), row.GetProperty("environment").GetString()!));
        }
    }

    [Fact]
    public void The_limit_shows_from_seventy_and_is_strong_from_ninety()
    {
        foreach (var row in Cases.GetProperty("percents").EnumerateArray())
        {
            var percent = Maybe(row.GetProperty("percent"));
            Assert.Equal(row.GetProperty("text").GetString(), BranchChips.Percent(percent));
            Assert.Equal(Enum.Parse<PercentTone>(row.GetProperty("tone").GetString()!), BranchChips.Tone(percent));
        }
    }

    [Fact]
    public void In_a_narrow_chip_the_percent_goes_first()
    {
        foreach (var row in Cases.GetProperty("fit").EnumerateArray())
        {
            var fit = BranchChips.Fit(row.GetProperty("room").GetDouble(), row.GetProperty("name").GetDouble(), row.GetProperty("mark").GetDouble(), row.GetProperty("percent").GetDouble());
            Assert.Equal((row.GetProperty("showMark").GetBoolean(), row.GetProperty("showPercent").GetBoolean()), fit);
        }
    }

    [Fact]
    public void A_pair_shares_its_room_equally_until_a_content_does_not_fit()
    {
        foreach (var row in Cases.GetProperty("shares").EnumerateArray())
        {
            var needs = row.GetProperty("needs").EnumerateArray().Select(need => need.GetDouble()).ToList();
            var shares = BranchChips.Shares(row.GetProperty("room").GetDouble(), needs);
            var expected = row.GetProperty("shares").EnumerateArray().Select(share => share.GetDouble()).ToList();
            Assert.Equal(expected.Count, shares.Count);
            Assert.All(expected.Zip(shares), pair => Assert.Equal(pair.First, pair.Second, 3));
        }
    }

    /// The language is one value for the whole process, so these tests run one at a time.
    private static IDisposable Speak(StringLanguage language)
    {
        var before = Strings.Language;
        Strings.Language = language;
        return new Restore(() => Strings.Language = before);
    }

    private sealed class Restore(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }
}
