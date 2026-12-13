using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Series;

namespace Aiko.App;

/// The chibi of Aiko at the title of the Personality page (D-558): every two to three seconds it
/// fades to another face, picked by FaceShuffle. The timer runs only while the face is in sight
/// and its window is not minimized: Aiko stays invisible to the system otherwise. With motion
/// turned off in Windows the face stays still.
sealed class ChibiFace : Image
{
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Background);
    private readonly Random _random = new();
    private Window? _window;
    private AikoFace _face = AikoFace.Fresh;

    public ChibiFace(double size)
    {
        Width = size;
        Height = size;
        Source = FaceDrawing.For(_face, FaceGround.Dark, size);
        _timer.Tick += (_, _) => Change();
        IsVisibleChanged += (_, _) => Follow();
        Loaded += (_, _) => Watch(Window.GetWindow(this));
        Unloaded += (_, _) => Watch(null);
    }

    /// The face shown now.
    public AikoFace Face => _face;

    private void Watch(Window? window)
    {
        if (_window is not null)
        {
            _window.StateChanged -= OnWindowState;
        }

        _window = window;
        if (_window is not null)
        {
            _window.StateChanged += OnWindowState;
        }

        Follow();
    }

    private void OnWindowState(object? sender, EventArgs e) => Follow();

    /// Runs the timer while the face can be seen, and stops it otherwise.
    private void Follow()
    {
        var seen = IsVisible && IsLoaded && Motion.IsOn && _window?.WindowState != WindowState.Minimized;
        if (!seen)
        {
            _timer.Stop();
            return;
        }

        if (!_timer.IsEnabled)
        {
            Wait();
        }
    }

    private void Wait()
    {
        _timer.Interval = FaceShuffle.Wait(_random.NextDouble());
        _timer.Start();
    }

    /// The face fades out, the next one comes, and it fades in.
    private void Change()
    {
        _timer.Stop();
        var next = FaceShuffle.Next(_face, _random.NextDouble());
        var fadeOut = Motion.To(0, Motion.Or0(FaceShuffle.Fade), Motion.Standard);
        fadeOut.Completed += (_, _) =>
        {
            _face = next;
            Source = FaceDrawing.For(next, FaceGround.Dark, Width);
            BeginAnimation(OpacityProperty, Motion.To(1, Motion.Or0(FaceShuffle.Fade), Motion.Standard));
            Follow();
        };
        BeginAnimation(OpacityProperty, fadeOut);
    }
}
