using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.Core.Series;

namespace Aiko.App;

/// The red fill that grows from the left while Enter or the mouse is held on a red pair (D-557).
/// It lies under the content of a strip or a session row and is as wide as the hold is long: two
/// seconds fill it, and then Confirmed is raised once. Released earlier, it is empty again and
/// nothing happens. A timer runs only while the key is down.
///
///     var fill = new HoldFill();
///     fill.Confirmed += DeleteCard;
///     row.Children.Insert(0, fill);              // a Grid: the fill under the words
///     // Enter down: fill.Press(); Enter up or Esc: fill.Release();
sealed class HoldFill : Border
{
    private readonly ScaleTransform _grow = new(0, 1);
    private readonly DispatcherTimer _frames = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };

    /// length: how long the hold lasts, two seconds unless told (HoldToConfirm).
    public HoldFill(TimeSpan? length = null)
        : this(() => DateTimeOffset.Now, length)
    {
    }

    /// The clock comes in for a check that holds without waiting.
    public HoldFill(Func<DateTimeOffset> now, TimeSpan? length = null)
    {
        Hold = new HoldToConfirm(now, length);
        Background = Tokens.Brush("DangerHold");
        IsHitTestVisible = false;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        RenderTransformOrigin = new Point(0, 0.5);
        RenderTransform = _grow;
        _frames.Tick += (_, _) => Follow();
    }

    /// The ground of a row that asks "close?" (D-557): the whole row is red while it asks, and the
    /// fill grows over it.
    public static Brush AskingGround => Tokens.Brush("DangerAsk");

    /// The hold this fill draws.
    public HoldToConfirm Hold { get; }

    /// The hold lasted its time.
    public event Action? Confirmed;

    /// The key or the mouse went down. Repeats of a held key change nothing.
    public void Press()
    {
        Hold.Press();
        _frames.Start();
        Follow();
    }

    /// The key or the mouse went up, or Esc: the fill is empty again unless the hold has ended.
    public void Release()
    {
        Hold.Release();
        Follow();
    }

    /// Draws the fill as full as the hold is now, and stops the timer once the hold ended.
    public void Follow()
    {
        var confirmed = Hold.Tick();
        _grow.ScaleX = Hold.Progress;
        if (!Hold.Holding)
        {
            _frames.Stop();
        }

        if (confirmed)
        {
            Confirmed?.Invoke();
        }
    }
}
