using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App;

/// The chibi of Aiko (D-558, D-656). It is still until something about her changes: then the page calls
/// Change, and the face fades to another one, picked by FaceShuffle. No timer. With motion turned off
/// in Windows the new face comes at once.
sealed class ChibiFace : Image
{
    private readonly Random _random = new();

    public ChibiFace(double size)
    {
        Width = size;
        Height = size;
        Show(AikoFace.Fresh);
    }

    /// The face shown now, or the one that fades in.
    public AikoFace Face { get; private set; }

    /// The face fades out, the next one comes, and it fades in. Called again on the way, it goes on to
    /// one more face from where it is.
    public void Change()
    {
        var next = FaceShuffle.Next(Face, _random.NextDouble());
        Face = next;
        if (!Motion.IsOn)
        {
            Show(next);
            return;
        }

        var fadeOut = Motion.To(0, FaceShuffle.Fade, Motion.Standard);
        fadeOut.Completed += (_, _) =>
        {
            if (Face == next)
            {
                Show(next);
                BeginAnimation(OpacityProperty, Motion.To(1, FaceShuffle.Fade, Motion.Standard));
            }
        };
        BeginAnimation(OpacityProperty, fadeOut);
    }

    private void Show(AikoFace face)
    {
        Face = face;
        Source = FaceDrawing.For(face, FaceGround.Dark, Width);
    }
}
