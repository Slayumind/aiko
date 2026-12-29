using System.Windows;
using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// The row of a session in the list (D-661): two lines, the sign of the agent under the sign of the
/// state, and the ground, the question of closing, the change of a name and the drag over both.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
public sealed class SessionRowTests
{
    private const double RowHeight = 46;
    private static readonly AgentDescription Codex = AgentCatalog.Find("codex")!;

    [Fact]
    public void Every_agent_has_a_drawn_sign() =>
        Window.Run(() => Assert.All(AgentCatalog.All, agent => Assert.NotNull(AgentSign.Draw(agent.Id, "QuietText"))));

    [Fact]
    public void The_second_line_says_what_the_session_does_without_the_mouse() => Window.Run(() =>
    {
        var panel = Shown();

        Assert.True(Place(panel, "reads office.mjs").Top > Place(panel, "First").Top);
        Assert.Equal(Place(panel, "First").Left, Place(panel, "reads office.mjs").Left, 1);
        Assert.Single(Words(panel), Strings.TerminalRowAsleep);
        Assert.Single(Words(panel), Strings.TerminalRowShell);
    });

    [Fact]
    public void The_sign_of_the_agent_stands_under_the_sign_of_the_state() => Window.Run(() =>
    {
        var panel = Shown();
        var signs = Window.All<GlyphMark>(panel.FirstRowForCheck!).Concat(Window.All<GlyphMark>(Row(panel, "Third"))).ToList();

        Assert.Equal([AgentCatalog.Claude.Name, Codex.Name], signs.Select(mark => mark.ToolTip));
        Assert.DoesNotContain(Words(panel), word => word.Contains(Codex.Name, StringComparison.Ordinal));
        Assert.All(signs, mark =>
        {
            var place = Bounds(mark, panel);
            Assert.True(place.Right < Place(panel, "First").Left, $"the sign ends at {place.Right}");
            Assert.True(place.Top > Bounds(Row(panel, mark.ToolTip.Equals(Codex.Name) ? "Third" : "First"), panel).Top + (RowHeight / 2) - 5);
        });
        Assert.Empty(Window.All<GlyphMark>(Row(panel, "bash")));
    });

    [Fact]
    public void Every_row_is_as_high_and_its_ground_fills_it() => Window.Run(() =>
    {
        var panel = Shown();
        foreach (var name in new[] { "First", "Second", "Third", "bash" })
        {
            Assert.Equal(RowHeight, Row(panel, name).ActualHeight, 1);
        }

        Assert.Same(Tokens.Brush("Raised"), Row(panel, "First").Background);
    });

    [Fact]
    public void A_long_name_and_a_long_line_leave_the_time_whole() => Window.Run(() =>
    {
        const string longest = "Проверить, что длинное русское название сессии не вытесняет время в строке";
        var panel = Shown(name: longest, line: "запускает: " + longest, since: DateTimeOffset.Now.AddHours(-3), state: RowState.Waiting);
        var row = Row(panel, longest);
        var time = Window.All<TextBlock>(row).Single(text => text.Text is "3ч" or "3h");

        Assert.True(Bounds(time, row).Right <= row.ActualWidth, "the time leaves the row");
        Assert.True(Place(panel, longest).Right <= Bounds(time, panel).Left, "the name runs over the time");
        Assert.True(Place(panel, "запускает: " + longest).Right <= Bounds(row, panel).Right, "the second line leaves the row");
    });

    [Fact]
    public void The_question_of_closing_takes_the_second_line_and_the_fill_takes_both() => Window.Run(() =>
    {
        var panel = Shown();
        panel.AskCloseForSnapshot(1);
        panel.UpdateLayout();
        var row = Row(panel, "First");

        Assert.Equal(["First", Strings.TerminalStopAndCloseAsk], Window.All<TextBlock>(row).Select(text => text.Text).Where(text => text.Length > 5 || text == "First"));
        Assert.Equal(RowHeight, row.ActualHeight, 1);
        Assert.Equal(RowHeight, Window.All<HoldFill>(row).Single().ActualHeight, 1);
        Assert.All(Window.All<TextBlock>(row).Where(text => text.Text.Length > 0 && Grid.GetColumn(text) > 0), text => Assert.Same(Tokens.Brush("Destructive"), text.Foreground));
    });

