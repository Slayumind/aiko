using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// How the island is drawn (Keyline 1.0): a body with its free corners cut, rings with flat ends, and an empty place
/// where a number is not known.
public sealed class IslandLookTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 14, 12, 0, 0, TimeSpan.Zero);

    private static CardState Card(string environment, int? percent) => CardState.From(
        percent is { } value
            ? new LimitSnapshot(environment, LimitSource.StatusLine, Now, [new LimitWindow(LimitKind.FiveHour, value, Now.AddHours(3))])
            : LimitSnapshot.NoData(environment),
        Now);

    [Theory]
    [InlineData(ScreenEdge.Top)]
    [InlineData(ScreenEdge.Bottom)]
    [InlineData(ScreenEdge.Left)]
    [InlineData(ScreenEdge.Right)]
    public void The_free_corners_of_the_island_are_cut_and_the_ones_at_the_screen_are_whole(ScreenEdge edge) => Window.Run(() =>
    {
        var island = new IslandPanel();
        island.Show([Card("Main", 42)], edge);
        var picture = Drawn(Window.Laid(island));

        var (right, bottom) = (picture.PixelWidth - 1, picture.PixelHeight - 1);
        foreach (var (x, y) in new[] { (0, 0), (right, 0), (0, bottom), (right, bottom) })
        {
            var atScreen = edge switch
            {
                ScreenEdge.Top => y == 0,
                ScreenEdge.Bottom => y == bottom,
                ScreenEdge.Left => x == 0,
                _ => x == right,
            };
            Assert.True(Pixel(picture, x, y).A > 0 == atScreen, $"the corner at {x},{y} on the {edge} edge");
        }
    });

    [Fact]
    public void An_environment_with_no_numbers_leaves_the_place_of_the_percent_empty() => Window.Run(() =>
    {
        var island = new IslandPanel();
        island.Show([Card("Main", null), Card("Work", 0)], ScreenEdge.Top);
        island.Unfold(true, animate: false);

        var words = Window.All<TextBlock>(Window.Laid(island)).Select(text => text.Text).ToList();
        Assert.Equal(["M", "W", "0%"], words);
    });

    [Fact]
    public void The_arc_of_a_ring_has_flat_ends() => Window.Run(() =>
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            RingDrawing.Draw(context, new Point(50, 50), 40, 16, 25, LimitTone.Normal);
        }

        var picture = new RenderTargetBitmap(100, 100, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);

        // The arc goes from the top to the right. A round end would reach past the top to the left.
        Assert.True(Pixel(picture, 53, 10).A == 255, "the arc starts at the top");
        Assert.True(Pixel(picture, 46, 10).A < 255, "the arc reaches back past the top");
    });

    /// The slot has the shape of the island: the side at the screen is open, a free side is whole, and
    /// its line goes on along the cut of 8 and stops there.
    [Theory]
    [InlineData(ScreenEdge.Top, true, true, false, true)]
    [InlineData(ScreenEdge.Bottom, true, true, true, false)]
    [InlineData(ScreenEdge.Left, false, true, true, true)]
    [InlineData(ScreenEdge.Right, true, false, true, true)]
    public void The_slot_is_open_at_the_screen(ScreenEdge edge, bool left, bool right, bool top, bool bottom) => Window.Run(() =>
    {
        var contour = IslandSlot.Contour(edge);
        (contour.Width, contour.Height) = (100, 40);
        var picture = Drawn(Window.Laid(contour));
        // On a scaled screen a line of one pixel covers a part of a pixel here, still far over Scrim.
        var ground = ((SolidColorBrush)Tokens.Brush("Scrim")).Color.A;
        bool Line(int x, int y) => Pixel(picture, x, y).A > ground + 30;

        Assert.Equal(left, Line(0, 20));
        Assert.Equal(right, Line(99, 20));
        Assert.Equal(top && left, Line(4, 4));
        Assert.Equal(top && right, Line(95, 4));
        Assert.Equal(bottom && left, Line(4, 35));
        Assert.Equal(bottom && right, Line(95, 35));
        Assert.False(Line(50, 0) || Line(50, 39), "the middle of a long side is open");
        Assert.Equal(ground, Pixel(picture, 50, 20).A);
    });

    /// The marks are signs and numbers; the tip says them in words, also when they change alone.
    [Fact]
    public void The_tip_of_the_island_says_who_waits() => Window.Run(() =>
    {
        var panel = new IslandPanel();
        panel.Show([], ScreenEdge.Top);
        Assert.Equal("Aiko", panel.ToolTip);

        var sessions = new SessionCounts(Working: 1, Waiting: 2, Done: 0, Stopped: 0, FirstWaiting: "a");
        panel.ShowSessions(sessions);
        Assert.Equal(TrayText.Tooltip([], sessions), panel.ToolTip);
        Assert.NotEqual("Aiko", panel.ToolTip);
    });

    /// The snap of a landing moves the window along its edge and leaves it exactly in its place. The
    /// window has a handle and is never shown.
    [Theory]
    [InlineData(ScreenEdge.Top)]
    [InlineData(ScreenEdge.Bottom)]
    [InlineData(ScreenEdge.Left)]
    [InlineData(ScreenEdge.Right)]
    public void A_landed_island_ends_exactly_in_its_place(ScreenEdge edge)
    {
        var position = new IslandPosition(edge, 0.5);
        IslandWindow island = null!;
        (double Left, double Top) first = default, last = default, place = default;
        Window.Run(() =>
        {
            island = new IslandWindow();
            _ = new System.Windows.Interop.WindowInteropHelper(island).EnsureHandle();
            island.LandAt(position);
            first = (island.Left, island.Top);
        });

        // The snap has one move, back to the place. On a busy machine it comes late.
        SpinWait.SpinUntil(() =>
        {
            Thread.Sleep(20);
            Window.Run(() => last = (island.Left, island.Top));
            return Math.Abs(last.Left - first.Left) + Math.Abs(last.Top - first.Top) > 1;
        }, Motion.IsOn ? TimeSpan.FromSeconds(5) : TimeSpan.Zero);
        Window.Run(() =>
        {
            last = (island.Left, island.Top);
            island.PlaceAt(position, log: false);
            place = (island.Left, island.Top);
            island.Close();
        });

        // The window gives its place back from whole pixels, so the last digits differ.
        Assert.Equal(place.Left, last.Left, 3);
        Assert.Equal(place.Top, last.Top, 3);
        if (Motion.IsOn)
        {
            var along = edge is ScreenEdge.Top or ScreenEdge.Bottom;
            Assert.Equal(along ? 6 : 0, Math.Abs(first.Left - place.Left), 3);
            Assert.Equal(along ? 0 : 6, Math.Abs(first.Top - place.Top), 3);
        }
    }

    private static RenderTargetBitmap Drawn(FrameworkElement element)
    {
        var picture = new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth), (int)Math.Ceiling(element.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        picture.Render(element);
        return picture;
    }

    private static Color Pixel(BitmapSource picture, int x, int y)
    {
        var pixel = new byte[4];
        picture.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
        return Color.FromArgb(pixel[3], pixel[2], pixel[1], pixel[0]);
    }
}
