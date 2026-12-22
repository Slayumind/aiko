using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Aiko.Core;

namespace Aiko.App;

/// The face on the island (D-211): the same fade as on the tray icon, but smooth. The island is a
/// window, so it follows the screen's own frames, and only while the fade is playing. The island
/// closes in around the face as the face comes.
sealed class IslandFaceAnimator
{
    private readonly FrameworkElement _rings;
    private readonly Image _face;
    private readonly FitPanel _fit;
    private readonly Stopwatch _clock = new();

    private IconFrame _frame;
    private IconFrame _from;
    private IconFrame _to;
    private bool _listening;

    public IslandFaceAnimator(FrameworkElement rings, Image face, FitPanel fit)
    {
        _rings = rings;
        _face = face;
        _fit = fit;
        Apply(IconFrame.Rings);
    }

    public void Show(ImageSource face)
    {
        _face.Source = face;
        Play(IconFrame.WholeFace);
    }

    public void Hide()
    {
        if (_face.Source is not null)
        {
            Play(IconFrame.Rings);
        }
    }

    /// For a snapshot: one frame, at once.
    public void Set(IconFrame frame, ImageSource? face)
    {
        _face.Source = face;
        Apply(frame);
    }

    private void Play(IconFrame to)
    {
        (_from, _to) = (_frame, to);
        if (!Motion.IsOn || _from == _to)
        {
            Finish();
            return;
        }

        _clock.Restart();
        if (!_listening)
        {
            CompositionTarget.Rendering += OnRendering;
            _listening = true;
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var t = _clock.Elapsed / Motion.Screen.TimeSpan;
        if (t < 1)
        {
            Apply(TrayFaceMotion.At(_from, _to, t));
            return;
        }

        Finish();
    }

    private void Finish()
    {
        if (_listening)
        {
            CompositionTarget.Rendering -= OnRendering;
            _listening = false;
        }

        Apply(_to);
        if (!_to.ShowsFace)
        {
            _face.Source = null;
        }
    }

    private void Apply(IconFrame frame)
    {
        _frame = frame;
        _fit.Fit = frame.Face;
        _rings.Opacity = frame.RingOpacity;
        _face.Opacity = frame.Face;
    }
}
