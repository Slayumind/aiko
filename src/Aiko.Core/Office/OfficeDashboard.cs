using Aiko.Core.Series;

namespace Aiko.Core.Office;

/// The two windows of the dashboard (D-550): cards closed by day over 7 days, releases shipped by
/// month over 90 days.
public enum DashScale
{
    Week,
    Quarter,
}

/// The Office of one environment as the dashboard sees it: done cards live in the Office and in
/// its archive.
public sealed record DashOffice(string Environment, OfficeData Office, OfficeArchive Archive);

/// One thing done: a card closed on a day, or a release shipped in a month. Deck is the deck code,
/// empty for a card without a deck («Другое»). Release is the release of a card, null for a
/// release. Changed is what a card changed for the person, as the one who closed it said
/// (AIKO-626); null for a release and for a card done without one.
public sealed record DashItem(PlanKey Key, string Deck, int Column, string Title, DateTimeOffset At, PlanKey? Release, string? Changed = null);

/// The items of one deck in one column.
public sealed record DashGroup(string Deck, IReadOnlyList<DashItem> Items);

/// One column: a day, or the first day of a month. Now is today or this month, Monday a Monday
/// that is not the first column. The groups stand in the deck order of the window, the biggest
/// first; the bar holds a division per item, one per deck past 24 (D-551). The items of a bar
/// block are places in Items.
public sealed record DashColumn(int Index, DateOnly Day, bool Now, bool Monday, IReadOnlyList<DashGroup> Groups, IReadOnlyList<BarBlock> Bar)
{
    public IReadOnlyList<DashItem> Items => [.. Groups.SelectMany(group => group.Items)];

    public int Count => Groups.Sum(group => group.Items.Count);
}

/// One line of the table of decks: what a deck did in the window.
public sealed record DashDeckLine(string Deck, int Done);

/// The dashboard in one window: its columns, the deck order of the whole window, and how many
/// days or months it stands back from today.
public sealed record DashBoard(DashScale Scale, int Back, IReadOnlyList<DashColumn> Columns, IReadOnlyList<string> Decks)
{
    public IReadOnlyList<DashItem> Items => [.. Columns.SelectMany(column => column.Items)];

    public int Count => Columns.Sum(column => column.Count);

    public DateOnly First => Columns[0].Day;

    public DateOnly Last => Columns[^1].Day;

    /// → moves the window back towards today; the last column is never in the future.
    public bool CanGoForward => Back > 0;

    public DashItem? Find(PlanKey key) => Items.FirstOrDefault(item => item.Key == key);

    /// The table of decks in the deck order of the window, «Другое» last and always there.
    public IReadOnlyList<DashDeckLine> DeckLines =>
        [.. Decks.Where(deck => deck.Length > 0).Append("").Select(deck => new DashDeckLine(deck, Items.Count(item => item.Deck == deck)))];
}

/// The summary over the table: in the week cards done today against the norm of the day of all
/// environments; in the quarter cards done and releases shipped this month.
public sealed record DashToday(int Done, int Norm, int Shipped);

/// The dashboard of the Office (D-550): what was done, laid by time in flat bars of deck colours.
/// The window rolls: the last column is today or this month, Back steps it into the past. Items
/// are grouped by deck in one order for the whole window, the biggest first and «Другое» last; a
/// day is counted on the clock of now. Cases: spec/cases/office-dashboard.
public static class OfficeDashboard
{
    public const int Days = 7;

    public const int Months = 3;

    public static DashBoard Board(IReadOnlyList<DashOffice> offices, DashScale scale, int back, DateTimeOffset now)
    {
        back = Math.Max(0, back);
        var today = DayOf(now, now);
        var days = Enumerable.Range(0, scale == DashScale.Week ? Days : Months).Select(index => ColumnDay(scale, back, index, today)).ToList();
        var items = offices.SelectMany(office => scale == DashScale.Week ? CardItems(office, days, now) : ReleaseItems(office, days, now)).ToList();
        var decks = Decks(items);
        var columns = days.Select((day, index) => Column(items, decks, index, day, back == 0 && index == days.Count - 1, scale)).ToList();
        return new DashBoard(scale, back, columns, decks);
    }

