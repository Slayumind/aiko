using System.Text.Json;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests;

/// The shared parts of the screens of the series, by the rows of spec/cases/series: the state
/// signs, the steps of brightness, the divisions of a flat bar and the hold that confirms.
public class SeriesTests
{
    private static JsonElement Cases => SpecCases.Json("series");

    [Fact]
    public void Every_sign_has_the_text_tone_and_count_of_the_cases()
    {
        var rows = Cases.GetProperty("signs").EnumerateArray().ToList();

        Assert.Equal(Enum.GetValues<StateSign>().Length, rows.Count);
        foreach (var row in rows)
        {
            var sign = Enum.Parse<StateSign>(row.GetProperty("sign").GetString()!);
            Assert.True(StateSigns.Text(sign) == row.GetProperty("text").GetString(), row.GetRawText());
            Assert.True(StateSigns.InRow(sign) == row.GetProperty("row").GetString(), row.GetRawText());
            Assert.True(StateSigns.Tone(sign).ToString() == row.GetProperty("tone").GetString(), row.GetRawText());
            Assert.True(StateSigns.NeedsYou(sign) == row.GetProperty("counted").GetBoolean(), row.GetRawText());
            Assert.False(string.IsNullOrWhiteSpace(StateSigns.Word(sign)));
        }
    }

    /// No two states look alike (D-571): one character each, never the same, so «[x]» is only done.
    [Fact]
    public void Every_sign_is_one_character_of_its_own()
    {
        var texts = Enum.GetValues<StateSign>().Select(StateSigns.Text).ToList();

        Assert.All(texts, text => Assert.Equal(1, text.Length));
        Assert.Equal(texts.Count, texts.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Every_session_row_gets_the_sign_of_the_cases()
    {
        foreach (var row in Cases.GetProperty("rows").EnumerateArray())
        {
            var state = Enum.Parse<RowState>(row[0].GetString()!, ignoreCase: true);
            Assert.True(StateSigns.Of(state)?.ToString() == row[1].GetString(), row.GetRawText());
        }
    }

    [Theory]
    [InlineData(false, false, StateSign.Open)]
    [InlineData(true, false, StateSign.Done)]
    [InlineData(false, true, StateSign.Blocked)]
    [InlineData(true, true, StateSign.Done)]
    public void A_card_is_done_blocked_or_open(bool done, bool blocked, StateSign sign) =>
        Assert.Equal(sign, StateSigns.Of(done, blocked));

    [Fact]
    public void Every_progress_takes_the_step_of_the_cases()
    {
        foreach (var row in Cases.GetProperty("steps").EnumerateArray())
        {
            Assert.True(StepBars.Level(row[0].GetDouble()) == row[1].GetInt32(), row.GetRawText());
        }

        foreach (var row in Cases.GetProperty("counted").EnumerateArray())
        {
            Assert.True(StepBars.Level(row[0].GetInt32(), row[1].GetInt32()) == row[2].GetInt32(), row.GetRawText());
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 25)]
    [InlineData(2, 50)]
    [InlineData(3, 75)]
    [InlineData(4, 100)]
    public void A_step_is_a_quarter(int level, int percent) => Assert.Equal(percent, StepBars.Percent(level));

    [Fact]
    public void Every_column_is_divided_as_the_cases()
    {
        foreach (var row in Cases.GetProperty("bars").EnumerateArray())
        {
            var items = row.GetProperty("items").EnumerateArray().Select(item => new BarItem(item[0].GetString()!, item[1].GetDouble())).ToList();
            var blocks = StepBars.Layout(items, row.GetProperty("free").GetInt32());

            var expected = row.GetProperty("blocks").EnumerateArray().Select(block => (block[0].GetString(), block[1].GetInt32(), block[2].GetInt32()));
            Assert.True(expected.SequenceEqual(blocks.Select(block => (block.Group, block.Width, block.Level))), row.GetProperty("name").GetString());
        }
    }

    [Fact]
    public void A_block_of_a_group_names_every_item_of_it()
    {
        var items = Enumerable.Range(0, 30).Select(at => new BarItem(at % 2 == 0 ? "A" : "B", 1)).ToList();

        var blocks = StepBars.Layout(items);

        Assert.Equal(Enumerable.Range(0, 15).Select(at => at * 2), blocks[0].Items);
        Assert.False(blocks[0].Free);
    }

    [Fact]
    public void Every_hold_ends_as_the_cases()
    {
        foreach (var row in Cases.GetProperty("hold").EnumerateArray())
        {
            var start = DateTimeOffset.UnixEpoch;
            var now = start;
            // A row with seconds holds that long: one second closes a session (D-561).
            var length = row.TryGetProperty("seconds", out var seconds) ? TimeSpan.FromSeconds(seconds.GetDouble()) : (TimeSpan?)null;
            var hold = new HoldToConfirm(() => now, length);
            foreach (var step in row.GetProperty("events").EnumerateArray())
            {
                now = start + TimeSpan.FromSeconds(step[1].GetDouble());
                switch (step[0].GetString())
                {
                    case "press":
                        hold.Press();
                        break;
                    case "release":
                        hold.Release();
                        break;
                    default:
                        hold.Tick();
                        break;
                }
            }

            var name = row.GetProperty("name").GetString();
            Assert.True(Math.Abs(hold.Progress - row.GetProperty("progress").GetDouble()) < 1e-9, $"{name}: {hold.Progress}");
            Assert.True(hold.Confirmed == row.GetProperty("confirmed").GetBoolean(), name);
        }
    }

    [Fact]
    public void A_hold_confirms_once()
    {
        var now = DateTimeOffset.UnixEpoch;
        var hold = new HoldToConfirm(() => now);
        hold.Press();
        now += HoldToConfirm.Length;

        Assert.True(hold.Tick());
        Assert.False(hold.Tick());
        Assert.False(hold.Holding);
    }

    [Fact]
    public void A_closed_pair_says_how_much_is_left_and_a_held_one_is_red()
    {
        var closed = KeyPairs.Closed("D", "done", 4);
        var held = KeyPairs.HoldToDelete;

        Assert.Equal(KeyTone.Closed, closed.Tone);
        Assert.Contains("4", closed.Verb, StringComparison.Ordinal);
        Assert.StartsWith("done", closed.Verb, StringComparison.Ordinal);
        Assert.Equal(KeyTone.Danger, held.Tone);
        Assert.True(held.Holds);
        Assert.StartsWith("Enter", held.Key, StringComparison.Ordinal);
        Assert.Equal(KeyTone.Danger, KeyPairs.Delete.Tone);
        Assert.False(KeyPairs.Delete.Holds);
    }
}
