using System.Windows;
using System.Windows.Media;

namespace Aiko.App;

/// A list drawn anew on every change makes the row under the mouse a new element each time, and a
/// row that starts dark lets its hover come in again: it blinks. KeptLight remembers which area
/// the mouse is over, by a key, so its new copy starts lit; if the mouse left in the meantime, the
/// light fades. One per list: the sessions and the column of decks each keep one.
internal sealed class KeptLight
{
    private string? _lit;

    /// The light of the area fades in and out with the mouse over Motion.Hover. mayFade says
    /// whether it may go when the mouse leaves, for buttons that keep the keyboard focus.
    public void Keep(FrameworkElement area, UIElement light, string key, Func<bool>? mayFade = null)
    {
        if (_lit == key)
        {
            light.Opacity = 1;
            area.Dispatcher.BeginInvoke(() =>
            {
                if (!area.IsMouseOver && (mayFade?.Invoke() ?? true))
                {
                    Hover.Fade(light, on: false);
                    if (_lit == key)
                    {
                        _lit = null;
                    }
                }
            }, System.Windows.Threading.DispatcherPriority.Input);
        }

        area.MouseEnter += (_, _) =>
        {
            _lit = key;
            Hover.Fade(light, on: true);
        };
        area.MouseLeave += (_, _) =>
        {
            // An area taken out of a list that is drawn anew is not left by the mouse.
            if (VisualTreeHelper.GetParent(area) is null)
            {
                return;
            }

            if (_lit == key)
            {
                _lit = null;
            }

            if (mayFade?.Invoke() ?? true)
            {
                Hover.Fade(light, on: false);
            }
        };
    }
}
