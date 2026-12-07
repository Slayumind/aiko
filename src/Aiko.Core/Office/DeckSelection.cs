using Aiko.Core.Series;

namespace Aiko.Core.Office;

/// What can be selected on the deck screen: a card, or a release or a goal by the head of its group
/// or its line in the panel.
public enum DeckPickKind
{
    Card,
    Release,
}

/// One selection of the deck screen, by the number of the card or the release in its environment.
public sealed record DeckPick(DeckPickKind Kind, int Number)
{
    public static DeckPick OfCard(int card) => new(DeckPickKind.Card, card);

    public static DeckPick OfRelease(int release) => new(DeckPickKind.Release, release);
}

/// What Esc does on the decks screens.
public enum DeckEscape
{
    /// Clears the selection.
    Clear,

    /// Goes from a deck back to the register.
    ToRegister,

    /// Nothing to do here: the window takes the key.
    PassOn,
}

/// The selection of the register and of a deck (D-554, DESIGN «Поведение»): a click selects, a
/// click on the same thing or on empty space clears it; the selected stays bright and the rest fades
/// to BarTrack. Enter opens the selected. Esc clears the selection first, then goes from a deck to
/// the register. Cases: spec/cases/office-decks.
public static class DeckSelection
{
    /// A click on a thing: it is selected, or cleared when it was selected already.
    public static T? Toggle<T>(T? current, T picked)
        where T : class => Equals(current, picked) ? null : picked;

    /// Whether the selected card or release is on the deck: a card that moved to another deck or a
    /// release deleted is no longer selected.
    public static bool On(DeckPick? pick, DeckBoard board) => pick?.Kind switch
    {
        null => true,
        DeckPickKind.Card => board.Find(pick.Number) is not null,
        _ => board.Releases.Concat(board.Shipped).Any(release => release.Number == pick.Number),
    };

    /// Whether a deck of the register stays bright: always without a selection.
    public static bool Lit(DeckId? deck, DeckLine line) => deck is null || line.Id == deck;

    /// Whether a card of a deck stays bright: the selected card, or every card of the selected
    /// release.
    public static bool Lit(DeckPick? pick, DeckCard card) => pick?.Kind switch
    {
        null => true,
        DeckPickKind.Card => card.Card.Number == pick.Number,
        _ => card.Group == pick.Number,
    };

    /// Whether the head of a group is the selected release.
    public static bool Selected(DeckPick? pick, DeckGroup group) =>
        pick is { Kind: DeckPickKind.Release } && group.Release?.Number == pick.Number;

    public static DeckEscape Escape(bool selected, bool onDeck) =>
        selected ? DeckEscape.Clear : onDeck ? DeckEscape.ToRegister : DeckEscape.PassOn;

    /// The keys line of the register: Enter open (the deck, when one is selected), N new deck, Esc
    /// clear only with a selection, Ctrl+Shift+K search.
    public static IReadOnlyList<KeyPair> RegisterKeys(bool selected) =>
    [
        new(InputMap.Key(InputAction.Open), selected ? Strings.DecksKeyOpenDeck : Strings.PlanKeyOpen),
        new(InputMap.Key(InputAction.New), Strings.DecksKeyNewDeck),
        .. selected ? [new KeyPair(InputMap.Key(InputAction.Back), Strings.PlanKeyClear)] : Array.Empty<KeyPair>(),
        KeyPairs.Search,
    ];

    /// The keys line of a deck: Enter open, N new card, R new release (new goal in an area), E edit
    /// the deck, Esc clear or back to the decks, Ctrl+Shift+T a new empty session in the folder of the
    /// deck, the key of a new session everywhere (D-565), Ctrl+Shift+K search. A selected card or
    /// release puts Ctrl+Enter to session first.
    public static IReadOnlyList<KeyPair> DeckKeys(bool selected, bool area = false, bool? session = null) =>
    [
        .. KeyPairs.SessionFirst(session),
        new(InputMap.Key(InputAction.Open), Strings.PlanKeyOpen),
        new(InputMap.Key(InputAction.New), Strings.DeckKeyNewCard),
        new(InputMap.Key(InputAction.NewRelease), area ? Strings.KeysNewGoal : Strings.KeysNewRelease),
        new(InputMap.Key(InputAction.Edit), Strings.DeckKeyEdit),
        new(InputMap.Key(InputAction.Back), selected ? Strings.PlanKeyClear : Strings.DeckKeyBack),
        new(InputMap.Key(InputAction.NewSession), Strings.DeckKeySession),
        KeyPairs.Search,
    ];
}
