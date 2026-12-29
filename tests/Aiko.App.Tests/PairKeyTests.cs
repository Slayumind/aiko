using System.Windows.Input;
using Aiko.Core.Series;

namespace Aiko.App.Tests;

public sealed class PairKeyTests
{
    [Fact]
    public void A_held_pair_answers_to_the_key_without_its_seconds()
    {
        Assert.NotEqual("Space", KeyPairs.HoldToClose.Key);
        Assert.Equal((Key.Space, ModifierKeys.None), InputKeys.KeyOf(KeyPairs.HoldToClose));
        Assert.Equal((Key.Escape, ModifierKeys.None), InputKeys.KeyOf(KeyPairs.Cancel));
    }
}
