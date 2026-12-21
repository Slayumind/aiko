using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// A narrow window folds the left column by itself, so the first pair of the keys line says it
/// unfolds the column, and Ctrl+B there turns the pair back to «fold».
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
public sealed class ColumnToggleKeyTests
{
    [Fact]
    public void A_narrow_window_offers_to_unfold_the_column() => Window.Run(() =>
    {
        var panel = Shown(width: 640);

        Assert.Contains(Words(panel), text => text == Strings.KeysUnfold);
        Assert.DoesNotContain(Words(panel), text => text == Strings.KeysFold);
    });

    [Fact]
    public void The_column_opened_in_a_narrow_window_offers_to_fold_it() => Window.Run(() =>
    {
        var panel = Shown(width: 640);

        Assert.True(panel.ToggleColumnWhenNarrow());

        Assert.Contains(Words(panel), text => text == Strings.KeysFold);
    });

    [Fact]
    public void A_wide_window_offers_to_fold_the_column() => Window.Run(() =>
    {
        var panel = Shown(width: 1000);

        Assert.Contains(Words(panel), text => text == Strings.KeysFold);
    });

    [Fact]
    public void A_folded_column_leaves_no_line_at_the_edge_of_the_window() => Window.Run(() =>
    {
        var panel = Shown(width: 640);

        var atEdge = Window.All<Rule>(panel).Where(rule => rule.Orientation == Orientation.Vertical && rule.Visibility == System.Windows.Visibility.Visible && rule.ActualHeight > 0
            && rule.TranslatePoint(new System.Windows.Point(0, 0), panel).X < 2);

        Assert.Empty(atEdge);
    });

    private static TerminalPanel Shown(double width)
    {
        Motion.TurnOff();
        var panel = new TerminalPanel { Width = width, Height = 620 };
        var now = DateTimeOffset.Now;
        TabView[] tabs = [new("Aiko", true, SessionCounts.None, null)];
        RowGroup[] groups = [new(@"C:\work\game", "game", [new SessionRow("a1", "Weapon balance", RowState.Read, "", now.ToUnixTimeSeconds())])];
        panel.Show(new TerminalView(tabs, null, groups, "Aiko", "a1", "Weapon balance", MainView.Terminal, null, null, now));
        return Window.Laid(panel, width);
    }

    private static IEnumerable<string> Words(TerminalPanel panel) => Window.All<TextBlock>(panel).Select(text => text.Text);
}
