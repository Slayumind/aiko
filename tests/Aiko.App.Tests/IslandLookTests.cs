using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// How the island is drawn (Keyline 1.0): a body with its free corners cut, the face in the middle of it, and the marks
/// of the sessions after the face.
public sealed class IslandLookTests
{
    [Theory]
    [InlineData(ScreenEdge.Top)]
    [InlineData(ScreenEdge.Bottom)]
    [InlineData(ScreenEdge.Left)]
    [InlineData(ScreenEdge.Right)]
    public void The_free_corners_of_the_island_are_cut_and_the_ones_at_the_screen_are_whole(ScreenEdge edge) => Window.Run(() =>
    {
        var island = new IslandPanel();
        island.StandAt(edge);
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

    /// Alone, the face stands in a square at every edge, whole and in the middle of it.
    [Theory]
    [InlineData(ScreenEdge.Top, 34)]
    [InlineData(ScreenEdge.Bottom, 34)]
    [InlineData(ScreenEdge.Left, 38)]
    [InlineData(ScreenEdge.Right, 38)]
    public void The_face_alone_stands_in_a_square(ScreenEdge edge, double side) => Window.Run(() =>
    {
        foreach (var docked in new[] { true, false })
        {
            var island = new IslandPanel();
            island.StandAt(edge, docked);
            Window.Laid(island);
            Assert.Equal(new Size(side, side), island.DesiredSize);

            var face = Window.All<FaceView>(island).Single();
            Assert.Equal(new Point((side - 18) / 2, (side - 18) / 2), face.TranslatePoint(default, island));
        }
    });

    /// No limit is on the island (D-673): only the face, and the signs of the sessions with numbers.
    [Fact]
    public void The_island_has_the_face_and_the_numbers_of_the_sessions() => Window.Run(() =>
    {
        var island = new IslandPanel();
        island.StandAt(ScreenEdge.Top);
        Window.Laid(island);
        var alone = island.DesiredSize.Width;

        island.ShowSessions(new SessionCounts(Working: 3, Waiting: 2, Done: 0, Stopped: 0, FirstWaiting: "a"));
        Window.Laid(island);

        Assert.Equal(["2", "3"], Window.All<TextBlock>(island).Select(text => text.Text).Where(text => int.TryParse(text, out _)));
        Assert.True(island.DesiredSize.Width > alone);

        island.ShowSessions(SessionCounts.None);
        island.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Assert.Equal(alone, island.DesiredSize.Width);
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
        panel.ShowLimits([]);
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
