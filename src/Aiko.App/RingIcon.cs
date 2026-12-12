using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Aiko.Core;
using Aiko.Core.Terminal;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Aiko.App;

/// The tray icon: a ring for the chosen environment and a dot for the other one.
/// Both take their colour from the same thresholds as the card.
static class RingIcon
{
    private const uint PngIconVersion = 0x00030000;

    /// ring: the environment the icon shows. dot: the other one, or null with a single
    /// environment. Both null means Claude Code has not reported yet.
    public static HICON Render(int size, CardRow? ring, CardRow? dot, IconFrame? frame = null, ImageSource? face = null, SessionBadge? badge = null) =>
        FromPng(RenderPng(size, ring, dot, frame, face, badge), size);

    /// A picture already drawn, as an icon of Windows. The caller destroys it.
    public static HICON FromPng(byte[] png, int size)
    {
        unsafe
        {
            fixed (byte* bytes = png)
            {
                return PInvoke.CreateIconFromResourceEx(
                    bytes, (uint)png.Length, true, PngIconVersion, size, size, IMAGE_FLAGS.LR_DEFAULTCOLOR);
            }
        }
    }

    /// frame: where the icon is between the rings and a face (D-211). Without one, only the rings.
    /// badge: the sign of the sessions in the corner (D-409), over the rings and the face.
    /// plate: the dark plate of the app icon under it all, for the taskbar button (D-617). White is
    /// seen on it on any taskbar; the tray icon has no plate.
    internal static byte[] RenderPng(int size, CardRow? ring, CardRow? dot, IconFrame? frame = null, ImageSource? face = null, SessionBadge? badge = null, bool plate = false)
    {
        // Drawing happens in a 16 unit grid and is scaled to the real size, so 16, 24 and 32 px
        // icons keep the same proportions.
        var scale = size / 16.0;
        var now = frame ?? IconFrame.Rings;
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            var centre = new Point(8 * scale, 8 * scale);
            var cut = badge is { } shown ? BadgeDrawing.CutUnder(size, shown) : null;
            if (cut is not null)
            {
                context.PushClip(cut);
            }

            if (plate)
            {
                DrawPlate(context, size);
            }

            if (now.RingOpacity > 0)
            {
                context.PushTransform(new ScaleTransform(now.RingScale, now.RingScale, centre.X, centre.Y));
                context.PushOpacity(now.RingOpacity);
                DrawRings(context, centre, scale, ring, dot, now.RingSweep, plate);
                context.Pop();
                context.Pop();
            }

            if (face is not null && now.ShowsFace)
            {
                context.PushTransform(new ScaleTransform(now.FaceScale, now.FaceScale, centre.X, centre.Y));
                context.PushOpacity(now.FaceOpacity);
                // On the plate the face takes the whole place of the rings, inside its edge.
                var inset = plate ? size * PlateInset : 0;
                context.DrawImage(face, new Rect(inset, inset, size - (2 * inset), size - (2 * inset)));
                context.Pop();
                context.Pop();
            }

            if (cut is not null)
            {
                context.Pop();
                BadgeDrawing.DrawInCorner(context, size, badge!);
            }
        }

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    /// The room between the edge of the plate and a face on it, of the size of the icon.
    private const double PlateInset = 0.07;

    /// The plate of the app icon (tools/app-icon.ps1 draws the same): the ground of the window with
    /// a thin grey edge, which keeps it apart from a dark taskbar.
    private static void DrawPlate(DrawingContext context, int size)
    {
        var edge = Math.Max(1, Math.Round(size / 32.0));
        var place = new Rect(edge / 2, edge / 2, size - edge, size - edge);
        context.DrawRoundedRectangle(Tokens.Brush("Background"), new Pen(Tokens.Brush("PlateEdge"), edge), place, size * 0.22, size * 0.22);
    }

    private static void DrawRings(DrawingContext context, Point centre, double scale, CardRow? ring, CardRow? dot, double sweep, bool plate)
    {
        var radius = (plate ? 4.7 : 5.8) * scale;
        var thickness = (plate ? 2.0 : 2.2) * scale;
        var point = (plate ? 1.4 : 1.6) * scale;

        // The arc grows back from zero when the rings return.
        int? percent = ring?.Percent is { } value ? (int)Math.Round(value * sweep) : null;
        RingDrawing.Draw(context, centre, radius, thickness, percent, ring?.Tone ?? LimitTone.Unknown, onDark: plate, full: ring?.Percent);

        if (ring is not null && dot is { } second)
        {
            context.DrawEllipse(
                new SolidColorBrush(RingDrawing.ColourFor(second.Tone, second.Percent, onDark: plate)), null, centre, point, point);
        }
    }
}
