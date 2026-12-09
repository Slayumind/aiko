using Aiko.Core.Series;

namespace Aiko.Core.Office;

/// The two scales of the Plan (D-549): cards by days of this week, releases and goals by months.
public enum PlanScale
{
    Day,
    Month,
}

/// The Office of one environment as the Plan sees it, under the name of the environment. Sessions
/// gives the sign of an open session by its id (OfficeSessions.SignOf), null without a window.
public sealed record PlanOffice(string Environment, OfficeData Office)
{
    public Func<string, StateSign?>? Sessions { get; init; }
}

/// A card or a release of one environment: each environment counts its own numbers.
public sealed record PlanKey(string Environment, int Number);

/// One row of the Plan: a card in the day scale, a release or a goal in the month scale. Deck is
/// the deck code, empty for a card without a deck («Другое»). Ticked and Total count the checklist
/// of a card or the criteria of a release. Release is the release of a card, or the release itself.
public sealed record PlanRow(
    PlanKey Key,
    string Deck,
    int Column,
    double Order,
    string Title,
    StateSign? Sign,
    int Ticked,
    int Total,
    bool Goal,
    PlanKey? Release)
{
    public bool Done => Sign == StateSign.Done;
}

/// The rows of one deck in one column.
public sealed record PlanGroup(string Deck, IReadOnlyList<PlanRow> Rows);

/// One column: its groups in the deck order of the scale, how many rows it holds and how many are
/// done, the norm of the day when it has one, and its flat bar. The items of a bar block are places
/// in Rows.
public sealed record PlanColumn(int Index, IReadOnlyList<PlanGroup> Groups, int? Norm, IReadOnlyList<BarBlock> Bar)
{
    public IReadOnlyList<PlanRow> Rows => [.. Groups.SelectMany(group => group.Rows)];

    public int Count => Groups.Sum(group => group.Rows.Count);

    public int Done => Groups.Sum(group => group.Rows.Count(row => row.Done));

    /// More taken than the norm: the count is said in the colour of waiting, never refused (D-491).
    public bool Over => Norm is { } norm && Count > norm;
}

/// The Plan in one scale: three columns, the deck order of the whole scale and the norm of the day
/// of all environments.
public sealed record PlanBoard(PlanScale Scale, IReadOnlyList<PlanColumn> Columns, IReadOnlyList<string> Decks, int Norm)
{
    public IReadOnlyList<PlanRow> Rows => [.. Columns.SelectMany(column => column.Rows)];

    public PlanRow? Find(PlanKey key) => Rows.FirstOrDefault(row => row.Key == key);
}

/// The Plan (D-549): in the day scale the cards of all environments for today, tomorrow and the
/// week, the near part of the row (D-588); in the month scale the releases and goals for this month, the next one and later. A
/// release not shipped in its month stands in this month without a mark (D-551). Rows are grouped
/// by deck, in one order for the whole scale: the biggest deck first, «Другое» last. Over today and
/// tomorrow stands the norm of the day of all environments (D-491). Cases: spec/cases/office-plan.
public static class OfficePlan
{
    public static readonly Horizon[] Days = OfficeDay.Near;

    public static readonly RoadmapColumn[] Months = [RoadmapColumn.ThisMonth, RoadmapColumn.NextMonth, RoadmapColumn.Later];

    public static PlanBoard Board(IReadOnlyList<PlanOffice> offices, PlanScale scale, DateOnly today)
    {
        var rows = scale == PlanScale.Day ? offices.SelectMany(CardRows).ToList() : offices.SelectMany(o => ReleaseRows(o, today)).ToList();
        var decks = DeckOrder(rows);
        var norm = offices.Sum(o => o.Office.DailyNorm);
        var columns = Enumerable.Range(0, Days.Length)
            .Select(index => Column(rows, decks, scale, index, scale == PlanScale.Day && Days[index] != Horizon.Week ? norm : null))
            .ToList();
        return new PlanBoard(scale, columns, decks, norm);
    }

    /// On Sunday the week is over: «На неделе» stands only while it still holds a card. It is
    /// the last column, so the numbers of the others stay as they are (D-567).
    public static bool Hides(PlanScale scale, PlanColumn column, DateOnly today) =>
        scale == PlanScale.Day && Days[column.Index] == Horizon.Week && today.DayOfWeek == DayOfWeek.Sunday && column.Count == 0;

    /// A row dragged into a column: a card goes to that horizon, a release to that month, above the
    /// row before or at the end. The owner moves them.
    public static OfficeResult Move(OfficeData office, PlanScale scale, int number, int column, DateTimeOffset now, int? before = null) =>
        scale == PlanScale.Day
            ? OfficeCards.Move(office, number, Days[column], now, before)
            : OfficeReleases.Plan(office, number, Months[column], DateOnly.FromDateTime(now.DateTime), OfficeActor.Owner, before);

