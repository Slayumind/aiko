using System.Runtime.Versioning;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.Core;
using Windows.Win32;
using Windows.Win32.UI.Shell;

namespace Aiko.App.Tests;

/// The tray icon has to be read on a dark and on a light taskbar.
[SupportedOSPlatform("windows10.0.17763")]
public sealed class TrayGroundTests
{
    /// The contrast WCAG asks of a graphic.
    private const double Least = 3;

    private static readonly int[] Sizes = [16, 20, 24, 32];

    public static TheoryData<bool, int, LimitTone> Limits()
    {
        var data = new TheoryData<bool, int, LimitTone>();
        foreach (var light in new[] { false, true })
        {
            data.Add(light, 42, LimitTone.Normal);
            data.Add(light, 82, LimitTone.Caution);
            data.Add(light, 95, LimitTone.Critical);
            data.Add(light, 100, LimitTone.Critical);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Limits))]
    public void The_arc_and_the_dot_stand_out_from_their_ground(bool light, int percent, LimitTone tone) => Window.Run(() =>
    {
        foreach (var size in Sizes)
        {
            var row = Row(percent, tone);
            var icon = OnTaskbar(light, size, row, row);

            // The middle of the arc, half of its share round the clock from the top.
            var angle = percent / 100.0 * Math.PI;
            var arc = Contrast(icon, size, 8 + (5.8 * Math.Sin(angle)), 8 - (5.8 * Math.Cos(angle)));
            var dot = Contrast(icon, size, 8, 8);
            Assert.True(arc >= Least, $"the arc of {percent} % at {size} px: {arc:0.00}");
            Assert.True(dot >= Least, $"the dot of {percent} % at {size} px: {dot:0.00}");
        }
    });

    [Fact]
    public void An_icon_with_no_numbers_is_quieter_than_one_with_them() => Window.Run(() =>
    {
        foreach (var light in new[] { false, true })
        {
            var empty = Contrast(OnTaskbar(light, 32, null, null), 32, 8 + 5.8, 8);
            var known = Contrast(OnTaskbar(light, 32, Row(42, LimitTone.Normal), null), 32, 8 + 5.8, 8);
            Assert.True(empty < known, $"light {light}: {empty:0.00} against {known:0.00}");
        }
    });

    [Fact]
    public void The_plate_is_a_whole_square_on_a_light_taskbar_only() => Window.Run(() =>
    {
        var ground = Tokens.Colour("BackgroundColor");
        foreach (var size in Sizes)
        {
            var light = TrayCountTests.Pixels(Tray(true, size, null, null), size);
            var dark = TrayCountTests.Pixels(Tray(false, size, null, null), size);
            for (var at = 0; at < size; at++)
            {
                foreach (var (x, y) in new[] { (at, 0), (at, size - 1), (0, at), (size - 1, at) })
                {
                    Assert.Equal(ground, light[x, y]);
                    Assert.Equal(0, dark[x, y].A);
                }
            }
        }
    });

    [Fact]
    public void The_plate_of_the_taskbar_button_is_a_whole_square() => Window.Run(() =>
    {
        var pixels = TrayCountTests.Pixels(RingIcon.RenderPng(32, null, null, plate: IconPlate.Button), 32);
        Assert.All(new[] { (0, 0), (31, 0), (0, 31), (31, 31) }, corner => Assert.Equal(Tokens.Colour("BackgroundColor"), pixels[corner.Item1, corner.Item2]));
    });

    [Fact]
    public void A_new_theme_of_Windows_draws_the_icon_again() => Window.Run(() =>
    {
        var light = false;
        var told = new List<NOTIFY_ICON_MESSAGE>();
        using var tray = new TrayIcon(Dispatcher.CurrentDispatcher, () => (Row(42, LimitTone.Normal), null), () => "42 %", () => light, (message, _) => told.Add(message));
        tray.Open();
        tray.Add();
        told.Clear();

        // The way Windows sends it: this message cannot be posted.
        void Hear() => PInvoke.SendMessage(tray.Window, PInvoke.WM_SETTINGCHANGE, 0, 0);

        Hear();
        Assert.Empty(told);

        light = true;
        Hear();
        Assert.Equal([NOTIFY_ICON_MESSAGE.NIM_MODIFY], told);
    });

    private static CardRow Row(int percent, LimitTone tone) =>
        new(LimitKind.FiveHour, percent, tone, false, ResetCountdown.Reset, default);

    private static byte[] Tray(bool light, int size, CardRow? ring, CardRow? dot) =>
        RingIcon.RenderPng(size, ring, dot, plate: RingIcon.TrayPlate(light));

    /// The icon as it is seen, over a taskbar of Windows 11.
    private static Color[,] OnTaskbar(bool light, int size, CardRow? ring, CardRow? dot)
    {
        var bar = light ? Color.FromRgb(0xF2, 0xF2, 0xF2) : Color.FromRgb(0x20, 0x20, 0x20);
        var pixels = TrayCountTests.Pixels(Tray(light, size, ring, dot), size);
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var over = pixels[x, y];
                byte Mix(byte top, byte under) => (byte)Math.Round(((top * over.A) + (under * (255 - over.A))) / 255.0);
                pixels[x, y] = Color.FromRgb(Mix(over.R, bar.R), Mix(over.G, bar.G), Mix(over.B, bar.B));
            }
        }

        return pixels;
    }

    /// The contrast of a point on the 16 unit grid with the corner of the icon. A thin line rarely
    /// falls on whole pixels, so the clearest one next to the point speaks for it.
    private static double Contrast(Color[,] icon, int size, double x, double y)
    {
        var scale = size / 16.0;
        var ground = Light(icon[0, 0]);
        var best = 1.0;
        foreach (var (dx, dy) in new[] { (0.0, 0.0), (-0.5, 0), (0.5, 0), (0, -0.5), (0, 0.5) })
        {
            var point = Light(icon[(int)((x * scale) + dx), (int)((y * scale) + dy)]);
            best = Math.Max(best, (Math.Max(point, ground) + 0.05) / (Math.Min(point, ground) + 0.05));
        }

        return best;
    }

    private static double Light(Color colour)
    {
        static double Line(byte part) => part / 255.0 is var share && share <= 0.03928 ? share / 12.92 : Math.Pow((share + 0.055) / 1.055, 2.4);
        return (0.2126 * Line(colour.R)) + (0.7152 * Line(colour.G)) + (0.0722 * Line(colour.B));
    }
}
