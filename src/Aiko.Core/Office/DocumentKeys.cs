using System.Globalization;
using Aiko.Core.Series;

namespace Aiko.Core.Office;

/// What a pair of the keys line of a card or release window does.
public enum DocumentAction
{
    /// Starts a session for the card or the release, or goes to the one linked to it.
    Session,

    /// Ticks or unticks the current item of the checklist, or the current criterion.
    Tick,

    Done,
    Undone,

    /// Ships a release, or marks a goal reached.
    Ship,

    /// Opens the deck of a shipped release.
    Deck,

    /// Moves the card to the archive, from where the search brings it back (D-555).
    Archive,

    /// Asks with the red strip before a delete.
    Delete,

    /// The answer to the strip, held for two seconds.
    DeleteForever,

    /// Takes the strip away.
    Cancel,

    Close,
}

/// One pair of the keys line and what it does. A Closed pair says how much is left and does
/// nothing yet.
public sealed record DocumentKey(KeyPair Pair, DocumentAction Action)
{
    public bool Open => Pair.Tone != KeyTone.Closed;
}

/// What the keys line of a card window needs to know: how many items the checklist has and how
/// many are open, whether the card is done, whether a session works on it, and whether the red
/// strip asks before a delete.
public sealed record CardWindowState(int Items, int Open, bool Done, bool InSession, bool Deleting);

/// The same for a release or a goal: its criteria, whether it is shipped (reached), whether it is a
/// goal of an area, whether a session works on it and whether the strip asks.
public sealed record ReleaseWindowState(int Criteria, int Open, bool Shipped, bool Goal, bool InSession, bool Deleting);

/// The keys line of the card and release windows (mock-cw2, mock-rw2, D-553): which pairs it has,
/// which are ready and which say how much is left, and the words of the red strip. Rows:
/// spec/cases/document-keys.
public static class DocumentKeys
{
    /// "Enter session" … "Esc close". A done card goes back ("D not done"); its checklist stays as
    /// it was done. Done waits for the whole checklist and says how many items are open.
    public static IReadOnlyList<DocumentKey> Card(CardWindowState card)
    {
        if (card.Deleting)
        {
            return Asking;
        }

        var keys = new List<DocumentKey> { SessionKey(card.InSession) };
        if (card.Done)
        {
            keys.Add(new(new KeyPair(InputMap.Key(InputAction.Done), Strings.KeysUndone), DocumentAction.Undone));
        }
        else
        {
            if (card.Items > 0)
            {
                keys.Add(new(new KeyPair(InputMap.Key(InputAction.Tick), Strings.KeysItem), DocumentAction.Tick));
            }

            keys.Add(new(Waiting(InputMap.Key(InputAction.Done), Strings.KeysDone, card.Open), DocumentAction.Done));
        }

        keys.Add(ArchiveKey);
        keys.Add(new(KeyPairs.Delete, DocumentAction.Delete));
        keys.Add(CloseKey);
        return keys;
    }

    /// "Enter session" … "Esc close". Ship waits for every criterion (D-515); a shipped release
    /// only opens its deck.
    public static IReadOnlyList<DocumentKey> Release(ReleaseWindowState release)
    {
        if (release.Deleting)
        {
            return Asking;
        }

        if (release.Shipped)
        {
            return [new(new KeyPair(InputMap.Key(InputAction.Open), Strings.KeysDeck), DocumentAction.Deck), CloseKey];
        }

        var keys = new List<DocumentKey> { SessionKey(release.InSession) };
        if (release.Criteria > 0)
        {
            keys.Add(new(new KeyPair(InputMap.Key(InputAction.Tick), Strings.KeysCriterion), DocumentAction.Tick));
        }

        keys.Add(new(Waiting(InputMap.Key(InputAction.Ship), release.Goal ? Strings.KeysReach : Strings.KeysShip, release.Open), DocumentAction.Ship));
        keys.Add(new(KeyPairs.Delete, DocumentAction.Delete));
        keys.Add(CloseKey);
        return keys;
    }