    /// What the summary says for today or this month, whatever the window shows.
    public static DashToday Today(IReadOnlyList<DashOffice> offices, DashScale scale, DateTimeOffset now)
    {
        var today = DayOf(now, now);
        var done = offices.SelectMany(DoneCards).Count(card => scale == DashScale.Week
            ? DayOf(card.DoneAt!.Value, now) == today
            : SameMonth(DayOf(card.DoneAt!.Value, now), today));
        var shipped = offices.SelectMany(office => office.Office.Releases)
            .Count(release => release.ShippedAt is { } at && SameMonth(DayOf(at, now), today));
        return new DashToday(done, offices.Sum(office => office.Office.DailyNorm), shipped);
    }

    /// The window after a step: ← adds one, → takes one away, never past today.
    public static int Roll(int back, int step) => Math.Max(0, back + step);

    /// The day of a moment on the clock of now.
    public static DateOnly DayOf(DateTimeOffset at, DateTimeOffset now) => DateOnly.FromDateTime(at.ToOffset(now.Offset).DateTime);

    /// The cards of a release in the Office and the archive, in the order of their numbers.
    public static IReadOnlyList<OfficeCard> CardsOf(DashOffice office, int release) =>
        [.. office.Office.Cards.Concat(office.Archive.Cards).Where(card => card.Release == release).OrderBy(card => card.Number)];

    /// One deck order for the window: the deck with the most items first, a tie in the order the
    /// decks first come, the cards without a deck last.
    private static IReadOnlyList<string> Decks(IReadOnlyList<DashItem> items) =>
        [.. items.GroupBy(item => item.Deck, StringComparer.Ordinal)
            .Select((group, first) => (Deck: group.Key, Count: group.Count(), First: first))
            .OrderBy(deck => deck.Deck.Length == 0 ? 1 : 0)
            .ThenByDescending(deck => deck.Count)
            .ThenBy(deck => deck.First)
            .Select(deck => deck.Deck)];

    private static DateOnly ColumnDay(DashScale scale, int back, int index, DateOnly today) => scale == DashScale.Week
        ? today.AddDays(index - back - (Days - 1))
        : new DateOnly(today.Year, today.Month, 1).AddMonths(index - back - (Months - 1));

    private static DashColumn Column(IReadOnlyList<DashItem> items, IReadOnlyList<string> decks, int index, DateOnly day, bool now, DashScale scale)
    {
        var groups = decks
            .Select(deck => new DashGroup(deck, [.. items.Where(item => item.Column == index && item.Deck == deck).OrderBy(item => item.At)]))
            .Where(group => group.Items.Count > 0)
            .ToList();
        var bar = StepBars.Layout([.. groups.SelectMany(group => group.Items).Select(item => new BarItem(item.Deck, 1))]);
        var monday = scale == DashScale.Week && index > 0 && day.DayOfWeek == DayOfWeek.Monday;
        return new DashColumn(index, day, now, monday, groups, bar);
    }

    private static IEnumerable<OfficeCard> DoneCards(DashOffice office) =>
        office.Office.Cards.Concat(office.Archive.Cards).Where(card => card.DoneAt is not null);

    private static IEnumerable<DashItem> CardItems(DashOffice office, IReadOnlyList<DateOnly> days, DateTimeOffset now) =>
        DoneCards(office)
            .Select(card => (Card: card, Column: IndexOf(days, DayOf(card.DoneAt!.Value, now))))
            .Where(pair => pair.Column >= 0)
            .Select(pair => new DashItem(
                new PlanKey(office.Environment, pair.Card.Number),
                pair.Card.Deck ?? "",
                pair.Column,
                pair.Card.Title,
                pair.Card.DoneAt!.Value,
                pair.Card.Release is { } release && office.Office.FindRelease(release) is not null ? new PlanKey(office.Environment, release) : null,
                pair.Card.Changed));

    private static IEnumerable<DashItem> ReleaseItems(DashOffice office, IReadOnlyList<DateOnly> months, DateTimeOffset now) =>
        office.Office.Releases
            .Where(release => release.ShippedAt is not null)
            .Select(release => (Release: release, Column: months.ToList().FindIndex(month => SameMonth(month, DayOf(release.ShippedAt!.Value, now)))))
            .Where(pair => pair.Column >= 0)
            .Select(pair => new DashItem(
                new PlanKey(office.Environment, pair.Release.Number),
                pair.Release.Deck,
                pair.Column,
                pair.Release.Name,
                pair.Release.ShippedAt!.Value,
                Release: null));

    private static int IndexOf(IReadOnlyList<DateOnly> days, DateOnly day) => days.ToList().IndexOf(day);

    private static bool SameMonth(DateOnly one, DateOnly other) => one.Year == other.Year && one.Month == other.Month;
}
