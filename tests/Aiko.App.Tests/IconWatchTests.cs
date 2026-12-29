using Aiko.Checks;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// The check of the taskbar button (--try-shell) asks for what the button promises: an icon lives a few
/// seconds after a newer one took its place, and not longer.
public sealed class IconWatchTests
{
    private static readonly TimeSpan Lives = TimeSpan.FromSeconds(3);

    [Theory]
    [InlineData(30)]
    [InlineData(90)]
    [InlineData(400)]
    public void A_slow_walk_over_a_button_that_keeps_its_word_is_fine(int step)
    {
        var button = new Button(Lives);

        Assert.True(button.Walk(step).AllLived);
        Assert.Equal(50, button.Watch.Seen);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(400)]
    public void A_button_that_destroys_an_icon_too_early_is_caught(int step) =>
        Assert.False(new Button(TimeSpan.FromMilliseconds(step)).Walk(step).AllLived);

    /// A button that takes a new icon at every look, and destroys the old ones by its own rule.
    private sealed class Button
    {
        private readonly ReplacedIcons<IntPtr> _given;
        private readonly HashSet<IntPtr> _alive = [];

        public Button(TimeSpan keeps)
        {
            _given = new ReplacedIcons<IntPtr>(keeps);
            Watch = new IconWatch(_alive.Contains, Lives);
        }

        public IconWatch Watch { get; }

        public IconWatch Walk(int step)
        {
            for (var look = 1; look <= 50; look++)
            {
                _alive.Add(look);
                _alive.ExceptWith(_given.Give(look, look * step));
                Watch.Look(look, look * step);
            }

            return Watch;
        }
    }
}
