using System.Globalization;
using Aiko.Core.Series;

namespace Aiko.Core.Office;

/// What a pair of the keys line of a card or release window does.
public enum DocumentAction
{
    /// Starts a session for the card or the release, or goes to the one linked to it.
    Session,

    /// Selects the neighbour row of the screen: the screen does it, not the page (D-585).
    Neighbor,

    /// One step of the card or release along its row: the screen does it, as for a neighbour (D-588).
    Step,

    /// Opens the field of a new comment.
    Comment,

    /// Copies the draft of the notes of a shipped release.
    CopyNotes,

    /// Puts the caret into the title.
    Edit,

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

    /// The answer to the strip, Space held half a second (D-589).
    DeleteForever,

    /// Takes the strip away; in a new release or deck, closes it unmade.
    Cancel,

    /// Makes the new release or deck that is typed.
    Create,

    Close,
}

/// One pair of the keys line and what it does. A Closed pair says how much is left and does
/// nothing yet.
public sealed record DocumentKey(KeyPair Pair, DocumentAction Action)
{
    public bool Open => Pair.Tone != KeyTone.Closed;
}

/// What the keys line of a card needs to know: how many items of the checklist are open, whether
/// the card is done, whether a session works on it, and whether the red strip asks before a delete.
public sealed record CardWindowState(int Open, bool Done, bool InSession, bool Deleting);

/// The same for a release or a goal: its criteria, whether it is shipped (reached), whether it is a
/// goal of an area, whether a session works on it and whether the strip asks.
public sealed record ReleaseWindowState(int Criteria, int Open, bool Shipped, bool Goal, bool InSession, bool Deleting);

/// The keys line of a card or a release in the panel (mock-go, D-579, D-585): which pairs it has,
/// which are ready and which say how much is left, and the words of the red strip. An item of a
/// checklist or a criterion is ticked by a click; ↑↓ select the neighbour row of the screen. Rows:
/// spec/cases/document-keys.
public static class DocumentKeys
{
    /// "Ctrl+Enter to session", "↑↓ card", "Shift+←→ move", done, "C comment", "E edit",
    /// "A archive", "Del delete", "Esc clear" (mock-go, D-588). A done card goes back ("D not done")
    /// and takes no step; its checklist stays as it was done. Done waits for the whole checklist and
    /// says how many items are open.
    public static IReadOnlyList<DocumentKey> Card(CardWindowState card)
    {
        if (card.Deleting)
        {
            return Asking;
        }

        var keys = new List<DocumentKey> { SessionKey(card.InSession), NeighborKey(Strings.KeysCard) };
        if (!card.Done)
        {
            keys.Add(StepKey);
        }

        keys.Add(card.Done
            ? new(new KeyPair(InputMap.Key(InputAction.Done), Strings.KeysUndone), DocumentAction.Undone)
            : new(Waiting(InputMap.Key(InputAction.Done), Strings.KeysDone, card.Open), DocumentAction.Done));
        keys.Add(new(InputMap.Pair(InputAction.Comment, Strings.KeysComment), DocumentAction.Comment));
        keys.Add(EditKey);
        keys.Add(ArchiveKey);
        keys.Add(new(KeyPairs.Delete, DocumentAction.Delete));
        keys.Add(CloseKey);
        return keys;
    }

    /// "Ctrl+Enter to session", "↑↓ release", "Shift+←→ move", ship, "E edit", "Del delete",
    /// "Esc clear". Ship waits for every criterion (D-515); a shipped release only opens its deck.
    public static IReadOnlyList<DocumentKey> Release(ReleaseWindowState release)
    {
        if (release.Deleting)
        {
            return Asking;
        }

        if (release.Shipped)
        {
            // A goal of an area has no notes to write (D-591).
            return release.Goal
                ? [new(new KeyPair(InputMap.Key(InputAction.Open), Strings.KeysDeck), DocumentAction.Deck), CloseKey]
                : [new(InputMap.Pair(InputAction.CopyNotes, Strings.KeysNotes), DocumentAction.CopyNotes), new(new KeyPair(InputMap.Key(InputAction.Open), Strings.KeysDeck), DocumentAction.Deck), CloseKey];
        }

        var keys = new List<DocumentKey> { SessionKey(release.InSession), NeighborKey(release.Goal ? Strings.KeysGoal : Strings.KeysRelease), StepKey };
        // Ship is held, as a delete is, but green: a decision, not a danger (D-591).
        var ship = release.Goal ? Strings.KeysReach : Strings.KeysShip;
        keys.Add(new(release.Open > 0 ? KeyPairs.Closed(InputMap.Key(InputAction.Hold), ship, release.Open) : KeyPairs.Held(ship, KeyTone.Ready), DocumentAction.Ship));
        keys.Add(EditKey);
        keys.Add(new(KeyPairs.Delete, DocumentAction.Delete));
        keys.Add(CloseKey);
        return keys;
    }