    [Fact]
    public void A_change_of_a_name_keeps_the_height_and_the_second_line() => Window.Run(() =>
    {
        var panel = Shown(name: "First", since: DateTimeOffset.Now.AddHours(-3), state: RowState.Waiting);
        var row = panel.FirstRowForCheck!;
        Assert.True(panel.StartRenameForCheck());
        panel.UpdateLayout();
        var field = Window.All<TextBox>(row).Single();

        Assert.Equal(RowHeight, row.ActualHeight, 1);
        Assert.Contains(Window.All<TextBlock>(row), text => text.Text == "reads office.mjs");
        Assert.DoesNotContain(Window.All<TextBlock>(row), text => text.Text is "3ч" or "3h");
        Assert.True(Bounds(field, row).Bottom <= Bounds(Window.All<TextBlock>(row).Single(text => text.Text == "reads office.mjs"), row).Top + 3, "the field covers the second line");
    });

    [Fact]
    public void A_dragged_row_moves_only_among_the_sessions_of_its_agent() => Window.Run(() =>
    {
        var panel = Shown();
        var moves = new List<(string, string?)>();
        panel.RowMoved += (id, before) => moves.Add((id, before));

        // Far below every row: the first session of Claude Code stops after the second one.
        Assert.NotNull(panel.DragForCheck.HoldForCheck("a1", new Vector(0, 900)));
        panel.DragForCheck.DropForCheck();
        Assert.Equal([("a1", null)], moves);

        // The only session of Codex and the only command line have nowhere to go.
        foreach (var alone in new[] { "x1", "s1" })
        {
            panel.DragForCheck.HoldForCheck(alone, new Vector(0, -900));
            panel.DragForCheck.DropForCheck();
        }

        Assert.Single(moves);
    });

    [Fact]
    public void A_row_gives_way_after_half_of_its_height() => Window.Run(() =>
    {
        var panel = Shown();
        var moves = new List<(string, string?)>();
        panel.RowMoved += (id, before) => moves.Add((id, before));

        panel.DragForCheck.HoldForCheck("a2", new Vector(0, 2 - RowHeight));
        panel.DragForCheck.DropForCheck();
        Assert.Empty(moves);
        panel.DragForCheck.HoldForCheck("a2", new Vector(0, -2 - RowHeight));
        panel.DragForCheck.DropForCheck();
        Assert.Equal([("a2", "a1")], moves);
    });

    private static TerminalPanel Shown(string name = "First", string line = "reads office.mjs", DateTimeOffset? since = null, RowState state = RowState.Working)
    {
        Motion.TurnOff();
        var panel = new TerminalPanel { Width = 1000, Height = 620 };
        var now = DateTimeOffset.Now;
        TabView[] tabs = [new("Aiko", true, SessionCounts.None, null)];
        RowGroup[] groups =
        [
            new(@"C:\work\game", "game",
            [
                new SessionRow("a1", name, state, line, 0) { Agent = "claude", Since = since?.ToUnixTimeSeconds() ?? 0 },
                new SessionRow("a2", "Second", RowState.Asleep, "", 0) { Agent = "claude" },
                new SessionRow("x1", "Third", RowState.Done, "", 0) { Agent = Codex.Id },
                new SessionRow("s1", "bash", RowState.Read, "", 0) { Kind = SessionKind.Shell },
            ]),
        ];
        panel.Show(new TerminalView(tabs, null, groups, "Aiko", "a1", name, MainView.Terminal, null, null, now));
        return Window.Laid(panel, 1000);
    }

    /// The row with this name: the ground from edge to edge.
    private static Border Row(TerminalPanel panel, string name)
    {
        DependencyObject at = Window.All<TextBlock>(panel).First(text => text.Text == name && text.FontSize > 12);
        while (at is not Border { Child: Grid { Children: [Border { IsHitTestVisible: false }, ..] } })
        {
            at = System.Windows.Media.VisualTreeHelper.GetParent(at)!;
        }

        return (Border)at;
    }

    private static List<string> Words(TerminalPanel panel) => [.. Window.All<TextBlock>(panel).Select(text => text.Text)];

    private static Rect Place(TerminalPanel panel, string words) => Bounds(Window.All<TextBlock>(panel).First(text => text.Text == words), panel);

    private static Rect Bounds(FrameworkElement part, FrameworkElement within) =>
        new(part.TranslatePoint(new Point(0, 0), within), new Size(part.ActualWidth, part.ActualHeight));
}
