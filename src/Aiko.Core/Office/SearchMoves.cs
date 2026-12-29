using Aiko.Core.Series;

namespace Aiko.Core.Office;

/// What Esc does on the search, in this order: a question goes away, a selection is cleared, the
/// query is cleared, and only then the screen goes back to the one the person came from.
public enum SearchEsc
{
    Cancel,
    ClearSelection,
    ClearQuery,
    Back,
}

/// How the person moves on the search (D-555): the filter row narrows to one group and Tab goes to
/// the next one, the arrows walk the rows, Esc steps back, and the keys line says what the keys do
/// for the selected row. Cases: spec/cases/office-search.
public static class SearchMoves
{
    /// The groups of the filter row: the ones that found something, in the order of the screen.
    public static IReadOnlyList<SearchGroup> Groups(SearchFound found) => [.. found.Groups.Select(group => group.Group)];

    /// How many rows a filter of the row keeps; null when it keeps all of them, and the line of the
    /// query has said that number.
    public static int? FilterCount(SearchFound found, SearchGroup group) =>
        found.CountOf(group) is var count && count == found.Count ? null : count;

    /// The filter after Tab: all, then each group that found something, then all again.
    public static SearchGroup? NextFilter(SearchFound found, SearchGroup? only)
    {
        var groups = Groups(found);
        if (groups.Count == 0)
        {
            return null;
        }

        var at = only is { } group ? IndexOf(groups, group) : -1;
        return at + 1 < groups.Count ? groups[at + 1] : null;
    }

    /// A filter that found nothing is no filter.
    public static SearchGroup? Filter(SearchFound found, SearchGroup? only) =>
        only is { } group && found.CountOf(group) > 0 ? only : null;

    /// The rows on the screen for the filter, in their order: all of a group kept alone.
    public static IReadOnlyList<SearchItem> Shown(SearchFound found, SearchGroup? only) =>
        [.. found.Groups.Where(group => only is null || group.Group == only).SelectMany(group => group.Rows(alone: only is not null))];

    /// The row the arrows go to: down from none is the first, up from none the last; the ends wrap.
    public static SearchKey? Step(IReadOnlyList<SearchItem> shown, SearchKey? current, int by)
    {
        if (shown.Count == 0)
        {
            return null;
        }

        var at = current is null ? -1 : shown.ToList().FindIndex(item => item.Key == current);
        var next = at < 0 ? (by > 0 ? 0 : shown.Count - 1) : (at + by + shown.Count) % shown.Count;
        return shown[next].Key;
    }

    /// The selection when the rows change: kept while it is on the screen.
    public static SearchKey? Keep(IReadOnlyList<SearchItem> shown, SearchKey? current) =>
        current is not null && shown.Any(item => item.Key == current) ? current : null;

    public static SearchEsc Esc(bool asking, SearchKey? pick, string query) =>
        asking ? SearchEsc.Cancel
        : pick is not null ? SearchEsc.ClearSelection
        : query.Length > 0 ? SearchEsc.ClearQuery
        : SearchEsc.Back;

    /// Whether R and Del act on the selected row: only a card of the archive is returned or
    /// deleted here.
    public static bool Archived(SearchKey? pick) => pick?.Group == SearchGroup.Archive;

    /// The pairs of the keys line. While the red strip asks: hold Enter to delete, Esc to cancel. On
    /// a card of the archive: R returns it, Del asks to delete it. Elsewhere the arrows and Tab while
    /// something is found, Enter on a selected row, and Esc, which clears the selection or goes back
    /// (D-609). A selected card or release puts Ctrl+Enter to session first.
    public static IReadOnlyList<KeyPair> Keys(SearchKey? pick, bool found, bool asking, bool? session = null)
    {
        if (asking)
        {
            return [KeyPairs.HoldToDelete, KeyPairs.Cancel];
        }

        if (Archived(pick))
        {
            return [new(InputMap.Key(InputAction.Restore), Strings.SearchKeyRestore), KeyPairs.Delete, new(InputMap.Key(InputAction.Back), Strings.PlanKeyClear)];
        }

        List<KeyPair> keys = [.. KeyPairs.SessionFirst(session)];
        if (found)
        {
            keys.Add(new(InputMap.Key(InputAction.Pick), Strings.KeysPick));
        }

        if (pick is not null)
        {
            keys.Add(new(InputMap.Key(InputAction.Open), Strings.PlanKeyOpen));
        }

        if (found)
        {
            keys.Add(new(InputMap.Key(InputAction.SwitchView), Strings.SearchKeyGroup));
        }

        keys.Add(new(InputMap.Key(InputAction.Back), pick is null ? Strings.SearchKeyBack : Strings.PlanKeyClear));
        return keys;
    }

    private static int IndexOf(IReadOnlyList<SearchGroup> groups, SearchGroup group)
    {
        for (var at = 0; at < groups.Count; at++)
        {
            if (groups[at] == group)
            {
                return at;
            }
        }

        return -1;
    }
}
