using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Aiko.App;

/// Shift with the mouse wheel scrolls a board sideways, as in a browser: WPF scrolls a ScrollViewer
/// only up and down with the wheel. Every board that is wider than its stage takes it here, so they
/// all scroll the same way (D-588).
static class SidewaysWheel
{
    /// One notch of the wheel (a delta of 120) moves the board 48 pixels; a fine wheel or a touchpad
    /// sends smaller deltas and moves it in smaller steps.
    private const double Notch = 48;
    private const double NotchDelta = 120;

    /// Shift+wheel over any of the areas scrolls the board sideways: the board itself and the row
    /// of its heads, which rides the same offset.
    public static void Attach(ScrollViewer board, params FrameworkElement[] areas)
    {
        foreach (var area in areas.Prepend(board))
        {
            area.PreviewMouseWheel += (_, e) =>
            {
                if (Keyboard.Modifiers != ModifierKeys.Shift || board.ScrollableWidth <= 0)
                {
                    return;
                }

                board.ScrollToHorizontalOffset(board.HorizontalOffset - (e.Delta * Notch / NotchDelta));
                e.Handled = true;
            };
        }
    }
}
