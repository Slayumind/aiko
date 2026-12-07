using System.Text.Json;
using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests;

/// The width of a side panel (D-560), by the rows of spec/cases/pane-widths: the width shown, where
/// a drag ends, the pair of Ctrl+B in the keys line and the widths in terminal.json.
public class PaneWidthsTests
{
    private static JsonElement Cases => SpecCases.Json("pane-widths");

    private static double? Number(JsonElement value) => value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;

    [Fact]
    public void The_limits_are_the_ones_of_the_cases()
    {
        Assert.Equal(PaneWidths.Min, Cases.GetProperty("min").GetDouble());
        Assert.Equal(PaneWidths.MaxShare, Cases.GetProperty("maxShare").GetDouble());
        Assert.Equal(PaneWidths.FoldBelow, Cases.GetProperty("foldBelow").GetDouble());
        foreach (var row in Cases.GetProperty("defaults").EnumerateArray())
        {
            var pane = Enum.Parse<Pane>(row[0].GetString()!);
            Assert.Equal(row[1].GetString(), PaneWidths.Key(pane));
            Assert.Equal(row[2].GetDouble(), PaneWidths.Default(pane));
        }

        Assert.Equal(Enum.GetValues<Pane>().Length, Cases.GetProperty("defaults").GetArrayLength());
    }

    [Fact]
    public void Every_panel_shows_the_width_of_the_cases()
    {
        foreach (var row in Cases.GetProperty("shown").EnumerateArray())
        {
            var pane = Enum.Parse<Pane>(row[0].GetString()!);
            Assert.True(PaneWidths.Shown(pane, Number(row[1]), row[2].GetDouble()) == row[3].GetDouble(), row.GetRawText());
        }
    }

    [Fact]
    public void Every_drag_ends_as_the_cases_say()
    {
        foreach (var row in Cases.GetProperty("dropped").EnumerateArray())
        {
            var drop = PaneWidths.Dropped(row[0].GetDouble(), row[1].GetDouble());
            Assert.True(drop == new PaneDrop(row[2].GetBoolean(), row[3].GetDouble()), row.GetRawText());
        }
    }

    [Fact]
    public void Ctrl_B_stands_where_the_cases_say()
    {
        foreach (var row in Cases.GetProperty("toggle").EnumerateArray())
        {
            var keys = row[0].EnumerateArray().Select(key => new KeyPair(key.GetString()!, "")).ToList();
            var line = PaneWidths.WithToggle(keys, row[1].GetBoolean());
            var expected = row[2].EnumerateArray().ToList();
            Assert.Equal(expected.Count, line.Count);
            for (var i = 0; i < line.Count; i++)
            {
                var verb = expected[i][1].GetString();
                Assert.True(verb is null ? line[i].Key == expected[i][0].GetString() : line[i].Key == "Ctrl+B", row.GetRawText());
                if (verb is not null)
                {
                    Assert.Equal(verb == "Fold" ? Strings.KeysFold : Strings.KeysUnfold, line[i].Verb);
                }
            }
        }
    }

    [Fact]
    public void The_file_keeps_the_widths_of_the_cases()
    {
        foreach (var row in Cases.GetProperty("file").EnumerateArray())
        {
            var sessions = TerminalSessions.FromJson(row.GetProperty("json").GetString());
            var expected = row.GetProperty("panes").EnumerateObject().ToDictionary(pane => pane.Name, pane => pane.Value.GetDouble());
            Assert.True(expected.Count == sessions.Panes.Count && expected.All(pane => sessions.Panes.TryGetValue(pane.Key, out var width) && width == pane.Value), row.GetProperty("name").GetString());

            // The trip through the file keeps them.
            var again = TerminalSessions.FromJson(sessions.ToJson());
            Assert.Equal(sessions.Panes.OrderBy(pane => pane.Key), again.Panes.OrderBy(pane => pane.Key));
        }
    }

    [Fact]
    public void A_dragged_width_is_kept_whole_and_a_bad_one_changes_nothing()
    {
        var sessions = TerminalSessions.Empty.WithPane(Pane.Dashboard, 360.5);
        Assert.Equal(361, sessions.PaneWidth(Pane.Dashboard));
        Assert.Null(sessions.PaneWidth(Pane.Plan));
        Assert.Same(sessions, sessions.WithPane(Pane.Plan, double.NaN));
        Assert.Same(sessions, sessions.WithPane(Pane.Plan, 0));
    }
}
