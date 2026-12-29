using System.Windows.Input;
using Aiko.Core.Series;

namespace Aiko.App;

/// A pressed key turned into an action of the input map (D-567): a screen asks for the actions it
/// offers and never reads Key.N itself. Keys are places on the keyboard, so N is the same key in a
/// Russian layout. Every key the window reacts to goes through here (D-576); a guard in the tests
/// finds a Key.X compared anywhere else.
static class InputKeys
{
    /// The modifiers held now, the one place that asks the keyboard. A test says them itself: it sends
    /// a key, and Shift under the hand of the person at this computer must not change it.
    public static ModifierKeys Held => HeldNow();

    internal static Func<ModifierKeys> HeldNow { get; set; } = () => Keyboard.Modifiers;

    /// Whether the key, with the modifiers held now, is the key of the action.
    public static bool Is(KeyEventArgs e, InputAction action) => Of(e, [action]) == action;

    /// Whether the key, whatever modifiers are held, is the key of the action: Enter of «open» in a
    /// field that reads Shift itself.
    public static bool IsKey(Key key, InputAction action) => NameOf(key, ModifierKeys.None) == InputMap.Key(action);

    /// Takes the keyboard out of a field and gives it to the window, so the next key still reaches
    /// the screen. Keyboard.ClearFocus leaves the keyboard with nobody: the window then hears no key
    /// until a click, as the first run in the sandbox showed (12.12).
    public static void LeaveField(System.Windows.DependencyObject field)
    {
        if (System.Windows.Window.GetWindow(field) is { } window)
        {
            // The window remembers its last field and would hand the keyboard straight back to it.
            FocusManager.SetFocusedElement(window, null);
            Keyboard.Focus(window);
        }
    }

    /// The key pressed: with Alt held Windows reports Key.System and the key itself in SystemKey.
    public static Key Pressed(KeyEventArgs e) => e.Key == Key.System ? e.SystemKey : e.Key;

    /// A key that only changes another one, such as Ctrl or Shift.
    public static bool IsModifier(Key key) =>
        key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin;

    /// Backspace in a line typed without a field, such as the query of the search: it takes a
    /// letter away, and with Ctrl a word. Typing, not an action of the map.
    public static bool IsErase(Key key) => key == Key.Back;

    /// The step of the key of «pick» through a list: up −1, down +1, another key 0.
    public static int Step(Key key) => key switch
    {
        Key.Up => -1,
        Key.Down => 1,
        _ => 0,
    };

    /// The step of the key of «step» along a row: left −1, right +1 (D-588).
    public static int Turn(Key key) => key == Key.Left ? -1 : 1;

    /// The name of a key in the table of the window keys (TerminalKeys): Comma, Plus, Minus, Enter, a
    /// digit or a letter.
    public static string WindowName(Key key) => key switch
    {
        Key.OemComma => "Comma",
        Key.Enter => "Enter",
        Key.OemPlus or Key.Add => "Plus",
        Key.OemMinus or Key.Subtract => "Minus",
        >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
        >= Key.NumPad0 and <= Key.NumPad9 => ((char)('0' + (key - Key.NumPad0))).ToString(),
        _ => key.ToString(),
    };

    /// The key of an action that is one key, for a window that hears keys before WPF: F2.
    public static Key KeyOfAction(InputAction action) => KeyOf(InputMap.Key(action))?.Key ?? Key.None;

    /// The action of the key among those the screen offers, or null.
    public static InputAction? Of(KeyEventArgs e, IEnumerable<InputAction> offered) =>
        NameOf(e.Key == Key.System ? e.SystemKey : e.Key, Held) is { } name ? InputMap.ActionOf(name, offered) : null;

    /// The key a pair answers to. A held pair writes its seconds beside the key, "Space 0.5s", and
    /// that is no name of a key: read as one, the question before a quit never heard Space.
    public static (Key Key, ModifierKeys Modifiers)? KeyOf(KeyPair pair) =>
        pair.Holds ? KeyOf(InputMap.Key(InputAction.Hold)) : KeyOf(pair.Key);

    /// The place of a key on the keyboard for a name of the map, "Del" or "Ctrl+Shift+T"; null for
    /// a name that is not one key, as "↑↓" or "/".
    public static (Key Key, ModifierKeys Modifiers)? KeyOf(string name)
    {
        var modifiers = ModifierKeys.None;
        var rest = name;
        if (rest.StartsWith(InputMap.Mod + "+", StringComparison.Ordinal))
        {
            modifiers |= ModifierKeys.Control;
            rest = rest[(InputMap.Mod.Length + 1)..];
        }

        if (rest.StartsWith("Shift+", StringComparison.Ordinal))
        {
            modifiers |= ModifierKeys.Shift;
            rest = rest["Shift+".Length..];
        }

        Key? key = rest switch
        {
            "Enter" => Key.Enter,
            "Esc" => Key.Escape,
            "Tab" => Key.Tab,
            "←" => Key.Left,
            "→" => Key.Right,
            "Del" => Key.Delete,
            "Space" => Key.Space,
            "F2" => Key.F2,
            [var letter] when letter is >= 'A' and <= 'Z' => Key.A + (letter - 'A'),
            [var digit] when digit is >= '1' and <= '9' => Key.D1 + (digit - '1'),
            _ => null,
        };
        return key is { } k ? (k, modifiers) : null;
    }

    /// The name of a key as the keys line writes it, "Ctrl+Shift+T" or "N"; null for a key the map
    /// has no use for.
    public static string? NameOf(Key key, ModifierKeys modifiers)
    {
        var bare = key switch
        {
            Key.Enter => "Enter",
            Key.Escape => "Esc",
            Key.Tab => "Tab",
            Key.Left => "←",
            Key.Right => "→",
            Key.Up or Key.Down => "↑↓",
            Key.Delete => "Del",
            Key.Space => "Space",
            Key.F2 => "F2",
            >= Key.A and <= Key.Z => key.ToString(),
            >= Key.D1 and <= Key.D9 => ((char)('1' + (key - Key.D1))).ToString(),
            _ => null,
        };
        if (bare is null)
        {
            return null;
        }

        // Shift with ← or → is one action, «step», named as the pair: "Shift+←→".
        if (key is Key.Left or Key.Right && modifiers == ModifierKeys.Shift)
        {
            return InputMap.Key(Aiko.Core.Series.InputAction.Step);
        }

        var prefix = (modifiers.HasFlag(ModifierKeys.Control) ? InputMap.Mod + "+" : "") + (modifiers.HasFlag(ModifierKeys.Shift) ? "Shift+" : "");
        return modifiers.HasFlag(ModifierKeys.Alt) ? null : prefix + bare;
    }
}
