using System.Globalization;
using System.Text.Json;
using Aiko.Core.Office;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests.Office;

/// The dashboard by the rows of spec/cases/office-dashboard: the boards of both windows, the summary
/// of today, the selection, the roll and the sessions that wait. OfficeDashboardCaseTests on the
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
                Assert.Equal(expected.GetProperty("monday").GetBoolean(), column.Monday);
                Assert.Equal(Strings(expected.GetProperty("items")), column.Items.Select(Name));
                Assert.Equal(
                    expected.GetProperty("bar").EnumerateArray().Select(b => (b[0].GetString(), b[1].GetInt32(), b[2].GetInt32())),
                    column.Bar.Select(b => (b.Group, b.Width, b.Level)));
            }
        }
    }

    [Fact]
    public void The_summary_counts_today_and_this_month_whatever_the_window()
    {
        foreach (var want in Cases.GetProperty("today").EnumerateArray())
        {
            var today = OfficeDashboard.Today(Offices(), Enum.Parse<DashScale>(want.GetProperty("scale").GetString()!), Now);

            Assert.Equal(new DashToday(want.GetProperty("done").GetInt32(), want.GetProperty("norm").GetInt32(), want.GetProperty("shipped").GetInt32()), today);
        }
    }

    [Fact]
    public void A_selection_keeps_the_items_of_the_cases_in_colour()
    {
        var board = Board(DashScale.Week);
        foreach (var row in Cases.GetProperty("lit").EnumerateArray())
        {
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
    public void The_sessions_that_need_the_owner_wait_newest_first()
    {
        var sessions = Cases.GetProperty("sessions").EnumerateArray().Select(s => new LiveSession(
            s.GetProperty("id").GetString()!,
            s.GetProperty("name").GetString()!,
            Enum.Parse<TerminalActivity>(s.GetProperty("activity").GetString()!),
            s.GetProperty("event").ValueKind == JsonValueKind.Null ? null : Enum.Parse<TerminalEventKind>(s.GetProperty("event").GetString()!),
            s.GetProperty("detail").GetString()!,
            s.GetProperty("since").GetInt64()));

        var rows = DashWaiting.Rows(sessions, Cases.GetProperty("waitingNow").GetInt64());

        Assert.Equal(
            Cases.GetProperty("waiting").EnumerateArray().Select(r => (r[0].GetString()!, Enum.Parse<StateSign>(r[1].GetString()!), r[2].GetString()!, r[3].GetString()!)),
            rows.Select(r => (r.Session, r.Sign, r.What, r.Meta)));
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
}
