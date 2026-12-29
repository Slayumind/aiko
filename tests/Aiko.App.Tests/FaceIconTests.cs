using System.Runtime.Versioning;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Terminal;
using Windows.Win32;
using Windows.Win32.UI.Shell;

namespace Aiko.App.Tests;

/// The face as the icon of the tray and of the taskbar button (D-673): it brings no ground, so it has to
/// be seen on a dark and on a light taskbar by itself.
[SupportedOSPlatform("windows10.0.17763")]
public sealed class FaceIconTests
{
    /// The contrast WCAG asks of a graphic.
    private const double Least = 3;

    private static readonly int[] Sizes = [16, 20, 24, 32, 40, 48];

    public static TheoryData<AikoFace> Faces => [.. Enum.GetValues<AikoFace>()];

    [Theory]
    [MemberData(nameof(Faces))]
    public void The_corners_are_clear_and_the_head_is_whole(AikoFace face) => Window.Run(() =>
    {
        foreach (var size in Sizes)
        {
            var pixels = Icon(size, FaceBlend.Whole(face));
            // The signs stand on the right, so the left corners are free in every face.
            Assert.Equal(0, pixels[0, 0].A);
            Assert.Equal(0, pixels[0, size - 1].A);
            Assert.Equal(255, pixels[size / 2, size / 2].A);
        }
    });

    /// On a dark taskbar the white head is seen, on a light one its black line.
    [Fact]
    public void The_head_stands_out_on_both_taskbars() => Window.Run(() =>
    {
        foreach (var size in Sizes)
        {
            var pixels = Icon(size, FaceBlend.Whole(AikoFace.Fresh));
            var row = Enumerable.Range(0, size).Select(x => pixels[x, size / 2]).ToList();
            foreach (var bar in new[] { Color.FromRgb(0x20, 0x20, 0x20), Color.FromRgb(0xF2, 0xF2, 0xF2) })
            {
                var best = row.Max(pixel => Contrast(Over(pixel, bar), bar));
                Assert.True(best >= Least, $"{size} px on {bar}: {best:0.00}");
            }
        }
    });

    /// The faces are told apart by their features, so in the smallest size too no two are the same.
    [Fact]
    public void No_two_faces_look_the_same_in_the_tray() => Window.Run(() =>
    {
        var icons = Enum.GetValues<AikoFace>().Select(face => Icon(16, FaceBlend.Whole(face)).Cast<Color>().ToList()).ToList();
        for (var one = 0; one < icons.Count; one++)
        {
            for (var other = one + 1; other < icons.Count; other++)
            {
                var differ = icons[one].Zip(icons[other]).Count(pair => Contrast(pair.First, pair.Second) >= 1.5);
                Assert.True(differ >= 6, $"{(AikoFace)one} and {(AikoFace)other}: {differ} pixels");
            }
        }
    });

    /// On the way from one face to another the head never grows pale.
    [Fact]
    public void The_head_stays_whole_on_the_way_to_another_face() => Window.Run(() =>
    {
        var calm = Icon(32, FaceBlend.Whole(AikoFace.Fresh));
        foreach (var blend in TrayFaceMotion.Frames(FaceBlend.Whole(AikoFace.Fresh).Toward(AikoFace.Done)))
        {
            var pixels = Icon(32, blend);
            // The forehead: no face has a feature there in a small size.
            for (var y = 0; y < 8; y++)
            {
                Assert.Equal(calm[16, y], pixels[16, y]);
            }
        }
    });

    [Fact]
    public void Another_face_reaches_the_tray_and_the_same_one_does_not() => Window.Run(() =>
    {
        var told = new List<NOTIFY_ICON_MESSAGE>();
        using var tray = new TrayIcon(Dispatcher.CurrentDispatcher, () => "42 %", (message, _) => told.Add(message));
        tray.Open();

        // Before the icon is there the face is only kept, with no way to it.
        tray.ShowFace(AikoFace.Tired);
        Assert.Empty(told);
        Assert.Equal(AikoFace.Tired, tray.Face);

        tray.Add();
        told.Clear();
        tray.ShowFace(AikoFace.Tired);
        tray.Update();
        Assert.Empty(told);

        tray.ShowFace(AikoFace.Done);
        Assert.Equal([NOTIFY_ICON_MESSAGE.NIM_MODIFY], told);
    });

    /// A new theme of Windows changes nothing on the icon, which has no ground of its own.
    [Fact]
    public void A_message_of_Windows_with_nothing_new_draws_nothing() => Window.Run(() =>
    {
        var told = new List<NOTIFY_ICON_MESSAGE>();
        using var tray = new TrayIcon(Dispatcher.CurrentDispatcher, () => "42 %", (message, _) => told.Add(message));
        tray.Open();
        tray.Add();
        told.Clear();

        // The way Windows sends it: this message cannot be posted.
        PInvoke.SendMessage(tray.Window, PInvoke.WM_SETTINGCHANGE, 0, 0);
        Assert.Empty(told);
    });

    private static Color[,] Icon(int size, FaceBlend blend) => TrayCountTests.Pixels(FaceIcon.RenderPng(size, blend), size);

    private static Color Over(Color top, Color under)
    {
        byte Mix(byte over, byte below) => (byte)Math.Round(((over * top.A) + (below * (255 - top.A))) / 255.0);
        return Color.FromRgb(Mix(top.R, under.R), Mix(top.G, under.G), Mix(top.B, under.B));
    }

    private static double Contrast(Color one, Color other)
    {
        var (first, second) = (Light(one), Light(other));
        return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
    }

    private static double Light(Color colour)
    {
        static double Line(byte part) => part / 255.0 is var share && share <= 0.03928 ? share / 12.92 : Math.Pow((share + 0.055) / 1.055, 2.4);
        return (0.2126 * Line(colour.R)) + (0.7152 * Line(colour.G)) + (0.0722 * Line(colour.B));
    }
}
