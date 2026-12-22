using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Aiko.Core;
using Aiko.Core.Terminal;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Aiko.App;

/// The ground an icon brings with it.
enum IconPlate
{
    /// None: the icon stands on the taskbar.
    None,

    /// A square of the ground of the window, edge to edge, for the tray icon on a light taskbar.
    Tray,

    /// The plate of the app icon, for the taskbar button (D-617).
    Button,
}

/// The tray icon: a ring for the chosen environment and a dot for the other one.
/// Both take their colour from the same thresholds as the card.
static class RingIcon
{
    private const uint PngIconVersion = 0x00030000;

    /// ring: the environment the icon shows. dot: the other one, or null with a single
    /// environment. Both null means Claude Code has not reported yet.
    public static HICON Render(int size, CardRow? ring, CardRow? dot, IconFrame? frame = null, ImageSource? face = null, SessionBadge? badge = null, IconPlate plate = IconPlate.None) =>
        FromPng(RenderPng(size, ring, dot, frame, face, badge, plate), size);

    /// The colours of the rings are for a dark ground, so on a light taskbar the tray icon brings
    /// one. The picture on it is the one of a dark taskbar.
    public static IconPlate TrayPlate(bool lightTaskbar) => lightTaskbar ? IconPlate.Tray : IconPlate.None;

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
    /// badge: who waits, for the tray icon: the number takes the place of the rings and the face (D-409).
    /// The taskbar button has it as an overlay instead (BadgeDrawing.Render).
    /// plate: the dark ground under it all, so the icon is seen on any taskbar.
    internal static byte[] RenderPng(int size, CardRow? ring, CardRow? dot, IconFrame? frame = null, ImageSource? face = null, SessionBadge? badge = null, IconPlate plate = IconPlate.None)
    {
        var now = frame ?? IconFrame.Rings;
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            // In the tray the corner is too tight for a chip: while somebody waits the number takes
            // the whole icon and the rings wait (Keyline, the count chip).
            if (badge is { FillsIcon: true } filling)
            {
                BadgeDrawing.Fill(context, size, filling);
            }
            else
            {
                DrawPicture(context, size, ring, dot, now, face, plate);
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

    /// The rings and the face, on the plate or without it.
    private static void DrawPicture(DrawingContext context, int size, CardRow? ring, CardRow? dot, IconFrame now, ImageSource? face, IconPlate plate)
    {
        // Drawing happens in a 16 unit grid and is scaled to the real size, so 16, 24 and 32 px
        // icons keep the same proportions.
        var scale = size / 16.0;
        var centre = new Point(8 * scale, 8 * scale);
        var button = plate == IconPlate.Button;
        if (button)
        {
            DrawButtonPlate(context, size);
        }
        else if (plate == IconPlate.Tray)
        {
            context.DrawRectangle(Tokens.Brush("Background"), null, new Rect(0, 0, size, size));
        }

        if (now.RingOpacity > 0)
        {
            context.PushOpacity(now.RingOpacity);
            DrawRings(context, centre, scale, ring, dot, button);
            context.Pop();
        }

        if (face is not null && now.ShowsFace)
        {
            context.PushOpacity(now.Face);
            // On the button the face takes the whole place of the rings, inside its edge.
            var inset = button ? size * PlateInset : 0;
            context.DrawImage(face, new Rect(inset, inset, size - (2 * inset), size - (2 * inset)));
            context.Pop();
        }
    }

    /// The room between the edge of the plate and a face on it, of the size of the icon.
    private const double PlateInset = 0.04;

    /// The plate of the app icon (tools/app-icon.ps1 draws the same): the ground of the window over
    /// the whole icon. It has no edge: a grey one melted into the taskbar, and the black square
    /// looked smaller than the icons beside it.
    private static void DrawButtonPlate(DrawingContext context, int size) =>
        context.DrawRoundedRectangle(Tokens.Brush("Background"), null, new Rect(0, 0, size, size), size * 0.19, size * 0.19);

    private static void DrawRings(DrawingContext context, Point centre, double scale, CardRow? ring, CardRow? dot, bool button)
    {
        var radius = (button ? 5.5 : 5.8) * scale;
        var thickness = (button ? 2.4 : 2.2) * scale;
        var point = (button ? 1.7 : 1.6) * scale;

        RingDrawing.Draw(context, centre, radius, thickness, ring?.Percent, ring?.Tone ?? LimitTone.Unknown, bright: button);

        if (ring is not null && dot is { } second)
        {
            context.DrawEllipse(
                new SolidColorBrush(RingDrawing.ColourFor(second.Tone, second.Percent, bright: button)), null, centre, point, point);
        }
    }
}
