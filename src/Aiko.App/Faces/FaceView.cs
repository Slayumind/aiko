using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Aiko.Core;

namespace Aiko.App;

/// The face of Aiko in a window: the island and the chip of the agents. It turns to another face by the
/// fade of the tray icon (TrayFaceMotion). A window follows the screen's own frames, and only while the
/// fade is playing.
sealed class FaceView : FrameworkElement
{
    private readonly Stopwatch _clock = new();
    private FaceBlend _start = FaceBlend.Whole(AikoFace.Fresh);
    private FaceBlend _blend = FaceBlend.Whole(AikoFace.Fresh);
    private bool _listening;

    /// animate: false for a face that is there from the start.
    public void Show(AikoFace face, bool animate = true)
    {
        if (!animate || !Motion.IsOn)
        {
            Rest(FaceBlend.Whole(face));
            return;
        }

        if (face == _blend.To)
        {
            return;
        }

        _start = _blend.Toward(face);
        _clock.Restart();
        if (!_listening)
        {
            CompositionTarget.Rendering += OnRendering;
            _listening = true;
        }
    }

    protected override void OnRender(DrawingContext drawingContext) =>
        FaceDrawing.Draw(drawingContext, new Rect(RenderSize), _blend, face => FaceArt.Draw(face, ActualWidth));

    private void OnRendering(object? sender, EventArgs e)
    {
        var t = _clock.Elapsed / Motion.Screen.TimeSpan;
        if (t >= 1)
        {
            Rest(FaceBlend.Whole(_start.To));
            return;
        }

        Apply(TrayFaceMotion.At(_start, t));
    }

    /// The end of the way: no frame is asked for any more.
    private void Rest(FaceBlend whole)
    {
        if (_listening)
        {
            CompositionTarget.Rendering -= OnRendering;
            _listening = false;
        }

        Apply(whole);
    }

    private void Apply(FaceBlend blend)
    {
        _blend = blend;
        InvalidateVisual();
    }
}
