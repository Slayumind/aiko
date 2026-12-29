namespace Aiko.Core;

/// What the face sits on: the dark taskbar and Aiko's windows, or a light taskbar.
public enum FaceGround
{
    Dark,
    Light,
}

/// One filled or stroked outline. Data is SVG path data, which WPF reads as it is. A line has round
/// ends and round corners.
public sealed record FaceShape(string Data, string? Fill = null, string? Stroke = null, double Width = 0);

/// The square of the drawing that fills the picture.
public readonly record struct FaceFrame(double Left, double Top, double Size);

/// A face: its shapes, drawn in order.
public sealed record FacePicture(FaceFrame Frame, IReadOnlyList<FaceShape> Shapes);

/// The face of Aiko: her porcelain mask as a chibi (D-669). The outlines are made by the design system
/// (FaceSet), and this puts them together. The core knows no WPF; the app turns the shapes into a drawing.
public static class FaceArt
{
    /// A state of the app: the mood of its face and the sign beside it.
    public static FacePicture Draw(AikoFace face, FaceGround ground, double pixels)
    {
        var (mood, sign) = FaceSet.Of(face);
        var bare = Draw(mood, ground, pixels);
        return sign is { } beside ? bare with { Shapes = [.. bare.Shapes, .. FaceSet.Sign(beside, ground)] } : bare;
    }

    /// A mood without a sign.
    public static FacePicture Draw(AikoMood mood, FaceGround ground, double pixels)
    {
        var small = pixels <= FaceSet.SmallUpTo;
        return new FacePicture(FaceSet.Frame(small), [FaceSet.Head(ground, small), .. FaceSet.Features(mood, small)]);
    }
}
