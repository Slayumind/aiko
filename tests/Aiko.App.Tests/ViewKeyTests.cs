using Aiko.Core;

namespace Aiko.App.Tests;

/// The key a part of the window is drawn from (D-566): the same content gives the same key, so the
/// part is not made anew.
public class ViewKeyTests
{
    [Fact]
    public void A_dictionary_is_written_by_what_it_holds()
    {
        var first = new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 };
        var second = new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 };

        Assert.Equal(ViewKey.Of(first), ViewKey.Of(first));
        Assert.Equal(ViewKey.Of(first), ViewKey.Of(second));
        Assert.NotEqual(ViewKey.Of(first), ViewKey.Of(new Dictionary<string, int> { ["a"] = 1, ["b"] = 3 }));
    }

    [Fact]
    public void A_description_of_an_agent_gives_the_same_key_each_time()
    {
        // Its tools are a dictionary: once each pair was written by who it was, and the list of the
        // window was made anew on every draw.
        Assert.Equal(ViewKey.Of(AgentCatalog.All), ViewKey.Of(AgentCatalog.All));
    }

    [Fact]
    public void A_plain_struct_is_written_by_what_it_holds()
    {
        Assert.Equal(ViewKey.Of(new Spot(1, 2)), ViewKey.Of(new Spot(1, 2)));
        Assert.NotEqual(ViewKey.Of(new Spot(1, 2)), ViewKey.Of(new Spot(1, 3)));
    }

    private readonly struct Spot(int x, int y)
    {
        public int X { get; } = x;

        public int Y { get; } = y;
    }
}
