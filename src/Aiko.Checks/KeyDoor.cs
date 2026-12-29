using System.Windows;
using System.Windows.Input;
using Aiko.App;
using Aiko.Core.Series;

namespace Aiko.Checks;

/// The keys of a check: a key goes into a window as a real press does, the preview first and then the
/// key itself, to the part that has the keyboard. The keys Shift, Ctrl and Alt are said by the check, so
/// what the person at the computer holds now changes nothing.
static class KeyDoor
{
    /// The key of an action. A pair of arrows is one action with two keys: turn says which.
    public static void Press(InputAction action, UIElement nowhere, int turn = 1)
    {
        var (key, modifiers) = action switch
        {
            InputAction.Pick => (turn > 0 ? Key.Down : Key.Up, ModifierKeys.None),
            InputAction.Step => (turn > 0 ? Key.Right : Key.Left, ModifierKeys.Shift),
            _ => InputKeys.KeyOf(InputMap.Key(action)) ?? throw new ArgumentException($"{action} is not one key"),
        };
        Press(key, modifiers, nowhere);
    }

    /// Nowhere takes the key when no part of its window has the keyboard.
    public static void Press(Key key, ModifierKeys modifiers, UIElement nowhere)
    {
        var held = InputKeys.HeldNow;
        InputKeys.HeldNow = () => modifiers;
        try
        {
            Send(key, nowhere, Keyboard.PreviewKeyDownEvent, Keyboard.KeyDownEvent);
        }
        finally
        {
            InputKeys.HeldNow = held;
        }
    }

    /// The key goes up: a hold ends.
    public static void Up(Key key, UIElement nowhere) => Send(key, nowhere, Keyboard.PreviewKeyUpEvent, Keyboard.KeyUpEvent);

    private static void Send(Key key, UIElement nowhere, params RoutedEvent[] events)
    {
        var window = Window.GetWindow(nowhere);
        var target = Keyboard.FocusedElement is UIElement focused && Window.GetWindow(focused) == window ? focused : nowhere;
        if (PresentationSource.FromVisual(target) is not { } source)
        {
            return;
        }

        foreach (var routed in events)
        {
            var pressed = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = routed };
            target.RaiseEvent(pressed);
            if (pressed.Handled)
            {
                return;
            }
        }
    }
}
