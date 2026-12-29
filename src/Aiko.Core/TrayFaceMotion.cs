namespace Aiko.Core;

/// Aiko at one moment: how much of the face she turns to is there, from 0 to 1. The head is the same in
/// both and stays whole, only the features and the signs change, so she never grows pale on the way.
public readonly record struct FaceBlend(AikoFace From, AikoFace To, double Share)
{
    public static FaceBlend Whole(AikoFace face) => new(face, face, 1);

    public bool IsWhole => Share >= 1;

    /// The start of the way to a face from what is there now. Called back halfway, she turns around from
    /// where she is; a third face starts from the one that is seen more.
    public FaceBlend Toward(AikoFace next) =>
        next == To ? this
        : next == From ? new FaceBlend(To, From, 1 - Share)
        : new FaceBlend(Share < 0.5 ? From : To, next, 0);
}

/// The way from one face to another (D-211, D-673): one fade over MotionScreen, for the tray, the taskbar
/// button and the island.
public static class TrayFaceMotion
{
    /// The tray icon is a picture Windows is handed whole, so its fade is a few pictures in a row.
    public const int Pictures = 8;

    /// The moment at t, from 0 to 1 of the time.
    public static FaceBlend At(FaceBlend start, double t) =>
        start with { Share = start.Share + ((1 - start.Share) * CubicBezier.Standard.Ease(t)) };

    /// The pictures of the way, the last one exactly at its end; a face that is there already is one.
    public static IReadOnlyList<FaceBlend> Frames(FaceBlend start) =>
        start.IsWhole ? [start] : [.. Enumerable.Range(1, Pictures).Select(i => At(start, (double)i / Pictures))];
}
