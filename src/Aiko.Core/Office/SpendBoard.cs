using System.Globalization;

namespace Aiko.Core.Office;

/// One day of the spend picture: a division per deck, the biggest at the bottom, «other» last.
public sealed record SpendDay(DateOnly Day, IReadOnlyList<SpendPart> Parts)
{
    public double Total => Parts.Sum(p => p.Weight);
}

/// A deck in a day or in the window; Deck null is «other»: work outside the folders of the decks.
public sealed record SpendPart(string? Deck, double Weight);

/// A row of a cut on the right: a name and its weight. Release rows carry their environment and
/// their deck.
public sealed record SpendRow(string Name, double Weight, string? Deck = null, string? Environment = null);

/// The spend picture of a window (D-556, mock-sp): days, the weights of the environments, and the
/// cuts by deck, release, skill and subagent. Environment: one environment picked, or null for both.
public sealed record SpendView(
    IReadOnlyList<SpendDay> Days,
    IReadOnlyList<SpendRow> Environments,
    IReadOnlyList<SpendPart> Decks,
    IReadOnlyList<SpendRow> Releases,
    IReadOnlyList<SpendRow> Skills,
    IReadOnlyList<SpendRow> Agents,
    string? Environment)
{
    public double Total => Days.Sum(d => d.Total);

    public bool Empty => Total <= 0;

    /// What each agent spent: Claude, Codex. Their tokens are in the one sum with the same weights: it is
    /// the size of the work, not money.
    public IReadOnlyList<SpendRow> Providers { get; init; } = [];
}

/// Spend in the unit of the dashboard (D-556): tokens weighted by price, so the most expensive work
/// leads, not the longest conversation. Both environments: millions of weighted tokens; one picked:
/// its share in percent. Rows: spec/cases/spend-journal, "board".
public static class SpendBoard
{
    /// The weights of D-556: cache read ×0.1, cache write ×1.25, output ×5, Sonnet ×0.6 of Opus.
    /// Haiku ×0.2 is our guess: Anthropic does not publish how tokens turn into a share of the plan.
    public static double Weight(SpendCount count) =>
        ModelFactor(count.Model) * (count.Input + count.CacheWrite * 1.25 + count.CacheRead * 0.1 + count.Output * 5);

    public static double ModelFactor(string model) =>
        model.Contains("sonnet", StringComparison.OrdinalIgnoreCase) ? 0.6
        : model.Contains("haiku", StringComparison.OrdinalIgnoreCase) ? 0.2
        : 1;

    /// The window of days to today, of one environment or both.
    public static SpendView View(IReadOnlyList<SpendCount> counts, DateOnly today, int days, string? environment)
    {
        var from = today.AddDays(1 - days);
        var all = counts.Where(c => DateOnly.TryParse(c.Day, CultureInfo.InvariantCulture, out var day) && day >= from && day <= today).ToList();
        var mine = environment is null ? all : [.. all.Where(c => c.Environment == environment)];

        var decks = mine.GroupBy(c => c.Deck).Select(g => new SpendPart(g.Key, g.Sum(Weight)))
            .OrderBy(p => p.Deck is null).ThenByDescending(p => p.Weight).ToList();
        var order = decks.Select(d => d.Deck).ToList();
        var columns = Enumerable.Range(0, days).Select(i => from.AddDays(i)).Select(day =>
        {
            var key = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var parts = mine.Where(c => c.Day == key).GroupBy(c => c.Deck)
                .Select(g => new SpendPart(g.Key, g.Sum(Weight)))
                .OrderBy(p => order.IndexOf(p.Deck)).ToList();
            return new SpendDay(day, parts);
        }).ToList();

        return new SpendView(
            columns,
            [.. all.GroupBy(c => c.Environment).Select(g => new SpendRow(g.Key, g.Sum(Weight))).OrderByDescending(r => r.Weight)],
            decks,
            Releases(mine),
            Top(mine, c => c.Skill),
            Top(mine, c => c.Agent),
            environment)
        {
            Providers = Top(mine, c => c.Provider),
        };
    }

    /// A weight in the words of the dashboard: «1 234 млн», «4,2 млн», «<1 млн» for both
    /// environments, «12%» or «<1%» as a share of the picked one.
    public static string Words(double weight, SpendView view)
    {
        if (view.Environment is not null)
        {
            var share = view.Total <= 0 ? 0 : 100 * weight / view.Total;
            return share >= 1 ? string.Format(CultureInfo.CurrentCulture, "{0:0}%", share) : "<1%";
        }

        var millions = weight / 1_000_000;
        return millions >= 10 ? string.Format(CultureInfo.CurrentCulture, Strings.SpendMillions, millions.ToString("N0", DateWords.Culture))
            : millions >= 1 ? string.Format(CultureInfo.CurrentCulture, Strings.SpendMillions, millions.ToString("0.0", DateWords.Culture))
            : string.Format(CultureInfo.CurrentCulture, Strings.SpendMillions, "<1");
    }

    /// The number over a column: as Words without the unit, which the head of the panel names.
    public static string Short(double weight, SpendView view)
    {
        var words = Words(weight, view);
        return view.Environment is null ? words.Split(' ')[0] : words;
    }

    /// Whether a day has its name under its column: every day of a week, and in 30 days Mondays and
    /// today. A column of 30 days is narrower than a name, so a Monday right before today has none.
    public static bool Named(DateOnly day, DateOnly today, int days) =>
        days == 7 || day == today || (day.DayOfWeek == DayOfWeek.Monday && today.DayNumber - day.DayNumber > 2);

    /// The weight of each deck of each environment in the window, for the column of decks.
    public static IReadOnlyDictionary<DeckId, double> ByDeck(IReadOnlyList<SpendCount> counts, DateOnly today, int days)
    {
        var from = today.AddDays(1 - days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var to = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return counts.Where(c => c.Deck is not null && string.CompareOrdinal(c.Day, from) >= 0 && string.CompareOrdinal(c.Day, to) <= 0)
            .GroupBy(c => new DeckId(c.Environment, c.Deck!))
            .ToDictionary(g => g.Key, g => g.Sum(Weight));
    }

    /// A release is one row of its environment, whatever folders its work came from: its deck is the
    /// deck that spent most on it (Cyberlution, hole 18). The same number in two environments is two
    /// releases.
    private static IReadOnlyList<SpendRow> Releases(IReadOnlyList<SpendCount> counts) =>
    [
        .. counts.Where(c => c.Release is not null).GroupBy(c => (c.Environment, c.Release))
            .Select(g => new SpendRow(
                g.Key.Release!.Value.ToString(CultureInfo.InvariantCulture),
                g.Sum(Weight),
                g.GroupBy(c => c.Deck).OrderByDescending(d => d.Sum(Weight)).First().Key,
                g.Key.Environment))
            .OrderByDescending(r => r.Weight).Take(6),
    ];

    private static IReadOnlyList<SpendRow> Top(IReadOnlyList<SpendCount> counts, Func<SpendCount, string?> name) =>
        [.. counts.Where(c => name(c) is not null).GroupBy(name).Select(g => new SpendRow(g.Key!, g.Sum(Weight))).OrderByDescending(r => r.Weight).Take(6)];
}
