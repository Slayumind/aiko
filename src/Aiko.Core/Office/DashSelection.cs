using Aiko.Core.Series;

namespace Aiko.Core.Office;

/// What can be selected on the dashboard.
public enum DashPickKind
{
    /// A day or a month, by its label.
    Column,

    /// A card or a release, by its division or its line in the panel.
    Item,

    /// A deck, by its line in the table or the head of its group in a list.
    Deck,
}

/// One selection of the dashboard. Column is set for a column, Item for a card or a release, Deck
/// for a deck.
public sealed record DashPick(DashPickKind Kind, int Column = -1, PlanKey? Item = null, string? Deck = null)
{
    public static DashPick OfColumn(int column) => new(DashPickKind.Column, Column: column);

    public static DashPick OfItem(PlanKey item) => new(DashPickKind.Item, Item: item);

    public static DashPick OfDeck(string deck) => new(DashPickKind.Deck, Deck: deck);
}

/// The selection of the dashboard (D-550, DESIGN «Поведение»): a click selects, a click on the same
/// thing, on empty space or Esc clears it. The selected keeps its colour and the rest fades to
/// BarTrack. A roll of the window or a change of scale clears it. Cases:
/// spec/cases/office-dashboard.
public static class DashSelection
{
    /// A click on a thing: it is selected, or cleared when it was selected already.
    public static DashPick? Toggle(DashPick? current, DashPick picked) => current == picked ? null : picked;

    /// Whether an item stays in its colour: always without a selection.
    public static bool Lit(DashPick? pick, DashItem item) => pick?.Kind switch
    {
        null => true,
        DashPickKind.Column => item.Column == pick.Column,
        DashPickKind.Item => item.Key == pick.Item,
        _ => item.Deck == pick.Deck,
    };

    /// Whether a division stays in its colour: when any item it stands for is lit.
    public static bool Lit(DashPick? pick, DashColumn column, BarBlock block)
    {
        var items = column.Items;
        return block.Items.Any(at => Lit(pick, items[at]));
    }

    /// How many items of a column stay lit.
    public static int LitCount(DashPick? pick, DashColumn column) => column.Items.Count(item => Lit(pick, item));

    /// The number over a column: all of it, or «lit / all» while a selection dims some of it. A day
    /// that has not come has none.
    public static string CountText(DashPick? pick, DashColumn column)
    {
        if (column.Ahead)
        {
            return "";
        }

        var lit = LitCount(pick, column);
        return pick is null || column.Count == 0 || lit == column.Count
            ? column.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} / {1}", lit, column.Count);
    }

    /// What a click on a division selects: its item, or its deck when the division stands for
    /// many items of one deck (D-551).
    public static DashPick OfBlock(DashColumn column, BarBlock block) =>
        block.Items.Count == 1 ? DashPick.OfItem(column.Items[block.Items[0]].Key) : DashPick.OfDeck(block.Group ?? "");

    /// What Enter opens: the selected card or release, nothing else.
    public static PlanKey? Openable(DashPick? pick) => pick?.Kind == DashPickKind.Item ? pick.Item : null;

    /// The pairs of the keys line: V spend (D-595), Tab scale, ← back, → forward (closed on the
    /// week or month that goes now), Enter open while a card or release is selected, Esc clear while anything
    /// is, Ctrl+Shift+K search. A selected card or release puts Ctrl+Enter to session first. The
    /// line says only what can be done now, as on the Plan and a deck (D-572, D-609).
    public static IReadOnlyList<KeyPair> Keys(DashBoard board, DashPick? pick = null, bool? session = null) =>
    [
        .. KeyPairs.SessionFirst(session),
        new(InputMap.Key(InputAction.SpendView), Strings.KeysSpend),
        new(InputMap.Key(InputAction.SwitchView), Strings.PlanKeyScale),
        new(InputMap.Key(InputAction.Earlier), Strings.DashKeyBack),
        new(InputMap.Key(InputAction.Later), Strings.DashKeyForward, board.CanGoForward ? KeyTone.Normal : KeyTone.Closed),
        .. Openable(pick) is not null ? [new KeyPair(InputMap.Key(InputAction.Open), Strings.PlanKeyOpen)] : Array.Empty<KeyPair>(),
        .. pick is not null ? [new KeyPair(InputMap.Key(InputAction.Back), Strings.PlanKeyClear)] : Array.Empty<KeyPair>(),
        KeyPairs.Search,
    ];

    /// The keys line of Spend (D-595): V back to the done work, Tab the window, Esc to the done
    /// work, Ctrl+Shift+K search.
    public static IReadOnlyList<KeyPair> SpendKeys() =>
    [
        new(InputMap.Key(InputAction.SpendView), Strings.KeysDoneView),
        new(InputMap.Key(InputAction.SwitchView), Strings.KeysWindow),
        new(InputMap.Key(InputAction.Back), Strings.KeysBackToDone),
        KeyPairs.Search,
    ];

    /// The least room the columns keep beside the panel: in a narrower window a selection gives the
    /// panel the whole stage, and Esc brings the columns back (release Cyberlution).
    public const double LeastStage = 228;

    /// Whether the panel takes the whole stage: something is selected and the room left of the
    /// panel is under LeastStage. The room is the stage less the width the panel asks for, its saved
    /// width or the default, before it is kept to a share of the stage (PaneWidths), as in the mockup.
    public static bool PanelOnly(bool selected, double stage, double? saved) =>
        selected && stage - (saved ?? PaneWidths.Default(Pane.Dashboard)) < LeastStage;
}
