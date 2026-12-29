namespace Aiko.Core;

/// One filled or stroked outline. Data is SVG path data, which WPF reads as it is. A line has round
/// ends and round corners.
public sealed record FaceShape(string Data, string? Fill = null, string? Stroke = null, double Width = 0);

/// The square of the drawing that fills the picture.
public readonly record struct FaceFrame(double Left, double Top, double Size);

/// A face: the head, the same in every one, and what makes the mood on it, drawn in order.
public sealed record FacePicture(FaceFrame Frame, FaceShape Head, IReadOnlyList<FaceShape> Features);

/// The face of Aiko: her porcelain mask as a chibi (D-669). The outlines are made by the design system
/// (FaceSet), and this puts them together. The core knows no WPF; the app turns the shapes into a drawing.
/// A black line goes around the head and the signs, so one picture is seen on a dark and on a light ground.
public static class FaceArt
{
    /// A state of the app: the mood of its face and the sign beside it.
    public static FacePicture Draw(AikoFace face, double pixels)
    {
        var (mood, sign) = FaceSet.Of(face);
        var bare = Draw(mood, pixels);
        return sign is { } beside ? bare with { Features = [.. bare.Features, .. FaceSet.Sign(beside)] } : bare;
    }

    /// A mood without a sign.
    public static FacePicture Draw(AikoMood mood, double pixels)
    {
        var small = pixels <= FaceSet.SmallUpTo;
        return new FacePicture(FaceSet.Frame(small), FaceSet.Head(small), FaceSet.Features(mood, small));
    }

    /// The face as an icon of Windows, in the square of the icon of the app: the head is as large in every
    /// size, so the button of the window does not differ from the pin beside it.
    public static FacePicture Icon(AikoFace face, double pixels) => Draw(face, pixels) with { Frame = FaceSet.Icon };
}
