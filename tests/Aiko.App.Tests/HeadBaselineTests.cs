using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Aiko.App.Tests;

/// The room under the baseline of a head is the room the head really draws there: the lowest ink
/// of a letter that sits on the baseline ends that far over the bottom of the head.
public sealed class HeadBaselineTests
{
    [Fact]
    public void The_room_under_the_baseline_is_where_the_letters_stand() => Window.Run(() =>
    {
        var head = Window.Laid(new Head { Text = "Сегодня", Small = true }, 600);
        var picture = new RenderTargetBitmap((int)Math.Ceiling(head.DesiredSize.Width), (int)Math.Ceiling(head.DesiredSize.Height), 96, 96, PixelFormats.Pbgra32);
        picture.Render(head);
        var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
        picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);

        // The lowest row with ink: «СЕГОДНЯ» has a descender only in Д, so take the row most letters end on.
        var counts = Enumerable.Range(0, picture.PixelHeight)
            .Select(y => Enumerable.Range(0, picture.PixelWidth).Count(x => pixels[(y * picture.PixelWidth + x) * 4 + 3] > 128))
            .ToList();
        var baselineRow = Enumerable.Range(0, counts.Count).Last(y => counts[y] > counts.Max() / 3);
        var drawnBelow = head.DesiredSize.Height - (baselineRow + 1);

        Assert.InRange(head.BelowBaseline, drawnBelow - 1.5, drawnBelow + 1.5);
    });
}
