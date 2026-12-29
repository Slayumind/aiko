using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Aiko.Core.Series;

namespace Aiko.App.Tests;

/// The gaps of a flat bar are read from its pixels: one width in the whole bar, at every scale of the
/// screen, also between two decks and between the free places of the norm.
public sealed class FlatBarTests
{
    [Theory]
    [InlineData(1.0, 2)]
    [InlineData(1.25, 3)]
    [InlineData(1.5, 3)]
    [InlineData(1.75, 4)]
    [InlineData(2.0, 4)]
    public void Every_gap_of_a_bar_has_one_width(double scale, int gap) => Window.Run(() =>
    {
        foreach (var width in new[] { 371.0, 372.3, 373.5 })
        {
            foreach (var left in new[] { 0, 0.25, 0.5 })
            {
                foreach (var (cards, free) in new[] { (39, 0), (1, 19), (10, 0) })
                {
                    var gaps = Gaps(width, left, scale, cards, free);
                    Assert.Equal(cards + free - 1, gaps.Count);
                    Assert.All(gaps, found => Assert.Equal(gap, found));
                }
            }
        }
    });

    /// The dark runs between the first and the last division, in pixels of the screen.
    private static List<int> Gaps(double width, double left, double scale, int cards, int free)
    {
        var bar = new FlatBar { Width = width, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(left, 0, 0, 0) };
        bar.Show([
            .. Enumerable.Range(0, cards).Select(at => new FlatDivision(Brushes.White, StepBars.Levels - 1, Group: "deck " + (at / 4))),
            .. Enumerable.Range(0, free).Select(_ => FlatBar.Free()),
        ]);
        // The scale stands inside the root: the grid of pixels reads what lies between it and the bar.
        var zoomed = new Grid { Children = { bar }, LayoutTransform = new ScaleTransform(scale, scale) };
        var screen = new Grid { Children = { zoomed } };
        VisualTreeHelper.SetRootDpi(screen, new DpiScale(1, 1));
        var size = new Size(Math.Ceiling((width + left) * scale) + 2, Math.Ceiling(FlatBar.Thick * scale));
        screen.Measure(size);
        screen.Arrange(new Rect(size));
        screen.UpdateLayout();
        // The first drawing comes before the parents stand in their places; a window draws again then.
        bar.InvalidateVisual();
        screen.UpdateLayout();
        var picture = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        picture.Render(screen);

        var row = new uint[picture.PixelWidth];
        picture.CopyPixels(new Int32Rect(0, picture.PixelHeight / 2, picture.PixelWidth, 1), row, picture.PixelWidth * 4, 0);
        var gaps = new List<int>();
        var last = -1;
        for (var x = 0; x < row.Length; x++)
        {
            if (row[x] == 0)
            {
                continue;
            }

            if (last >= 0 && x - last > 1)
            {
                gaps.Add(x - last - 1);
            }

            last = x;
        }

        return gaps;
    }
}
