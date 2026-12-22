using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.Checks;

/// Draws every tray icon state into one picture, so the icon can be looked at without digging it
/// out of the Windows overflow area. Started with --snapshot-icon.
static class IconSheet
{
    private const int Cell = 132;

    private static readonly Color Dark = Color.FromRgb(0x0A, 0x0A, 0x0A);
    private static readonly Color Light = Color.FromRgb(0xF2, 0xF2, 0xF2);

    public static void Write(string path)
    {
        (string Name, CardRow? Ring, CardRow? Dot)[] states =
        [
            ("no data", null, null),
            ("42 alone", Row(42, LimitTone.Normal), null),
            ("42 and 82", Row(42, LimitTone.Normal), Row(82, LimitTone.Caution)),
            ("82 and 95", Row(82, LimitTone.Caution), Row(95, LimitTone.Critical)),
            ("95 and stale", Row(95, LimitTone.Critical), Row(30, LimitTone.Unknown)),
            ("100 full", Row(100, LimitTone.Critical), Row(12, LimitTone.Normal)),
        ];

        // The sizes Windows asks for at 100, 125, 150 and 200 %, and two grounds, because the taskbar
        // can be dark or light.
        (int Size, Color Ground)[] rows =
        [
            (16, Dark),
            (20, Dark),
            (24, Dark),
            (32, Dark),
            (16, Light),
            (20, Light),
            (24, Light),
            (32, Light),
        ];

        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.NearestNeighbor);
        using (var context = visual.RenderOpen())
        {
            for (var row = 0; row < rows.Length; row++)
            {
                var (size, ground) = rows[row];
                context.DrawRectangle(
                    new SolidColorBrush(ground),
                    null,
                    new Rect(0, row * Cell, states.Length * Cell, Cell));

                for (var column = 0; column < states.Length; column++)
                {
                    var (_, ring, dot) = states[column];
                    var image = Decode(RingIcon.RenderPng(size, ring, dot));
                    var drawn = size * (96 / size);
                    context.DrawImage(image, new Rect(
                        column * Cell + (Cell - drawn) / 2.0,
                        row * Cell + (Cell - drawn) / 2.0,
                        drawn,
                        drawn));
                }
            }
        }