    /// "C comment" at the head of the comments once there are some; before, the empty list says C
    /// itself. The keys line has no room for it in a window of 640.
    public static KeyPair? CommentPair(int comments) => comments > 0 ? new KeyPair(InputMap.Key(InputAction.Comment), Strings.KeysComment) : null;

    /// The action of a key pressed in the window: "Enter", "Space", "D", "S", "A", "Del" or "Esc". A
    /// held pair answers to its key too ("Enter 2s"). Null when the line has no open pair for it.
    public static DocumentAction? ActionOf(IReadOnlyList<DocumentKey> keys, string key) =>
        keys.FirstOrDefault(k => k.Open && (k.Pair.Key == key || (k.Pair.Holds && k.Pair.Key.StartsWith(key + " ", StringComparison.Ordinal))))?.Action;

    /// The words of the red strip before a card goes: {0} stays for the name, drawn in ink.
    public static string CardDeleteWords => Strings.OfficeCardDeleteStrip;

    /// The words of the red strip before a release or a goal goes: what goes with it, and the
    /// cards that stay in the deck without it (D-515). {0} stays for the name.
    public static string ReleaseDeleteWords(int criteria, int cards, bool goal)
    {
        var name = criteria > 0
            ? Format(goal ? Strings.OfficeGoalDeleteStrip : Strings.OfficeReleaseDeleteStrip, "{0}", Counted(criteria, Strings.OfficeCriteriaOne, Strings.OfficeCriteriaFew, Strings.OfficeCriteriaMany))
            : goal ? Strings.OfficeGoalDeleteStripBare : Strings.OfficeReleaseDeleteStripBare;
        if (cards <= 0)
        {
            return name;
        }

        var stay = Format(Form(cards, Strings.OfficeStayOne, Strings.OfficeStayFew, Strings.OfficeStayMany), cards, goal ? Strings.OfficeWithoutGoal : Strings.OfficeWithoutRelease);
        return name + " " + stay;
    }

    /// A name in the quotes of the language: «Winter Route».
    public static string Quoted(string name) => Format(Strings.OfficeQuoted, name);

    /// The session that works on a card or a release: its environment and how long it has worked
    /// on it, "Aiko · 12 m".
    public static string Session(string environment, TimeSpan running) => environment + " · " + CardText.Span(running);

    private static IReadOnlyList<DocumentKey> Asking =>
        [new(KeyPairs.HoldToDelete, DocumentAction.DeleteForever), new(KeyPairs.Cancel, DocumentAction.Cancel)];

    private static DocumentKey ArchiveKey => new(new KeyPair(InputMap.Key(InputAction.Archive), Strings.KeysArchive), DocumentAction.Archive);

    private static DocumentKey CloseKey => new(new KeyPair(InputMap.Key(InputAction.Back), Strings.KeysClose), DocumentAction.Close);

    /// "Enter to session" when a session works on it already: the key goes there instead of
    /// starting a second one.
    private static DocumentKey SessionKey(bool inSession) =>
        new(new KeyPair(InputMap.Key(InputAction.Open), inSession ? Strings.KeysToSession : Strings.KeysSession), DocumentAction.Session);

    /// Ready when nothing is left, otherwise closed with the count: "D done · 4 more".
    private static KeyPair Waiting(string key, string verb, int left) =>
        left > 0 ? KeyPairs.Closed(key, verb, left) : new KeyPair(key, verb, KeyTone.Ready);

    private static string Counted(int count, string one, string few, string many) => Format(Form(count, one, few, many), count);

    private static string Form(int count, string one, string few, string many) => CountForms.InLanguage(count) switch
    {
        CountForm.One => one,
        CountForm.Few => few,
        _ => many,
    };

    private static string Format(string text, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, text, arguments);
}
