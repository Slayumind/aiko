using System.Globalization;
using System.Text.Json;
using Aiko.Core.Office;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests.Office;

/// The dashboard by the rows of spec/cases/office-dashboard: the boards of both windows, the line of
/// the summary, the selection, the roll and how long a thing waits. OfficeDashboardCaseTests on the
/// Mac reads the same file.
public class OfficeDashboardCaseTests
{
    private static JsonElement Cases => SpecCases.Json("office-dashboard");

    private static DateTimeOffset Now => DateTimeOffset.Parse(Cases.GetProperty("now").GetString()!, CultureInfo.InvariantCulture);

    private static IReadOnlyList<DashOffice> Offices() =>
        [.. Cases.GetProperty("offices").EnumerateArray().Select(o => new DashOffice(
            o.GetProperty("environment").GetString()!,
            OfficeRuleCaseTests.ReadOffice(o.GetProperty("office")),
            OfficeRuleCaseTests.ReadArchive(o.GetProperty("archive"))))];

    private static DashBoard Board(DashScale scale, int back = 0) => OfficeDashboard.Board(Offices(), scale, back, Now);

    [Fact]
    public void A_board_has_the_days_decks_and_bars_of_the_cases()
    {
        foreach (var want in Cases.GetProperty("boards").EnumerateArray())
        {
            var board = Board(Enum.Parse<DashScale>(want.GetProperty("scale").GetString()!), want.GetProperty("back").GetInt32());
            var what = want.GetRawText()[..60];

            Assert.True(Day(want.GetProperty("first")) == board.First, what);
            Assert.True(Day(want.GetProperty("last")) == board.Last, what);
            Assert.True(want.GetProperty("count").GetInt32() == board.Count, what);
            Assert.True(want.GetProperty("canGoForward").GetBoolean() == board.CanGoForward, what);
            Assert.Equal(Strings(want.GetProperty("decks")), board.Decks);
            Assert.Equal(
                want.GetProperty("deckLines").EnumerateArray().Select(l => (l[0].GetString()!, l[1].GetInt32())),
                board.DeckLines.Select(l => (l.Deck, l.Done)));
            var columns = want.GetProperty("columns").EnumerateArray().ToList();
            Assert.Equal(columns.Count, board.Columns.Count);
            foreach (var (expected, column) in columns.Zip(board.Columns))
            {
                Assert.Equal(Day(expected.GetProperty("day")), column.Day);
                Assert.Equal(expected.GetProperty("now").GetBoolean(), column.Now);
                Assert.Equal(expected.GetProperty("ahead").GetBoolean(), column.Ahead);
                Assert.Equal(Strings(expected.GetProperty("items")), column.Items.Select(Name));
                Assert.Equal(
                    expected.GetProperty("bar").EnumerateArray().Select(b => (b[0].GetString(), b[1].GetInt32(), b[2].GetInt32())),
                    column.Bar.Select(b => (b.Group, b.Width, b.Level)));
            }
        }
    }

    [Fact]
    public void A_week_goes_from_Monday_to_Sunday_also_over_a_new_year()
    {
        foreach (var row in Cases.GetProperty("weeks").EnumerateArray())
        {
            var board = OfficeDashboard.Board([], DashScale.Week, row[1].GetInt32(), new DateTimeOffset(Day(row[0]).ToDateTime(new TimeOnly(10, 0)), TimeSpan.FromHours(1)));

            Assert.True(Day(row[2]) == board.First && Day(row[3]) == board.Last, row.GetRawText());
        }
    }

    [Fact]
    public void The_summary_says_the_plan_the_norm_the_limits_and_who_waits()
    {
        foreach (var row in Cases.GetProperty("summaries").EnumerateArray())
        {
            var plan = OfficePlan.Board(
                [.. row.GetProperty("offices").EnumerateArray().Select(o => new PlanOffice(o.GetProperty("environment").GetString()!, OfficeRuleCaseTests.ReadOffice(o.GetProperty("office"))))],
                PlanScale.Day,
                DateOnly.FromDateTime(Now.DateTime));
            var limits = row.GetProperty("limits").EnumerateArray()
                .Select(limit => (limit[0].GetString()!, limit[1].ValueKind == JsonValueKind.Null ? (int?)null : limit[1].GetInt32()))
                .ToList();

            var parts = DashSummary.Parts(plan, limits, SessionCounts.None with { Waiting = row.GetProperty("asks").GetInt32() });

            Assert.Equal(
                row.GetProperty("parts").EnumerateArray().Select(p => (p[0].GetString()!, p[1].GetString()!, p[2].GetString()!, p[3].GetBoolean())),
                parts.Select(p => (p.Kind.ToString(), p.Words, p.Value, p.Over)));
        }
    }

    [Fact]
    public void The_summary_stands_only_over_this_week()
    {
        Assert.True(DashSummary.Shown(Board(DashScale.Week)));
        Assert.False(DashSummary.Shown(Board(DashScale.Week, 1)));
        Assert.False(DashSummary.Shown(Board(DashScale.Quarter)));
    }

