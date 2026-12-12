using Aiko.Core.Terminal;

namespace Aiko.Core.Tests.Terminal;

/// The whole window of the first run on its screen, also when the screen shrinks (D-616).
public class WindowPlaceInsideTests
{
    private static readonly ScreenArea Screen = new(0, 0, 1000, 700);

    [Theory]
    [InlineData(100, 50, 800, 600, 100, 50, 800, 600)]
    [InlineData(400, 300, 800, 600, 200, 100, 800, 600)]
    [InlineData(-50, 20, 1100, 760, 0, 0, 1000, 700)]
    public void The_window_stands_whole_on_its_screen(
        double left, double top, double width, double height, double wantLeft, double wantTop, double wantWidth, double wantHeight) =>
        Assert.Equal(
            new WindowPlace(wantLeft, wantTop, wantWidth, wantHeight, false),
            WindowPlace.Inside(new WindowPlace(left, top, width, height, false), [Screen]));

    [Fact]
    public void A_window_on_the_second_screen_stays_there()
    {
        var place = new WindowPlace(1100, 10, 600, 400, false);

        Assert.Equal(place, WindowPlace.Inside(place, [Screen, new ScreenArea(1000, 0, 1000, 700)]));
    }
}
