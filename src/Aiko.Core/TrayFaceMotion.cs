namespace Aiko.Core;

/// How the icon looks at one moment: how much of the face is there, from 0, only the rings, to 1,
/// only the face. The rings hold the rest, so the icon is never empty: Windows draws an icon with no
/// pixel at all as a black square.
public readonly record struct IconFrame(double Face)
{
    public static readonly IconFrame Rings = new(0);
    public static readonly IconFrame WholeFace = new(1);

    public double RingOpacity => 1 - Face;

    public bool ShowsFace => Face > 0;
}

/// The way between the rings and a face (D-211): one fade into the other over MotionScreen, for the
/// tray, the taskbar button and the island. It starts from what is there now, so a face called back
/// halfway does not jump.
public static class TrayFaceMotion
{
    /// The tray icon is a picture Windows is handed whole, so its fade is a few pictures in a row.
    public const int Pictures = 8;

    /// The frame at t, from 0 to 1 of the time.
    public static IconFrame At(IconFrame from, IconFrame to, double t) =>
        new(from.Face + ((to.Face - from.Face) * CubicBezier.Standard.Ease(t)));

    /// The pictures of the way, the last one exactly at its end. A new face over a face takes its
    /// place at once.
    public static IReadOnlyList<IconFrame> Frames(IconFrame from, IconFrame to) =>
        from == to ? [to] : [.. Enumerable.Range(1, Pictures).Select(i => At(from, to, (double)i / Pictures))];
}
