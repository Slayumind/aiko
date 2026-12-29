using System.Windows.Controls;
using Aiko.Core.Series;

namespace Aiko.App.Tests;

/// The list of sessions at the left and the panel of a screen at the right are one part of the window: the
/// same drag, the same fold and the same default (D-560).
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
public sealed class SidePaneTests
{
    private readonly Dictionary<Pane, double> _saved = [];
    private Border _room = null!;
    private Border _inside = null!;
    private readonly List<bool> _placed = [];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_drag_moves_the_line_at_once_and_is_kept_when_it_ends(bool onRight) => Window.Run(() =>
    {
        var side = Side(onRight);

        side.Drag(320, dropped: false);
        Assert.Equal((320, 320), (_room.Width, _inside.Width));
        Assert.Empty(_saved);

        side.Drag(330, dropped: true);
        Assert.Equal(330, side.Width);
        Assert.Equal([false], _placed);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Past_the_edge_the_panel_folds_and_keeps_its_width_for_later(bool onRight) => Window.Run(() =>
    {
        var side = Side(onRight);
        var folded = 0;
        side.Folded += () => folded++;
        side.Drag(320, dropped: true);

        side.Drag(300, dropped: false);
        side.Drag(60, dropped: false);
        Assert.Equal((0, 300), (_room.Width, _inside.Width));

        side.Drag(60, dropped: true);
        Assert.Equal((1, 320), (folded, side.Width));
    });

    [Fact]
    public void A_double_click_on_the_line_gives_the_default_back() => Window.Run(() =>
    {
        var side = Side(onRight: false);
        side.Drag(400, dropped: true);

        side.Reset();

        Assert.Equal(PaneWidths.Default(Pane.Sessions), side.Width);
        Assert.Equal([false, true], _placed);
    });

    [Fact]
    public void A_folded_panel_has_no_room_and_its_inside_is_cut_not_squeezed() => Window.Run(() =>
    {
        Side(onRight: false).Stand(252, slide: false, folded: true);

        Assert.Equal((0, 252), (_room.Width, _inside.Width));
    });

    private SidePane Side(bool onRight)
    {
        (_room, _inside) = (new Border(), new Border());
        var memory = new PaneMemory(save: (pane, width) => _saved[pane] = width);
        return new SidePane(onRight ? Pane.Plan : Pane.Sessions, onRight, _room, _inside, () => memory, () => 1200, _placed.Add);
    }
}
