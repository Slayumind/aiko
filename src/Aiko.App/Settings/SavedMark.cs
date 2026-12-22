using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Aiko.Core;

namespace Aiko.App;

/// "Saved", for a moment, after a change. With no Save button this is how the person knows the
/// change took (D-179). The word lands with the snap: it is the thing a person just saved. The timer runs only while the word is on screen.
sealed class SavedMark : StackPanel
{
    private static readonly TimeSpan Shown = TimeSpan.FromSeconds(1.6);

    private readonly DispatcherTimer _timer = new() { Interval = Shown };
    private readonly TextBlock _word = new()
    {
        Text = Strings.Saved,
        FontFamily = Tokens.Mono,
        FontSize = Tokens.Get<double>("TextSmall"),
        Foreground = Tokens.Brush("Muted"),
        VerticalAlignment = VerticalAlignment.Center,
    };

    public SavedMark()
    {
        Orientation = Orientation.Horizontal;
        Opacity = 0;
        IsHitTestVisible = false;

        var tick = Glyph.Draw("check", GlyphSize.Small, "Positive");
        tick.Margin = new Thickness(0, 0, 5, 0);
        Children.Add(tick);
        Children.Add(_word);

        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            BeginAnimation(OpacityProperty, Motion.To(0, Motion.Screen, Motion.Standard));
        };
    }

    public void Show()
    {
        _timer.Stop();
        BeginAnimation(OpacityProperty, Motion.To(1, TimeSpan.Zero, Motion.Standard));
        Spice.Snap(_word);
        _timer.Start();
    }

    public void Stop() => _timer.Stop();
}
