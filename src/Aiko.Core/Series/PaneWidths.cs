using System.Globalization;

namespace Aiko.Core.Series;

/// A side panel of the window whose width the person sets: the list of sessions on the left, and
/// the panel on the right of each screen of the Office (D-560), and the card or release of a
/// session at the right of its terminal (D-590).
public enum Pane
{
    Sessions,
    Plan,
    Decks,
    Deck,
    Dashboard,
    Search,
    Work,
}

/// Where a drag of the line of a panel ends: the panel folds away, or stands at this width.
public sealed record PaneDrop(bool Folded, double Width);

/// The rule of the width of a side panel (D-560). A drag of its line sets the width between
/// Min and MaxShare of the window; let go far under Min, the panel folds away, as Ctrl+B does.
/// A narrow window squeezes the width it shows, and the saved width stays as it was.
public static class PaneWidths
{
    /// The narrowest a panel stands: its words still read.
    public const double Min = 200;

    /// The widest a panel stands, as a share of the window: the picture keeps the larger part.
    public const double MaxShare = 0.45;

    /// A drag that ends under this width folds the panel away.
    public const double FoldBelow = 120;

    /// The width before any drag, and after a double click on the line.
    public static double Default(Pane pane) => pane == Pane.Sessions ? 252 : 280;

    /// The name of the panel in the file of the sessions: "sessions", "dashboard".
    public static string Key(Pane pane)
    {
        var name = pane.ToString();
        return char.ToLower(name[0], CultureInfo.InvariantCulture) + name[1..];
    }

    /// The width a panel shows in a window this wide: the saved one or the default, kept between
    /// Min and MaxShare of the window. A window too narrow for both still gives Min.
    public static double Shown(Pane pane, double? saved, double window) => Clamp(saved ?? Default(pane), window);

    /// The panel while its line is dragged to this width, and where it stays when the line is let go.
    public static PaneDrop Dropped(double width, double window) =>
        width < FoldBelow ? new PaneDrop(true, 0) : new PaneDrop(false, Clamp(width, window));

    /// The keys line of a screen with a panel: "Ctrl+B collapse", or "Ctrl+B expand" while the panel
    /// is folded, just before "Ctrl+Shift+K search", or at the end of a line without it.
    public static IReadOnlyList<KeyPair> WithToggle(IReadOnlyList<KeyPair> keys, bool folded)
    {
        var toggle = new KeyPair(InputMap.Key(InputAction.TogglePanel), folded ? Strings.KeysUnfold : Strings.KeysFold);
        var search = keys.ToList().FindIndex(pair => pair.Key == KeyPairs.Search.Key);
        var at = search < 0 ? keys.Count : search;
        return [.. keys.Take(at), toggle, .. keys.Skip(at)];
    }

    private static double Clamp(double width, double window)
    {
        var widest = Math.Max(Min, Math.Floor(window * MaxShare));
        return Math.Round(Math.Clamp(width, Min, widest), MidpointRounding.AwayFromZero);
    }
}
