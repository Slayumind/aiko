using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Aiko.App.Tests;

/// Where a head really draws, on every size the product has: the capitals end on the baseline,
/// height − BelowBaseline from the top, and their ink stays inside the head. The head is drawn
/// into a picture larger than itself, so ink outside its bounds is seen and not cut away.
public sealed class HeadBaselineTests
{
    /// Room around the head in the picture, so ink past its bounds shows.
    private const int Margin = 40;

    /// Capitals with no tail below the baseline: Д, Щ, Ц and Q have one and would hide the line.
    private const string Capitals = "НЕНЕ HEAD";

    public static TheoryData<bool, double> Sizes => new()
    {
        { true, 1000 },   // the small head of a panel, a column or the Dashboard: 28
        { false, 1000 },  // the head of a screen in a wide window: 44
        { false, 748 },   // the head of a screen in a window of 748: 38
        { false, 320 },   // the head of a screen in the narrowest window: 28
    };

    [Theory]
    [MemberData(nameof(Sizes))]
    public void The_capitals_end_on_the_baseline_inside_the_head(bool small, double windowWidth) => Window.Run(() =>
    {
        var head = new Head { Text = Capitals, Small = small };
        var window = new System.Windows.Window
        {
            Width = windowWidth,
            Height = 300,
            Left = -20000,
            Top = -20000,
            WindowStyle = WindowStyle.None,
            ShowInTaskbar = false,
            ShowActivated = false,
            Content = new System.Windows.Controls.StackPanel { Children = { head } },
        };
        try
        {
            window.Show();
            window.UpdateLayout();
            Assert.Equal(Head.SizeFor(windowWidth, small) * Tokens.Get<double>("HeadShare"), head.ActualHeight, 1);

            var (top, bottom) = Ink(head);
            var baseline = head.ActualHeight - head.BelowBaseline;
            Assert.True(Math.Abs(bottom - baseline) <= 1, $"the capitals end at {bottom}, the baseline is at {baseline}");
            Assert.True(top >= 0 && bottom <= head.ActualHeight, $"ink from {top} to {bottom}, the head is {head.ActualHeight} high");
        }
        finally
        {
            window.Close();
        }
    });

    /// The first row with ink and the row under the last one, in the coordinates of the head.
    private static (double Top, int Bottom) Ink(Head head)
    {
        var width = (int)Math.Ceiling(head.ActualWidth) + (2 * Margin);
        var height = (int)Math.Ceiling(head.ActualHeight) + (2 * Margin);
        var area = new Rect(-Margin, -Margin, width, height);
        var host = new DrawingVisual();
        using (var context = host.RenderOpen())
        {
            context.PushTransform(new TranslateTransform(Margin, Margin));
            var brush = new VisualBrush(head)
            {
                Stretch = Stretch.Fill,
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = area,
                ViewportUnits = BrushMappingMode.Absolute,
                Viewport = area,
            };
            context.DrawRectangle(brush, null, area);
        }

        var picture = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        picture.Render(host);
        var pixels = new byte[width * height * 4];
        picture.CopyPixels(pixels, width * 4, 0);
        var rows = Enumerable.Range(0, height).Where(y => Enumerable.Range(0, width).Any(x => pixels[((y * width) + x) * 4 + 3] > 128)).ToList();
        return (rows[0] - Margin, rows[^1] + 1 - Margin);
    }
}