    [Fact]
    public void A_selection_keeps_the_items_of_the_cases_in_colour()
    {
        foreach (var row in Cases.GetProperty("lit").EnumerateArray())
        {
            var board = Board(DashScale.Week, row.GetProperty("back").GetInt32());
            var pick = Pick(row.GetProperty("pick"));

            Assert.True(Strings(row.GetProperty("items")).SequenceEqual(board.Items.Where(item => DashSelection.Lit(pick, item)).Select(Name)), row.GetRawText());
            Assert.Equal(Strings(row.GetProperty("counts")), board.Columns.Select(column => DashSelection.CountText(pick, column)));
        }
    }

    [Fact]
    public void A_click_selects_and_a_second_click_clears()
    {
        foreach (var row in Cases.GetProperty("toggle").EnumerateArray())
        {
            Assert.True(Pick(row[2]) == DashSelection.Toggle(Pick(row[0]), Pick(row[1])!), row.GetRawText());
        }
    }

    [Fact]
    public void Enter_opens_only_a_card_or_a_release()
    {
        foreach (var row in Cases.GetProperty("open").EnumerateArray())
        {
            var expected = row[1].ValueKind == JsonValueKind.Null ? null : Key(row[1].GetString()!);
            Assert.True(expected == DashSelection.Openable(Pick(row[0])), row.GetRawText());
        }
    }

    [Fact]
    public void The_window_rolls_back_and_never_past_today()
    {
        foreach (var row in Cases.GetProperty("roll").EnumerateArray())
        {
            Assert.Equal(row[2].GetInt32(), OfficeDashboard.Roll(row[0].GetInt32(), row[1].GetInt32()));
        }

        foreach (var row in Cases.GetProperty("forward").EnumerateArray())
        {
            var forward = DashSelection.Keys(Board(DashScale.Week, row[0].GetInt32())).Single(pair => pair.Key == "→");
            Assert.Equal(Enum.Parse<KeyTone>(row[1].GetString()!), forward.Tone);
        }
    }

    [Fact]
    public void A_division_says_what_it_stands_for()
    {
        foreach (var row in Cases.GetProperty("tips").EnumerateArray())
        {
            Assert.Equal(row[2].GetString(), OfficeDashboard.Tip(Strings(row[0]), row[1].GetString()!));
        }
    }

    [Fact]
    public void A_wait_reads_as_minutes_hours_or_days()
    {
        foreach (var row in Cases.GetProperty("ages").EnumerateArray())
        {
            Assert.Equal(row[1].GetString(), DashWaiting.Age(row[0].GetInt64()));
        }
    }

    private static string Name(DashItem item) => item.Key.Environment + ":" + item.Key.Number.ToString(CultureInfo.InvariantCulture);

    private static DateOnly Day(JsonElement day) => DateOnly.ParseExact(day.GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static PlanKey Key(string name) => name.Split(':') is [var environment, var number]
        ? new PlanKey(environment, int.Parse(number, CultureInfo.InvariantCulture))
        : throw new FormatException(name);

    private static DashPick? Pick(JsonElement element) => element.ValueKind == JsonValueKind.Null ? null : element.GetString()!.Split(':', 2) switch
    {
        ["item", var key] => DashPick.OfItem(Key(key)),
        ["deck", var deck] => DashPick.OfDeck(deck),
        ["column", var column] => DashPick.OfColumn(int.Parse(column, CultureInfo.InvariantCulture)),
        _ => throw new FormatException(element.GetRawText()),
    };

    private static List<string> Strings(JsonElement list) => [.. list.EnumerateArray().Select(item => item.GetString()!)];

    [Fact]
    public void A_column_grows_with_the_zone_on_whole_pixels()
    {
        var heights = Cases.GetProperty("heights");
        foreach (var row in heights.GetProperty("divisions").EnumerateArray())
        {
            var scale = row[2].GetString() == "week" ? DashScale.Week : DashScale.Quarter;
            Assert.Equal(row[4].GetDouble(), DashHeights.Division(row[0].GetDouble(), row[1].GetInt32(), scale, row[3].GetDouble(), 2), 6);
        }

        foreach (var row in heights.GetProperty("parts").EnumerateArray())
        {
            Assert.Equal(row[3].GetDouble(), DashHeights.Part(row[0].GetDouble(), row[1].GetDouble(), row[2].GetDouble()), 6);
        }

        foreach (var row in heights.GetProperty("gaps").EnumerateArray())
        {
            Assert.Equal(row[1].GetDouble(), DashHeights.Gap(2, row[0].GetDouble()), 6);
        }
    }

    [Fact]
    public void A_selection_in_a_narrow_window_takes_the_whole_stage()
    {
        foreach (var row in Cases.GetProperty("panelOnly").GetProperty("rows").EnumerateArray())
        {
            double? saved = row[2].ValueKind == JsonValueKind.Null ? null : row[2].GetDouble();
            Assert.Equal(row[3].GetBoolean(), DashSelection.PanelOnly(row[0].GetBoolean(), row[1].GetDouble(), saved));
        }
    }
}
