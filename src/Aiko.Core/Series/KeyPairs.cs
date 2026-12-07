using System.Globalization;

namespace Aiko.Core.Series;

/// How a pair of the keys line looks (DESIGN, «Строка клавиш»).
public enum KeyTone
{
    /// The key muted, the verb quiet.
    Normal,

    /// The action is ready now: key and verb in ink.
    Ready,

    /// The action cannot be done yet: the pair at 45 % and its verb says how much is left.
    Closed,

    /// Delete and close: red always, so the danger shows before the press (D-552).
    Danger,
}

/// One pair of the keys line at the bottom of a screen or a window: the key and one or two words
/// of what it does. A pair is also a button: a click does what the key does. A pair that Holds
/// confirms only while the key or the mouse is held for two seconds (HoldToConfirm, D-557).
public sealed record KeyPair(string Key, string Verb, KeyTone Tone = KeyTone.Normal, bool Holds = false);

/// The pairs that come back on many screens, in the words of the strings.
public static class KeyPairs
{
    /// "Ctrl+Shift+K search": the one search of the window, in the Office and in a session (D-574).
    public static KeyPair Search => new(InputMap.Key(InputAction.Search), Strings.KeysSearch);

    /// "Ctrl+Enter to session" on a selected card or release, the same on every screen: running
    /// says that a session works on it already, and the key goes there in place of a second one.
    public static KeyPair ToSession(bool running) =>
        new(InputMap.Key(InputAction.ToSession), running ? Strings.KeysToSession : Strings.KeysSession, KeyTone.Ready);

    /// The pair of the session first when a card or a release is selected: null session means
    /// nothing is selected that a session can work on.
    public static IEnumerable<KeyPair> SessionFirst(bool? session) => session is { } running ? [ToSession(running)] : [];

    /// "Esc cancel": the way out of a question.
    public static KeyPair Cancel => new(InputMap.Key(InputAction.Back), Strings.KeysCancel);

    /// "Del delete": red always, it only opens the question.
    public static KeyPair Delete => new(InputMap.Key(InputAction.Delete), Strings.KeysDelete, KeyTone.Danger);

    /// "Enter 2s delete forever": the answer to the red strip, held for two seconds.
    public static KeyPair HoldToDelete => Held(InputMap.Key(InputAction.Open), Strings.KeysDeleteForever);

    /// "Enter 1s close": the answer to "close?" on a session row, held for one second (D-561).
    public static KeyPair HoldToClose => Held(InputMap.Key(InputAction.Open), Strings.KeysClose, HoldToConfirm.CloseLength);

    /// A red pair that confirms only while held: "Enter 2s delete", two seconds unless told.
    public static KeyPair Held(string key, string verb, TimeSpan? length = null) =>
        new(string.Format(CultureInfo.InvariantCulture, Strings.KeysHold, key, (int)(length ?? HoldToConfirm.Length).TotalSeconds), verb, KeyTone.Danger, Holds: true);

    /// A pair that is not open yet says how much is left: "D done · 4 more".
    public static KeyPair Closed(string key, string verb, int left) =>
        new(key, string.Format(CultureInfo.InvariantCulture, Strings.KeysMore, verb, left), KeyTone.Closed);
}
