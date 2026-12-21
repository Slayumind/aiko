using Aiko.Core.Series;

namespace Aiko.Core.Office;

/// The two scales of a deck (D-595): cards by the five horizons, or releases by the row of a release.
public enum DeckScale
{
    Day,
    Month,
}

/// The four columns of a deck by months: the row of a release (D-575).
public enum DeckMonth
{
    ThisMonth,
    NextMonth,
    Later,
    Shipped,
}

/// One release in a deck by months: its criteria and cards, and the bar of its criteria in the
/// colour of the deck. A shipped release has no bar, only the day it shipped.
public sealed record DeckMonthRow(OfficeRelease Release, int Ticked, int Criteria, int CardsDone, int Cards)
{
    public bool Shipped => Release.Shipped;

    public DateOnly? ShippedOn => Release.ShippedAt is { } at ? DateOnly.FromDateTime(at.Date) : null;

    /// One division per criterion, lit when ticked; none for a shipped release or one with no
    /// criteria: an empty period has no bar (D-595).
    public IReadOnlyList<BarBlock> Bar => Shipped || Criteria == 0
        ? []
        : StepBars.Layout([.. Release.Criteria.Select(c => new BarItem(Release.Deck, c.Done ? 1 : 0))]);
}

/// One column of the deck by months.
public sealed record DeckMonthColumn(DeckMonth When, IReadOnlyList<DeckMonthRow> Rows)
{
    /// The bar over the column (AIKO-762): one division per release, as bright as the share of its
    /// ticked criteria, as a month of the Plan.
    public IReadOnlyList<BarBlock> Bar => StepBars.Layout([.. Rows.Select(row => new BarItem(row.Release.Deck, row.Criteria == 0 ? 0 : (double)row.Ticked / row.Criteria))]);

    /// The release after this one, null for the last or for a release of another column: a release
    /// let go before it stays where it was.
    public int? Next(int release) =>
        Rows.SkipWhile(row => row.Release.Number != release).Skip(1).FirstOrDefault()?.Release.Number;
}

/// A deck by months (D-595): the releases of the deck in this month, the next one, later, and the
/// shipped ones from the newest. Rows: spec/cases/office-decks, "months".
public static class DeckMonths
{
    public static readonly DeckMonth[] Columns = [DeckMonth.ThisMonth, DeckMonth.NextMonth, DeckMonth.Later, DeckMonth.Shipped];

    public static IReadOnlyList<DeckMonthColumn> Board(OfficeData office, string deck, DateOnly today) =>
        [.. Columns.Select(when => new DeckMonthColumn(when, [.. Releases(office, deck, when, today).Select(release => Row(office, release))]))];

    /// The row of a release from its numbers in the Office.
    public static DeckMonthRow Row(OfficeData office, OfficeRelease release)
    {
        var (done, all) = OfficeReleases.Progress(office, release.Number);
        return new DeckMonthRow(release, release.Criteria.Count(c => c.Done), release.Criteria.Count, done, all);
    }

    /// The column a release stands in on the deck by months.
    public static DeckMonth ColumnOf(OfficeRelease release, DateOnly today) =>
        release.Shipped ? DeckMonth.Shipped : (DeckMonth)OfficeReleases.ColumnOf(release, today);

    private static IEnumerable<OfficeRelease> Releases(OfficeData office, string deck, DeckMonth when, DateOnly today) =>
        when == DeckMonth.Shipped
            ? office.Releases.Where(r => r.Deck == deck && r.Shipped).OrderByDescending(r => r.ShippedAt)
            : OfficeReleases.Column(office, (RoadmapColumn)when, today, deck);
}