        var bitmap = new RenderTargetBitmap(states.Length * Cell, rows.Length * Cell, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    /// Every face as the tray draws it, on both taskbars, and one whole transition frame by frame:
    /// the face comes over the rings, and the rings come back. Started with --snapshot-icon out.png faces.
    public static void WriteFaces(string path)
    {
        const int timelineCell = 72;
        var ring = Row(42, LimitTone.Normal);
        var dot = Row(82, LimitTone.Caution);
        var faces = Enum.GetValues<AikoFace>();
        (int Size, Color Ground, FaceGround Face)[] rows =
        [
            (16, Dark, FaceGround.Dark),
            (32, Dark, FaceGround.Dark),
            (16, Light, FaceGround.Light),
            (32, Light, FaceGround.Light),
        ];

        var timeline = TrayFaceMotion.Frames(IconFrame.Rings, IconFrame.WholeFace).Concat(TrayFaceMotion.Frames(IconFrame.WholeFace, IconFrame.Rings)).ToList();
        var width = Math.Max(faces.Length * Cell, timeline.Count * timelineCell);
        var height = (rows.Length * Cell) + timelineCell;

        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.NearestNeighbor);
        using (var context = visual.RenderOpen())
        {
            for (var row = 0; row < rows.Length; row++)
            {
                var (size, ground, faceGround) = rows[row];
                context.DrawRectangle(new SolidColorBrush(ground), null, new Rect(0, row * Cell, width, Cell));

                var column = 0;
                foreach (var face in faces)
                {
                    var png = RingIcon.RenderPng(size, ring, dot, IconFrame.WholeFace, FaceDrawing.For(face, faceGround, size));
                    Place(context, png, size, column++ * Cell, row * Cell, Cell);
                }
            }

            var top = rows.Length * Cell;
            context.DrawRectangle(new SolidColorBrush(Dark), null, new Rect(0, top, width, timelineCell));
            var doneFace = FaceDrawing.For(AikoFace.Done, FaceGround.Dark, 32);
            for (var i = 0; i < timeline.Count; i++)
            {
                Place(context, RingIcon.RenderPng(32, ring, dot, timeline[i], doneFace), 32, i * timelineCell, top, timelineCell);
            }
        }

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    /// The sign of the sessions (D-409): on the tray icon at 16, 24 and 32 pixels, and on a taskbar
    /// button the way Windows lays its overlay over the picture, on both taskbars. Started with
    /// --snapshot-icon out.png badges.
    public static void WriteBadges(string path)
    {
        var ring = Row(42, LimitTone.Normal);
        var dot = Row(82, LimitTone.Caution);
        // At rest, then 1, 3, 9 and 9+ in each colour of a state (Keyline, the count chip).
        SessionBadge[] badges =
        [
            SessionBadge.None,
            .. new[] { BadgeKind.Stopped, BadgeKind.Waiting, BadgeKind.Done }.SelectMany(kind => new[] { 1, 3, 9, 12 }.Select(count => new SessionBadge(kind, count))),
        ];
        (int Size, Color Ground, FaceGround Face)[] rows =
        [
            (16, Dark, FaceGround.Dark),
            (20, Dark, FaceGround.Dark),
            (24, Dark, FaceGround.Dark),
            (32, Dark, FaceGround.Dark),
            (16, Light, FaceGround.Light),
            (32, Light, FaceGround.Light),
        ];

        // Each badge on the rings, then the first one over a face.
        var columns = badges.Length + 1;
        var height = (rows.Length + 2) * Cell;
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.NearestNeighbor);
        using (var context = visual.RenderOpen())
        {
            for (var row = 0; row < rows.Length; row++)
            {
                var (size, ground, faceGround) = rows[row];
                context.DrawRectangle(new SolidColorBrush(ground), null, new Rect(0, row * Cell, columns * Cell, Cell));
                for (var column = 0; column < badges.Length; column++)
                {
                    Place(context, RingIcon.RenderPng(size, ring, dot, badge: badges[column]), size, column * Cell, row * Cell, Cell);
                }

                var face = FaceDrawing.For(AikoFace.Done, faceGround, size);
                Place(context, RingIcon.RenderPng(size, ring, dot, IconFrame.WholeFace, face, badges[1]), size, badges.Length * Cell, row * Cell, Cell);
            }

            // The taskbar button: a 32 pixel picture shown at 24, the 16 pixel overlay on its upper
            // right corner, three times larger here.
            for (var i = 0; i < 2; i++)
            {
                var ground = i == 0 ? Dark : Light;
                var top = (rows.Length + i) * Cell;
                context.DrawRectangle(new SolidColorBrush(ground), null, new Rect(0, top, columns * Cell, Cell));
                for (var column = 0; column < badges.Length; column++)
                {
                    const double button = 24 * 3;
                    var left = (column * Cell) + ((Cell - button) / 2);
                    var y = top + ((Cell - button) / 2);
                    context.DrawImage(Decode(RingIcon.RenderPng(32, ring, dot)), new Rect(left, y, button, button));
                    if (BadgeDrawing.Render(16, badges[column]) is { } overlay)
                    {
                        context.DrawImage(overlay, new Rect(left + button - 30, y - 18, 48, 48));
                    }
                }
            }
        }

        var bitmap = new RenderTargetBitmap(columns * Cell, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    private static void Place(DrawingContext context, byte[] png, int size, double left, double top, int cell)
    {
        var drawn = Math.Min(size * (size == 16 ? 6 : 3), cell - 8);
        context.DrawImage(Decode(png), new Rect(left + ((cell - drawn) / 2.0), top + ((cell - drawn) / 2.0), drawn, drawn));
    }

    internal static CardRow Row(int percent, LimitTone tone) =>
        new(LimitKind.FiveHour, percent, tone, false, ResetCountdown.Reset, default);

    private static BitmapImage Decode(byte[] png)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.StreamSource = new MemoryStream(png);
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        return image;
    }
}
