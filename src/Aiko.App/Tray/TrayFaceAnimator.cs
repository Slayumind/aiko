using System.Windows.Media;
using System.Windows.Threading;
using Aiko.Core;
using Microsoft.Win32;

namespace Aiko.App;

/// Plays the frames between the rings and a face on the tray icon (D-211). The timer runs only
/// through the fade, MotionScreen; while a face stays or the rings are back it is
/// stopped.
sealed class TrayFaceAnimator
{
    private readonly DispatcherTimer _timer;
    private Queue<IconFrame> _frames = new();

    public TrayFaceAnimator(Dispatcher dispatcher)
    {
        _timer = new DispatcherTimer(DispatcherPriority.Render, dispatcher) { Interval = Motion.Screen.TimeSpan / TrayFaceMotion.Pictures };
        _timer.Tick += (_, _) => Step();
    }

    /// Raised for every new frame, on the dispatcher thread.
    public event Action? Changed;

    public IconFrame Frame { get; private set; } = IconFrame.Rings;

    /// The face being drawn, kept while it fades out. Null once the rings are back.
    public ImageSource? Face { get; private set; }

    public void Show(ImageSource face)
    {
        Face = face;
        Play(IconFrame.WholeFace);
    }

    public void Hide()
    {
        if (Face is not null)
        {
            Play(IconFrame.Rings);
        }
    }

    /// With animations off in Windows only the end of the way is drawn, at once.
    private void Play(IconFrame to)
    {
        _timer.Stop();
        _frames = new Queue<IconFrame>(Motion.IsOn ? TrayFaceMotion.Frames(Frame, to) : [to]);
        Step();
    }

    private void Step()
    {
        Frame = _frames.Dequeue();
        if (_frames.Count == 0)
        {
            _timer.Stop();
            Finish();
            return;
        }

        _timer.Start();
        Changed?.Invoke();
    }

    private void Finish()
    {
        if (!Frame.ShowsFace)
        {
            Face = null;
        }

        Changed?.Invoke();
    }
}

/// Whether the taskbar is light. The tray icon needs its plate there, and the face in the corner of the
/// taskbar button its outline (D-214).
static class TaskbarTheme
{
    public static FaceGround Ground()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("SystemUsesLightTheme") is int light && light == 1 ? FaceGround.Light : FaceGround.Dark;
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
        {
            return FaceGround.Dark;
        }
    }
}
