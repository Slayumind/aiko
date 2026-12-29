using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Aiko.Core;
using Aiko.Core.Terminal;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Aiko.App;

/// The face of Aiko as an icon of Windows (D-673): the tray icon, the taskbar button and its pin. No
/// ground comes with it: the black line around the head holds it on a dark and on a light taskbar.
static class FaceIcon
{
    private const uint PngIconVersion = 0x00030000;

    public static HICON Render(int size, FaceBlend blend, SessionBadge? badge = null) =>
        FromPng(RenderPng(size, blend, badge), size);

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

    internal static byte[] RenderPng(int size, FaceBlend blend, SessionBadge? badge = null, int? shownAt = null)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(Picture(size, blend, badge, shownAt)));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    /// badge: who waits, for the tray icon: the number takes the place of the face (D-409). In the tray the
    /// corner is too tight for a chip (Keyline, the count chip). The taskbar button has it as an overlay
    /// instead (BadgeDrawing.Render).
    /// shownAt: how many pixels it takes on the screen, when Windows makes it smaller than size: the
    /// features are the ones of that size.
    internal static BitmapSource Picture(int size, FaceBlend blend, SessionBadge? badge = null, int? shownAt = null)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            if (badge is { FillsIcon: true } filling)
            {
                BadgeDrawing.Fill(context, size, filling);
            }
            else
            {
                FaceDrawing.Draw(context, new Rect(0, 0, size, size), blend, face => FaceArt.Icon(face, shownAt ?? size));
            }
        }

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}
