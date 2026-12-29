using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The one sign of the sessions (D-409, D-584; Keyline, the count chip): the number of all the
/// sessions that wait for the person on a flat square, red when one stopped, else orange when an
/// agent asks, else green when agents are ready for more. The tray icon is the square itself while
/// somebody waits; the taskbar button gets it as an overlay in its corner.
static class BadgeDrawing
{
    /// The face of the numbers. A narrow bold face reads at seven pixels; the mono font of the
    /// app does not.
    private static readonly Typeface Face = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    /// The tray icon while somebody waits (Keyline, the count chip): the number takes the whole icon,
    /// a flat square in the colour of the most important state, one digit in Background, past 9 «9+».
    /// The digit is TextSmall of the mono face on the 16 unit grid of the icon.
    public static void Fill(DrawingContext context, double size, SessionBadge badge)
    {
        context.DrawRectangle(Tokens.Brush(StateToken(badge)), null, new Rect(0, 0, size, size));
        var digit = new FormattedText(
            badge.Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(Tokens.Mono, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
            Tokens.Get<double>("TextSmall") * size / 16.0, Tokens.Brush("Background"), 1.0);
        context.DrawText(digit, new Point((size - digit.WidthIncludingTrailingWhitespace) / 2, (size - digit.Height) / 2));
    }

    /// The token of the most important state that waits: stopped, then asks, then free.
    private static string StateToken(SessionBadge badge) => badge.Kind switch
    {
        BadgeKind.Stopped => "Destructive",
        BadgeKind.Waiting => "Caution",
        _ => "Positive",
    };

    /// The sign alone, filling a square of size pixels, a flat square with no edge (D-617, Keyline):
    /// the overlay of the taskbar button, which Windows 11 puts in the upper right corner. Null for
    /// no sign, which takes the overlay away.
    public static BitmapSource? Render(int size, SessionBadge badge)
    {
        if (badge.Kind == BadgeKind.None)
        {
            return null;
        }

        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            var scale = size / 16.0;
            var text = Number(badge, 10 * scale);
            var box = new Rect(0, 0, size, size);
            context.DrawRectangle(Tokens.Brush(StateToken(badge)), null, box);
            context.DrawText(text, new Point(box.Left + ((box.Width - text.WidthIncludingTrailingWhitespace) / 2), box.Top + ((box.Height - text.Height) / 2)));
        }

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static FormattedText Number(SessionBadge badge, double size) =>
        new(badge.Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, Tokens.Brush("Background"), 1.0);
}
