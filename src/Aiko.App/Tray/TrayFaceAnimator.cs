using System.Windows.Threading;
using Aiko.Core;

namespace Aiko.App;

/// Plays the pictures from one face to another on the tray icon and the taskbar button (D-211). The timer
/// runs only through the fade, MotionScreen; while a face stays it is stopped.
sealed class TrayFaceAnimator
{
    private readonly DispatcherTimer _timer;
    private Queue<FaceBlend> _frames = new();

    public TrayFaceAnimator(Dispatcher dispatcher)
    {
        _timer = new DispatcherTimer(DispatcherPriority.Render, dispatcher) { Interval = Motion.Screen.TimeSpan / TrayFaceMotion.Pictures };
        _timer.Tick += (_, _) => Step();
    }

    /// Raised for every new picture, on the dispatcher thread.
    public event Action? Changed;

    public FaceBlend Blend { get; private set; } = FaceBlend.Whole(AikoFace.Fresh);

    /// animate: false where nobody sees the icon. With animations off in Windows only the end of the way
    /// is drawn too, at once.
    public void Show(AikoFace face, bool animate = true)
    {
        var moves = animate && Motion.IsOn;
        if (face == Blend.To && (moves || Blend.IsWhole))
        {
            return;
        }

        _timer.Stop();
        _frames = new Queue<FaceBlend>(moves ? TrayFaceMotion.Frames(Blend.Toward(face)) : [FaceBlend.Whole(face)]);
        Step();
    }

    private void Step()
    {
        Blend = _frames.Dequeue();
        if (_frames.Count == 0)
        {
            _timer.Stop();
        }
        else
        {
            _timer.Start();
        }

        Changed?.Invoke();
    }
}
