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
/// confirms only while the key or the mouse is held for half a second (HoldToConfirm, D-589).
public sealed record KeyPair(string Key, string Verb, KeyTone Tone = KeyTone.Normal, bool Holds = false);

/// The pairs that come back on many screens, in the words of the strings.
public static class KeyPairs
{
    /// "Ctrl+Shift+K search": the one search of the window, in the Office and in a session (D-574).
    public static KeyPair Search => new(InputMap.Key(InputAction.Search), Strings.KeysSearch);

    /// Whether a pair belongs to the window and not to its screen: the search and the fold of the
    /// column. They work on every screen, so the keys line keeps them at its right end, after the
    /// pairs of the screen, and they never come first.
    public static bool OfWindow(KeyPair pair) =>
        pair.Key == InputMap.Key(InputAction.Search) || pair.Key == InputMap.Key(InputAction.TogglePanel);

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

    /// "Space 0.5s delete forever": the answer to the red strip, held.
    public static KeyPair HoldToDelete => Held(Strings.KeysDeleteForever);

    /// "Space 0.5s close": the answer to "close?" on a session row, held (D-561).
    public static KeyPair HoldToClose => Held(Strings.KeysClose);

    /// A pair that confirms only while Space is held: "Space 0.5s delete", red unless told; the
    /// ship of a release is held too, in the tone of a step that is ready (D-591). The seconds
    /// are written in the way of the language, 0,5 in Russian.
    public static KeyPair Held(string verb, KeyTone tone = KeyTone.Danger) =>
        new(string.Format(CultureInfo.InvariantCulture, Strings.KeysHold, InputMap.Key(InputAction.Hold), Seconds(HoldToConfirm.Length)), verb, tone, Holds: true);

    private static string Seconds(TimeSpan length) =>
        length.TotalSeconds.ToString("0.#", Strings.Language == StringLanguage.Russian ? CultureInfo.GetCultureInfo("ru-RU") : CultureInfo.InvariantCulture);

    /// A pair that is not open yet says how much is left: "D done · 4 more".
    public static KeyPair Closed(string key, string verb, int left) =>
        new(key, string.Format(CultureInfo.InvariantCulture, Strings.KeysMore, verb, left), KeyTone.Closed);
}
