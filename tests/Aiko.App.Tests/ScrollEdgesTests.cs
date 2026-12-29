namespace Aiko.App.Tests;

public sealed class ScrollEdgesTests
{
    /// A line stands on an edge only while something is hidden past it; a pixel of slack is not more.
    [Theory]
    [InlineData(0, 300, 300, false, false)]
    [InlineData(0, 300, 600, false, true)]
    [InlineData(150, 300, 600, true, true)]
    [InlineData(300, 300, 600, true, false)]
    [InlineData(0.5, 300, 300.5, false, false)]
    public void An_edge_shows_while_something_is_hidden_past_it(double offset, double viewport, double extent, bool start, bool end) =>
        Assert.Equal((start, end), ScrollEdges.More(offset, viewport, extent));
}
