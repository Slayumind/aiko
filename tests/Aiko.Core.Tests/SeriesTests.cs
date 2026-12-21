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

    /// A card or a release with an open session shows what the session does, seen or not (D-578).
    [Fact]
    public void An_open_session_gets_the_sign_of_the_cases()
    {
        foreach (var row in Cases.GetProperty("session").EnumerateArray())
        {
            TerminalActivity? activity = row[0].ValueKind == JsonValueKind.Null ? null : Enum.Parse<TerminalActivity>(row[0].GetString()!);
            Assert.True(StateSigns.OfSession(activity).ToString() == row[1].GetString(), row.GetRawText());
        }
    }

    [Fact]
    public void A_card_or_release_gets_the_sign_of_the_cases()
    {
        foreach (var row in Cases.GetProperty("work").EnumerateArray())
        {
            StateSign? session = row[2].ValueKind == JsonValueKind.Null ? null : Enum.Parse<StateSign>(row[2].GetString()!);
            Assert.True(StateSigns.OfWork(row[0].GetBoolean(), row[1].GetBoolean(), session).ToString() == row[3].GetString(), row.GetRawText());
        }
    }

    /// The sign of a card or a release comes from one place, so a session sign cannot be missing on
    /// one screen (D-578): the core of the Office never names Blocked or Open for a row itself.
    [Fact]
    public void The_Office_takes_the_sign_of_a_card_only_from_OfWork()
    {
        var office = Path.Combine(SpecCases.Repository(), "src", "Aiko.Core", "Office");
        var found = SourceGuard.Files(office)
            .Where(path => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(path), @"StateSigns\.Of\(|StateSign\.(Blocked|Open)\b|\[\{\([\w.]+ \? ""x"" : "" ""\)\}\]"))
            .Select(Path.GetFileName);
        Assert.Empty(found);
    }

    /// The tab, the island, the card of the limits and the rows show a session with the same sign,
    /// because the window takes it from one table (D-580): no file of the window names the sign of
    /// a session by hand.
    [Fact]
    public void The_window_takes_the_sign_of_a_session_only_from_the_table()
    {
        var app = Path.Combine(SpecCases.Repository(), "src", "Aiko.App");
        var found = SourceGuard.Files(app)
            .SelectMany(path => File.ReadLines(path).Select((line, at) => (Path.GetFileName(path), line.Trim(), at + 1)))
            .Where(entry => !entry.Item2.StartsWith("///", StringComparison.Ordinal))
            .Where(entry => System.Text.RegularExpressions.Regex.IsMatch(entry.Item2, "StateSign[.](AsksYou|YourTurn|Stopped|Working|Asleep)[^A-Za-z]"))
            .Select(entry => $"{entry.Item1}:{entry.Item3}");
        Assert.Empty(found);
    }

    /// Red first, then yellow, then green: the one order of tabs, the island, the tray and the sound.
    [Fact]
    public void Signs_go_by_importance_as_the_cases_say()
    {
        foreach (var row in Cases.GetProperty("importance").EnumerateArray())
        {
            var signs = row[0].EnumerateArray().Select(s => Enum.Parse<StateSign>(s.GetString()!));
            Assert.Equal(row[1].EnumerateArray().Select(s => s.GetString()), StateSigns.ByImportance(signs).Select(s => s.ToString()));
        }
    }

    /// One meaning, one sign (D-571, D-580): no two signs share the word the person reads.
    [Fact]
    public void No_two_signs_share_a_word()
    {
        var words = Enum.GetValues<StateSign>().Select(StateSigns.Word).ToList();
        Assert.Equal(words.Count, words.Distinct(StringComparer.Ordinal).Count());
    }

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

            var expected = row.GetProperty("blocks").EnumerateArray().Select(block => (block[0].GetString(), block[1].GetInt32()));
            Assert.True(expected.SequenceEqual(blocks.Select(block => (block.Group, block.Level))), row.GetProperty("name").GetString());
        }
    }

    [Fact]
    public void Thirty_items_are_thirty_divisions_of_one_item_each()
    {
        var items = Enumerable.Range(0, 30).Select(at => new BarItem(at % 2 == 0 ? "A" : "B", 1)).ToList();

        var blocks = StepBars.Layout(items);

        Assert.Equal(30, blocks.Count);
        Assert.All(blocks.Select((block, at) => (block, at)), pair => Assert.Equal(pair.at, pair.block.Item));
    }

    /// A division is always one item (Cyberlution): a block has no width and no list of items, only
    /// the place of its item.
    [Fact]
    public void A_block_holds_one_item_and_no_width()
    {
        Assert.Null(typeof(BarBlock).GetProperty("Width"));
        Assert.Null(typeof(BarBlock).GetProperty("Items"));
        Assert.NotNull(typeof(BarBlock).GetProperty("Item"));
    }

    [Fact]
    public void Every_hold_ends_as_the_cases()
    {
        foreach (var row in Cases.GetProperty("hold").EnumerateArray())
        {
            var start = DateTimeOffset.UnixEpoch;
            var now = start;
            var hold = new HoldToConfirm(() => now);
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
    public void The_key_of_a_confirmed_hold_is_spent_as_the_cases()
    {
        foreach (var row in Cases.GetProperty("spent").EnumerateArray())
        {
            var hold = new SpentHold();
            var taken = new List<bool>();
            foreach (var step in row.GetProperty("events").EnumerateArray())
            {
                switch (step[0].GetString())
                {
                    case "confirm":
                        hold.Confirm(step[1].GetBoolean());
                        taken.Add(false);
                        break;
                    case "up":
                        hold.Up();
                        taken.Add(false);
                        break;
                    default:
                        taken.Add(hold.Down(repeat: step[0].GetString() == "repeat"));
                        break;
                }
            }

            Assert.Equal(row.GetProperty("taken").EnumerateArray().Select(one => one.GetBoolean()), taken);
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
        Assert.StartsWith("Space", held.Key, StringComparison.Ordinal);
        Assert.Equal(KeyTone.Danger, KeyPairs.Delete.Tone);
        Assert.False(KeyPairs.Delete.Holds);
    }
}
