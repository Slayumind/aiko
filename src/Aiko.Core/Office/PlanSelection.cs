using Aiko.Core.Series;

namespace Aiko.Core.Office;

/// What can be selected on the Plan.
public enum PlanPickKind
{
    /// A column, by its head.
    Column,

    /// A deck, by the head of its group in any column or its line in the panel: it is selected in
    /// every column.
    Deck,

    /// A card, in the day scale.
    Card,

    /// A release or a goal, in the month scale; in the day scale its cards stay lit.
    Release,
}

/// One selection of the Plan. Column is set for a column, Deck for a deck, Item for a card or a
/// release.
public sealed record PlanPick(PlanPickKind Kind, int Column = -1, string? Deck = null, PlanKey? Item = null)
{
    public static PlanPick OfColumn(int column) => new(PlanPickKind.Column, Column: column);

    public static PlanPick OfDeck(string deck) => new(PlanPickKind.Deck, Deck: deck);

    public static PlanPick OfCard(PlanKey card) => new(PlanPickKind.Card, Item: card);

    public static PlanPick OfRelease(PlanKey release) => new(PlanPickKind.Release, Item: release);
}

/// The selection of the Plan (DESIGN, «Поведение»): a click selects, a click on the same thing, on
/// empty space or Esc clears it. The selected stays bright and the rest fades to BarTrack. The
/// selected release stays selected when the scale changes, and a selected card selects its release
/// in the month scale (D-549). Cases: spec/cases/office-plan.
public static class PlanSelection
{
    /// A click on a thing: it is selected, or cleared when it was selected already.
    public static PlanPick? Toggle(PlanPick? current, PlanPick picked) => current == picked ? null : picked;

    /// What a click on a row selects: a card in the day scale, a release in the month scale.
    public static PlanPick OfRow(PlanRow row, PlanScale scale) =>
        scale == PlanScale.Day ? PlanPick.OfCard(row.Key) : PlanPick.OfRelease(row.Key);

    /// Whether a row stays bright: always without a selection.
    public static bool Lit(PlanPick? pick, PlanRow row, PlanScale scale) => pick?.Kind switch
    {
        null => true,
        PlanPickKind.Column => row.Column == pick.Column,
        PlanPickKind.Deck => row.Deck == pick.Deck,
        PlanPickKind.Card => scale == PlanScale.Day && row.Key == pick.Item,
        _ => scale == PlanScale.Month ? row.Key == pick.Item : row.Release == pick.Item,
    };

    /// Whether a division of a bar stays bright: a free place of the norm always, a division when
    /// any row it stands for is lit.
    public static bool Lit(PlanPick? pick, PlanColumn column, BarBlock block, PlanScale scale)
    {
        var rows = column.Rows;
        return block.Free || block.Items.Any(at => Lit(pick, rows[at], scale));
    }

    /// The selection after the scale changed, from the board of the old scale: a card becomes its
    /// release, or nothing when it has none; a column is cleared; a deck and a release stay.
    public static PlanPick? Rescale(PlanPick? pick, PlanBoard from) => pick?.Kind switch
    {
        PlanPickKind.Card => from.Find(pick.Item!)?.Release is { } release ? PlanPick.OfRelease(release) : null,
        PlanPickKind.Column => null,
        _ => pick,
    };

    /// What Enter opens: the selected card or release, nothing else.
    public static PlanKey? Openable(PlanPick? pick) => pick?.Kind is PlanPickKind.Card or PlanPickKind.Release ? pick.Item : null;

    /// The pairs of the keys line of the Plan: Tab scale, Enter open, Esc clear the selection, /
    /// search.
    public static IReadOnlyList<KeyPair> Keys() =>
    [
        new("Tab", Strings.PlanKeyScale),
        new("Enter", Strings.PlanKeyOpen),
        new("Esc", Strings.PlanKeyClear),
        KeyPairs.Search,
    ];
}
