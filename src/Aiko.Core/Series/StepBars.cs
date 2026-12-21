namespace Aiko.Core.Series;

/// One thing of a flat bar: the group it belongs to (a deck code, empty for «Другое») and how far
/// it is done, from 0 to 1.
public sealed record BarItem(string Group, double Progress);

/// One division of a flat bar as drawn: always one item (Cyberlution), so it has no width. Item is
/// the place of that item in the list of items. Free is a place of the norm nobody took; it has no
/// group and no item.
public sealed record BarBlock(string? Group, int Level, int? Item)
{
    public bool Free => Group is null;
}

/// Progress in steps of brightness (D-551): a division is never filled in part, it is brighter the
/// nearer it is done. Rows: spec/cases/series, "steps" and "bars".
public static class StepBars
{
    /// The steps: 0, 25, 50, 75 and 100 %.
    public const int Levels = 5;

    /// The step of a progress from 0 to 1: the last quarter it has reached, so only a whole thing
    /// is at 100 %.
    public static int Level(double progress) =>
        double.IsNaN(progress) ? 0 : (int)Math.Floor((Math.Clamp(progress, 0, 1) * (Levels - 1)) + 1e-9);

    public static int Level(int done, int total) => total <= 0 ? 0 : Level((double)done / total);

    /// The step in percent, 0 to 100.
    public static int Percent(int level) => Math.Clamp(level, 0, Levels - 1) * 100 / (Levels - 1);

    /// The divisions of a column: one per item in the order given, then one per free place. A
    /// division is always one item: in a full column the divisions grow thin, they never merge
    /// (Keyline, release Cyberlution; it replaces the merge of D-551).
    public static IReadOnlyList<BarBlock> Layout(IReadOnlyList<BarItem> items, int free = 0) =>
    [
        .. items.Select((item, at) => new BarBlock(item.Group, Level(item.Progress), at)),
        .. Enumerable.Repeat(0, Math.Max(0, free)).Select(_ => new BarBlock(null, 0, null)),
    ];
}
