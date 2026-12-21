using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// The tray icon while somebody waits (Keyline, the count chip): the number takes the whole icon, a
/// flat square in the colour of the most important state, with no rings around it; with nobody
/// waiting the rings come back.
public sealed class TrayCountTests
{
    [Theory]
    [InlineData(BadgeKind.Stopped, "Destructive")]
    [InlineData(BadgeKind.Waiting, "Caution")]
    [InlineData(BadgeKind.Done, "Positive")]
    public void The_number_fills_the_icon_in_the_colour_of_its_state(BadgeKind kind, string token) => Window.Run(() =>
    {
        foreach (var size in new[] { 16, 20, 24, 32 })
        {
            var pixels = Pixels(RingIcon.RenderPng(size, null, null, badge: new SessionBadge(kind, 3)), size);
            var tone = ((SolidColorBrush)Tokens.Brush(token)).Color;
            foreach (var (x, y) in new[] { (0, 0), (size - 1, 0), (0, size - 1), (size - 1, size - 1) })
            {
                Assert.Equal(tone, pixels[x, y]);
            }
        }
    });

    [Fact]
    public void With_nobody_waiting_the_corner_stays_clear() => Window.Run(() =>
    {
        var pixels = Pixels(RingIcon.RenderPng(16, null, null, badge: SessionBadge.None), 16);
        Assert.Equal(0, pixels[0, 0].A);
    });

    private static Color[,] Pixels(byte[] png, int size)
    {
        using var stream = new MemoryStream(png);
        var frame = new FormatConvertedBitmap(BitmapFrame.Create(stream), PixelFormats.Bgra32, null, 0);
        var bytes = new byte[size * size * 4];
        frame.CopyPixels(bytes, size * 4, 0);
        var colours = new Color[size, size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var at = ((y * size) + x) * 4;
                colours[x, y] = Color.FromArgb(bytes[at + 3], bytes[at + 2], bytes[at + 1], bytes[at]);
            }
        }

        return colours;
    }

    [Fact]
    public void The_taskbar_chip_is_a_flat_square_in_the_colour_of_its_state() => Window.Run(() =>
    {
        var overlay = BadgeDrawing.Render(16, new SessionBadge(BadgeKind.Waiting, 3))!;
        var bytes = new byte[16 * 16 * 4];
        new FormatConvertedBitmap(overlay, PixelFormats.Bgra32, null, 0).CopyPixels(bytes, 16 * 4, 0);
        var corner = Color.FromArgb(bytes[3], bytes[2], bytes[1], bytes[0]);
        Assert.Equal(((SolidColorBrush)Tokens.Brush("Caution")).Color, corner);
    });

    [Fact]
    public void On_the_button_the_chip_stands_square_in_the_corner_over_the_picture() => Window.Run(() =>
    {
        var pixels = Pixels(RingIcon.RenderPng(32, null, null, badge: new SessionBadge(BadgeKind.Stopped, 2), plate: true), 32);
        Assert.Equal(((SolidColorBrush)Tokens.Brush("Destructive")).Color, pixels[31, 0]);
    });
}
