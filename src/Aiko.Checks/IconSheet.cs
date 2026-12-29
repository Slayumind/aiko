using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Aiko.App;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.Checks;

/// Draws the icon of Aiko as Windows gets it, so it can be looked at without digging it out of the
/// overflow area. Started with --snapshot-icon.
static class IconSheet
{
    private const int Cell = 132;

    private static readonly Color Dark = Color.FromRgb(0x0A, 0x0A, 0x0A);
    private static readonly Color Light = Color.FromRgb(0xF2, 0xF2, 0xF2);

    /// Every face in the sizes Windows asks for in the tray and on the taskbar button at 100, 125, 150 and
    /// 200 %, on both taskbars; then one whole move picture by picture, from the calm face and back.
    public static void Write(string path)
    {
        const int step = 72;
        var faces = Enum.GetValues<AikoFace>();
        var rows = new[] { Dark, Light }.SelectMany(ground => new[] { 16, 20, 24, 32, 40, 48 }.Select(size => (Size: size, Ground: ground))).ToList();
        var there = TrayFaceMotion.Frames(FaceBlend.Whole(AikoFace.Fresh).Toward(AikoFace.Done));
        var move = there.Concat(TrayFaceMotion.Frames(there[^1].Toward(AikoFace.Fresh))).ToList();
        var width = Math.Max(faces.Length * Cell, move.Count * step);

        Save(path, width, (rows.Count * Cell) + step, context =>
        {
            for (var row = 0; row < rows.Count; row++)
            {
                var (size, ground) = rows[row];
                context.DrawRectangle(new SolidColorBrush(ground), null, new Rect(0, row * Cell, width, Cell));
                for (var column = 0; column < faces.Length; column++)
                {
                    Place(context, FaceIcon.Picture(size, FaceBlend.Whole(faces[column])), column * Cell, row * Cell, Cell);
                }
            }

            context.DrawRectangle(new SolidColorBrush(Dark), null, new Rect(0, rows.Count * Cell, width, step));
            for (var i = 0; i < move.Count; i++)
            {
                Place(context, FaceIcon.Picture(32, move[i]), i * step, rows.Count * Cell, step);
            }
        });
    }

    /// The sign of the sessions (D-409): on the tray icon, and on a taskbar button the way Windows lays its
    /// overlay over the picture, on both taskbars. Started with --snapshot-icon out.png badges.
    public static void WriteBadges(string path)
    {
        // At rest, then 1, 3, 9 and 9+ in each colour of a state (Keyline, the count chip).
        SessionBadge[] badges =
        [
            SessionBadge.None,
            .. new[] { BadgeKind.Stopped, BadgeKind.Waiting, BadgeKind.Done }.SelectMany(kind => new[] { 1, 3, 9, 12 }.Select(count => new SessionBadge(kind, count))),
        ];
        (int Size, Color Ground)[] rows =
        [
            (16, Dark),
            (20, Dark),
            (24, Dark),
            (32, Dark),
            (16, Light),
            (32, Light),
        ];

        Save(path, badges.Length * Cell, (rows.Length + 2) * Cell, context =>
        {
            for (var row = 0; row < rows.Length; row++)
            {
                var (size, ground) = rows[row];
                context.DrawRectangle(new SolidColorBrush(ground), null, new Rect(0, row * Cell, badges.Length * Cell, Cell));
                for (var column = 0; column < badges.Length; column++)
                {
                    Place(context, FaceIcon.Picture(size, FaceBlend.Whole(AikoFace.Fresh), badges[column]), column * Cell, row * Cell, Cell);
                }
            }

            // The taskbar button: a 32 pixel picture shown at 24, the 16 pixel overlay on its upper
            // right corner, three times larger here.
            for (var i = 0; i < 2; i++)
            {
                var top = (rows.Length + i) * Cell;
                context.DrawRectangle(new SolidColorBrush(i == 0 ? Dark : Light), null, new Rect(0, top, badges.Length * Cell, Cell));
                for (var column = 0; column < badges.Length; column++)
                {
                    const double button = 24 * 3;
                    var left = (column * Cell) + ((Cell - button) / 2);
                    var y = top + ((Cell - button) / 2);
                    context.DrawImage(FaceIcon.Picture(32, FaceBlend.Whole(AikoFace.Fresh)), new Rect(left, y, button, button));
                    if (BadgeDrawing.Render(16, badges[column]) is { } overlay)
                    {
                        context.DrawImage(overlay, new Rect(left + button - 30, y - 18, 48, 48));
                    }
                }
            }
        });
    }

    private static void Save(string path, int width, int height, Action<DrawingContext> draw)
    {
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.NearestNeighbor);
        using (var context = visual.RenderOpen())
        {
            draw(context);
        }

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }

    /// The picture in the middle of its cell, a whole number of times larger.
    private static void Place(DrawingContext context, BitmapSource picture, double left, double top, int cell)
    {
        var drawn = picture.PixelWidth * Math.Max(1, (cell - 8) / picture.PixelWidth);
        context.DrawImage(picture, new Rect(left + ((cell - drawn) / 2), top + ((cell - drawn) / 2), drawn, drawn));
    }
}