    /// Shift+←→ on the Plan (D-588): a card one step along the row, so past Week it leaves the Plan
    /// for Later; a release one column of the roadmap. The owner moves them.
    public static OfficeResult Step(OfficeData office, PlanScale scale, int number, int direction, DateTimeOffset now)
    {
        if (scale == PlanScale.Day)
        {
            return OfficeDay.Step(office, number, direction, now);
        }

        var today = DateOnly.FromDateTime(now.DateTime);
        if (office.FindRelease(number) is not { } release)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        var at = Array.IndexOf(Months, OfficeReleases.ColumnOf(release, today)) + Math.Sign(direction);
        return release.Shipped || at < 0 || at >= Months.Length
            ? OfficeResult.Refused(office, OfficeRefusal.Edge)
            : OfficeReleases.Plan(office, number, Months[at], today, OfficeActor.Owner);
    }

    /// The row a dragged one lands above, in the numbers of its own environment: the first row of
    /// the same environment at or after the row it was let go before. Null is the end.
    public static int? Before(PlanColumn column, PlanKey moved, PlanKey? letGoBefore)
    {
        if (letGoBefore is null)
        {
            return null;
        }

        var rows = column.Rows;
        var from = rows.ToList().FindIndex(row => row.Key == letGoBefore);
        return from < 0 ? null : rows.Skip(from).FirstOrDefault(row => row.Key.Environment == moved.Environment && row.Key != moved)?.Key.Number;
    }

    /// One deck order for the scale: the deck with the most rows first, a tie in the order the decks
    /// first come, the cards without a deck last.
    public static IReadOnlyList<string> DeckOrder(IReadOnlyList<PlanRow> rows) =>
        [.. rows.GroupBy(row => row.Deck, StringComparer.Ordinal)
            .Select((group, first) => (Deck: group.Key, Count: group.Count(), First: first))
            .OrderBy(deck => deck.Deck.Length == 0 ? 1 : 0)
            .ThenByDescending(deck => deck.Count)
            .ThenBy(deck => deck.First)
            .Select(deck => deck.Deck)];

    /// The progress of a row for its division: a card is lit only when done (D-550), a release by
    /// the share of its criteria (D-551).
    public static double Progress(PlanRow row, PlanScale scale) =>
        scale == PlanScale.Day ? (row.Done ? 1 : 0) : row.Total == 0 ? 0 : (double)row.Ticked / row.Total;

    /// The rows of one column grouped by deck; in a group, in their order in focus or on the
    /// roadmap, the first environment first when two orders meet.
    private static PlanColumn Column(IReadOnlyList<PlanRow> rows, IReadOnlyList<string> decks, PlanScale scale, int index, int? norm)
    {
        var groups = decks
            .Select(deck => new PlanGroup(deck, [.. rows.Where(row => row.Column == index && row.Deck == deck).OrderBy(row => row.Order)]))
            .Where(group => group.Rows.Count > 0)
            .ToList();
        var items = groups.SelectMany(group => group.Rows).Select(row => new BarItem(row.Deck, Progress(row, scale))).ToList();
        var free = norm is { } n ? Math.Max(0, n - items.Count) : 0;
        return new PlanColumn(index, groups, norm, StepBars.Layout(items, free));
    }

    private static IEnumerable<PlanRow> CardRows(PlanOffice source)
    {
        var office = source.Office;
        return Days.SelectMany((list, column) => OfficeDay.List(office, list).Select(card =>
        {
            var checklist = Checklist.Items(card.Description);
            var blocked = OfficeCards.BlockersOf(office, card.Number).Count > 0;
            var release = card.Release is { } number && office.FindRelease(number) is not null ? new PlanKey(source.Environment, number) : null;
            return new PlanRow(
                new PlanKey(source.Environment, card.Number),
                card.Deck ?? "",
                column,
                card.Order,
                card.Title,
                StateSigns.OfWork(card.Done, blocked, OfficeSessions.SignOf(office, WorkKind.Card, card.Number, source.Sessions), OfficeJudge.NotAccepted(card)),
                checklist.Count(item => item.Done),
                checklist.Count,
                Goal: false,
                release);
        }));
    }

    private static IEnumerable<PlanRow> ReleaseRows(PlanOffice source, DateOnly today)
    {
        var office = source.Office;
        return Months.SelectMany((month, column) => OfficeReleases.Column(office, month, today).Select((release, order) => new PlanRow(
            new PlanKey(source.Environment, release.Number),
            release.Deck,
            column,
            order,
            release.Name,
            OfficeSessions.SignOf(office, WorkKind.Release, release.Number, source.Sessions),
            release.Criteria.Count(c => c.Done),
            release.Criteria.Count,
            office.FindDeck(release.Deck)?.Kind == DeckKind.Area,
            new PlanKey(source.Environment, release.Number))));
    }
}
