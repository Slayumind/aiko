using System.Windows;
using System.Windows.Media.Animation;

namespace Aiko.App;

/// The width of a side panel that slides to a new width with the settle of the window, as Ctrl+B
/// folds the list of sessions (D-558) and the panel of a screen (D-560). A drag sets the width at
/// once. The element clips what it holds, so its content is cut, not squeezed.
sealed class SlidingWidth(FrameworkElement element)
{
    private double _target = double.NaN;

    /// The width the element slides or stands at.
    public double Target => _target;

    public void To(double width, bool slide = true)
    {
        // The window is drawn again on every event: only a new width starts the slide.
        if (width == _target && !double.IsNaN(element.Width))
        {
            return;
        }

        _target = width;
        element.ClipToBounds = true;
        var from = double.IsNaN(element.Width) ? width : element.ActualWidth;
        if (!slide || from == width || !Motion.IsOn || !element.IsLoaded)
        {
            element.BeginAnimation(FrameworkElement.WidthProperty, null);
            element.Width = width;
            return;
        }

        var animation = new DoubleAnimation(from, width, Motion.Screen) { EasingFunction = Motion.Standard };
        animation.Completed += (_, _) =>
        {
            // A drag may have set another width meanwhile.
            if (_target == width)
            {
                element.BeginAnimation(FrameworkElement.WidthProperty, null);
                element.Width = width;
            }
        };
        element.BeginAnimation(FrameworkElement.WidthProperty, animation);
    }
}