    /// The action of a key pressed in the panel: "Ctrl+Enter", "↑↓", "D", "C", "E", "Space", "A", "Del"
    /// or "Esc". A held pair answers to its key too ("Enter 2s"). Null when the line has no open
    /// pair for it.
    /// A new release or deck before it is made: «Enter create · Esc cancel», create closed while
    /// it has no name. The forms had the buttons Cancel and Create (D-609).
    public static IReadOnlyList<DocumentKey> Draft(bool named) =>
    [
        new(new KeyPair(InputMap.Key(InputAction.Open), Strings.KeysCreate, named ? KeyTone.Normal : KeyTone.Closed), DocumentAction.Create),
        new(KeyPairs.Cancel, DocumentAction.Cancel),
    ];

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

    /// A decision is read only: Esc is its one pair (D-644).
    public static IReadOnlyList<DocumentKey> Decision => [CloseKey];

    /// The pairs of a page opened from the words of another one: Esc says it goes back (D-644).
    public static IReadOnlyList<DocumentKey> Followed(IReadOnlyList<DocumentKey> keys) =>
        [.. keys.Select(key => key.Action == DocumentAction.Close ? key with { Pair = key.Pair with { Verb = Strings.SearchKeyBack } } : key)];

    /// The pairs of a release whole in the main zone (D-595): no list stands beside it, so there is no
    /// neighbour to step to, and Esc goes back.
    public static IReadOnlyList<DocumentKey> Whole(IReadOnlyList<DocumentKey> keys) =>
        [.. Followed(keys).Where(key => key.Action != DocumentAction.Neighbor)];

    private static IReadOnlyList<DocumentKey> Asking =>
        [new(KeyPairs.HoldToDelete, DocumentAction.DeleteForever), new(KeyPairs.Cancel, DocumentAction.Cancel)];

    private static DocumentKey EditKey => new(InputMap.Pair(InputAction.Edit, Strings.KeysEdit), DocumentAction.Edit);

    /// "↑↓ card": the neighbour row of the screen, the same key as on the screen without a selection.
    private static DocumentKey NeighborKey(string row) => new(InputMap.Pair(InputAction.Pick, row), DocumentAction.Neighbor);

    /// "Shift+←→ move": one step along the row of horizons or of months (D-588).
    private static DocumentKey StepKey => new(InputMap.Pair(InputAction.Step, Strings.KeysStep), DocumentAction.Step);

    private static DocumentKey ArchiveKey => new(new KeyPair(InputMap.Key(InputAction.Archive), Strings.KeysArchive), DocumentAction.Archive);

    /// "Esc clear": the card stands in the panel of the selection, and Esc clears it (D-579).
    private static DocumentKey CloseKey => new(new KeyPair(InputMap.Key(InputAction.Back), Strings.PlanKeyClear), DocumentAction.Close);

    /// "Ctrl+Enter to session", as on every list (KeyPairs.ToSession).
    private static DocumentKey SessionKey(bool inSession) => new(KeyPairs.ToSession(inSession), DocumentAction.Session);

    /// Ready when nothing is left, otherwise closed with the count: "D done · 4 more".
    private static KeyPair Waiting(string key, string verb, int left) =>
        left > 0 ? KeyPairs.Closed(key, verb, left) : new KeyPair(key, verb, KeyTone.Ready);

    private static string Counted(int count, string one, string few, string many) => Format(Form(count, one, few, many), count);

    /// The word under the count of cards in the summary of a ship: «карточек» (D-591).
    public static string ShipCards(int cards) => Form(cards, Strings.OfficeShipCardsOne, Strings.OfficeShipCardsFew, Strings.OfficeShipCardsMany);

    /// The words under the count of days: «дней · с 25 ноября»; from is the day already written.
    public static string ShipDays(int days, string from) => Format(Form(days, Strings.OfficeShipDaysOne, Strings.OfficeShipDaysFew, Strings.OfficeShipDaysMany), from);

    private static string Form(int count, string one, string few, string many) => CountForms.InLanguage(count) switch
    {
        CountForm.One => one,
        CountForm.Few => few,
        _ => many,
    };

    private static string Format(string text, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, text, arguments);
}
