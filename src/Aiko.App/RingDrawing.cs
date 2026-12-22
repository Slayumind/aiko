using System.Windows;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// How a ring is drawn, in one place.
///
/// The tray icon draws it into a PNG for Windows, the island draws it as part of a window. Two
/// copies of the same arc would slowly stop looking alike.
static class RingDrawing
{
    // A see through grey settles a step away from the ground behind it: the taskbar, the plate of the
    // icon or the island.
    public static readonly Color TrackColor = Color.FromArgb(0x66, 0x9A, 0x9A, 0x9A);

    public static Color Normal => Tokens.Colour("PositiveColor");
    public static Color Caution => Tokens.Colour("CautionColor");
    public static Color Critical => Tokens.Colour("DestructiveColor");
    public static Color Muted => Tokens.Colour("MutedColor");

    /// The colour of a limit is the colour of its step, as on the chip of the environment (D-613):
    /// white below 75 %, yellow from 75 %, orange from 90 %, red at 100 %. Numbers that are not
    /// known are grey. bright: the first step is white; the tray icon draws it grey.
    public static Color ColourFor(LimitTone tone, int? percent, bool bright = true) =>
        tone == LimitTone.Unknown || percent is null ? Muted
        : BranchChips.Tone(percent) is var step && step == LimitStep.Plain ? (bright ? Tokens.Colour("InkColor") : Muted)
        : Tokens.Colour(LimitSteps.Token(step) + "Color");

    /// percent is null when nothing has been reported yet, and then the ring is a thin solid ring
    /// of BarTrack: a different state, not zero per cent.
    public static void Draw(
        DrawingContext context,
        Point centre,
        double radius,
        double thickness,
        int? percent,
        LimitTone tone,
        bool bright = true)
    {
        if (percent is null)
        {
            DrawWaiting(context, centre, radius, thickness);
            return;
        }

        DrawTrack(context, centre, radius, thickness);
        DrawArc(context, centre, radius, thickness, percent.Value, ColourFor(tone, percent, bright));
    }

    private static void DrawTrack(DrawingContext context, Point centre, double radius, double thickness) =>
        context.DrawEllipse(null, new Pen(new SolidColorBrush(TrackColor), thickness), centre, radius, radius);

    /// No numbers yet: a solid ring of BarTrack at half the width of the arc (Keyline draws no
    /// dashes). It reads as an empty place, not as a track with nothing on it.
    private static void DrawWaiting(DrawingContext context, Point centre, double radius, double thickness) =>
        context.DrawEllipse(null, new Pen(Tokens.Brush("BarTrack"), thickness / 2), centre, radius, radius);

    private static void DrawArc(
        DrawingContext context,
        Point centre,
        double radius,
        double thickness,
        int percent,
        Color colour)
    {
        var share = Math.Clamp(percent / 100.0, 0, 1);
        if (share <= 0)
        {
            return;
        }

        // The ends are flat, so the arc covers its share and no more.
        var pen = new Pen(new SolidColorBrush(colour), thickness);

        if (share >= 1)
        {
            context.DrawEllipse(null, pen, centre, radius, radius);
            return;
        }

        // The arc starts at the top and grows clockwise, the way a clock fills up.
        var angle = share * 2 * Math.PI;
        var start = new Point(centre.X, centre.Y - radius);
        var end = new Point(
            centre.X + (radius * Math.Sin(angle)),
            centre.Y - (radius * Math.Cos(angle)));

        var figure = new PathFigure { StartPoint = start };
        figure.Segments.Add(new ArcSegment(end, new Size(radius, radius), 0, share > 0.5, SweepDirection.Clockwise, true));

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        context.DrawGeometry(null, pen, geometry);
    }
}
