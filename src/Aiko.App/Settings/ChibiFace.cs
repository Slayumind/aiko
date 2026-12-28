using System.Windows.Controls;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App;

/// The chibi of Aiko (D-558, D-656). It is still until something about her changes: then the page calls
/// Change, and the face fades to another one, picked by FaceShuffle. No timer. With motion turned off
/// in Windows the new face comes at once.
sealed class ChibiFace : Image
{
    /// As tall as the head of a page, and large enough for the brows and the blush.
    private const double Size = 44;

    private readonly Random _random = new();

    public ChibiFace()
    {
        Width = Size;
        Height = Size;
        Show(AikoMood.Neutral);
    }

    /// The mood shown now, or the one that fades in.
    public AikoMood Mood { get; private set; }

    /// The face fades out, the next one comes, and it fades in. Called again on the way, it goes on to
    /// one more face from where it is.
    public void Change()
    {
        var next = FaceShuffle.Next(Mood, _random.NextDouble());
        Mood = next;
        if (!Motion.IsOn)
        {
            Show(next);
            return;
        }

        var fadeOut = Motion.To(0, FaceShuffle.Fade, Motion.Standard);
        fadeOut.Completed += (_, _) =>
        {
            if (Mood == next)
            {
                Show(next);
                BeginAnimation(OpacityProperty, Motion.To(1, FaceShuffle.Fade, Motion.Standard));
            }
        };
        BeginAnimation(OpacityProperty, fadeOut);
    }

    private void Show(AikoMood mood)
    {
        Mood = mood;
        Source = FaceDrawing.For(mood, FaceGround.Dark, Size);
    }
}
