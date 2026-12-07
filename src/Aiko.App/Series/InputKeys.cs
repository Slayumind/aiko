using System.Windows.Input;
using Aiko.Core.Series;

namespace Aiko.App;

/// A pressed key turned into an action of the input map (D-567): a screen asks for the actions it
/// offers and never reads Key.N itself. Keys are places on the keyboard, so N is the same key in a
/// Russian layout. "/" comes as text, not as a key: the search hears it there.
static class InputKeys
{
    /// The action of the key among those the screen offers, or null.
    public static InputAction? Of(KeyEventArgs e, IEnumerable<InputAction> offered) =>
        NameOf(e.Key == Key.System ? e.SystemKey : e.Key, Keyboard.Modifiers) is { } name ? InputMap.ActionOf(name, offered) : null;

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
            _ => null,
        };
        if (bare is null)
        {
            return null;
        }

        var prefix = (modifiers.HasFlag(ModifierKeys.Control) ? InputMap.Mod + "+" : "") + (modifiers.HasFlag(ModifierKeys.Shift) ? "Shift+" : "");
        return modifiers.HasFlag(ModifierKeys.Alt) ? null : prefix + bare;
    }
}
