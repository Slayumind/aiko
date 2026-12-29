using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Aiko.Core;

namespace Aiko.App;

/// "Saved", for a moment, after a change. With no Save button this is how the person knows the
/// change took (D-179). The word stands at the right end of the keys line and lands with the snap: it
/// is the thing a person just saved. The timer runs only while the word is on screen.
sealed class SavedMark : TextBlock
{
    private static readonly TimeSpan Shown = TimeSpan.FromSeconds(1.6);

    private readonly DispatcherTimer _timer = new() { Interval = Shown };

    public SavedMark()
    {
        Text = Strings.Saved;
        FontFamily = Tokens.Mono;
        FontSize = Tokens.Get<double>("TextSmall");
        Foreground = Tokens.Brush("Muted");
        VerticalAlignment = VerticalAlignment.Center;
        Visibility = Visibility.Collapsed;
        IsHitTestVisible = false;
        _timer.Tick += (_, _) => Leave();
        Unloaded += (_, _) => _timer.Stop();
    }

    public void Show()
    {
        _timer.Stop();
        BeginAnimation(OpacityProperty, null);
        Visibility = Visibility.Visible;
        Spice.Snap(this);
        _timer.Start();
    }

    private void Leave()
    {
        _timer.Stop();
        var fade = Motion.To(0, Motion.Screen, Motion.Standard);

        // A word shown again while it fades takes the opacity back, and this end is not its own.
        fade.Completed += (_, _) =>
        {
            if (!_timer.IsEnabled)
            {
                Visibility = Visibility.Collapsed;
            }
        };
        BeginAnimation(OpacityProperty, fade);
    }
}
