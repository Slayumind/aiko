import Foundation

/// What Esc does on the search, in this order: a question goes away, a selection is cleared, the
/// query is cleared, and only then the screen goes back to the one the person came from.
public enum SearchEsc: String, Sendable {
    case cancel = "Cancel"
    case clearSelection = "ClearSelection"
    case clearQuery = "ClearQuery"
    case back = "Back"
}

/// How the person moves on the search (D-555): the filter row narrows to one group and Tab goes to
/// the next one, the arrows walk the rows, Esc steps back, and the keys line says what the keys do
/// for the selected row. Cases: spec/cases/office-search. The twin of SearchMoves.cs.
public enum SearchMoves {
    /// The groups of the filter row: the ones that found something, in the order of the screen.
    public static func groups(_ found: SearchFound) -> [SearchGroup] {
        found.groups.map(\.group)
    }

    /// How many rows a filter of the row keeps; nil when it keeps all of them, and the line of the query
    /// has said that number.
    public static func filterCount(_ found: SearchFound, _ group: SearchGroup) -> Int? {
        let count = found.countOf(group)
        return count == found.count ? nil : count
    }

    /// The filter after Tab: all, then each group that found something, then all again.
    public static func nextFilter(_ found: SearchFound, _ only: SearchGroup?) -> SearchGroup? {
        let filters = Self.groups(found)
        if filters.isEmpty {
            return nil
        }

        let at = only.flatMap { filters.firstIndex(of: $0) } ?? -1
        return at + 1 < filters.count ? filters[at + 1] : nil
    }

    /// A filter that found nothing is no filter.
    public static func filter(_ found: SearchFound, _ only: SearchGroup?) -> SearchGroup? {
        guard let only, found.countOf(only) > 0 else { return nil }
        return only
    }

    /// The rows on the screen for the filter, in their order: all of a group kept alone.
    public static func shown(_ found: SearchFound, _ only: SearchGroup?) -> [SearchItem] {
        found.groups.filter { only == nil || $0.group == only }.flatMap { $0.rows(alone: only != nil) }
    }

    /// The row the arrows go to: down from none is the first, up from none the last; the ends wrap.
    public static func step(_ shown: [SearchItem], _ current: SearchKey?, _ by: Int) -> SearchKey? {
        if shown.isEmpty {
            return nil
        }

        let at = current.flatMap { key in shown.firstIndex { $0.key == key } } ?? -1
        let next = at < 0 ? (by > 0 ? 0 : shown.count - 1) : ((at + by) % shown.count + shown.count) % shown.count
        return shown[next].key
    }

    /// The selection when the rows change: kept while it is on the screen.
    public static func keep(_ shown: [SearchItem], _ current: SearchKey?) -> SearchKey? {
        guard let current, shown.contains(where: { $0.key == current }) else { return nil }
        return current
    }

    public static func esc(asking: Bool, _ pick: SearchKey?, _ query: String) -> SearchEsc {
        asking ? .cancel
            : pick != nil ? .clearSelection
            : !query.isEmpty ? .clearQuery
            : .back
    }

    /// Whether R and Del act on the selected row: only a card of the archive is returned or
    /// deleted here.
    public static func archived(_ pick: SearchKey?) -> Bool {
        pick?.group == .archive
    }

    /// The pairs of the keys line. While the red strip asks: hold Enter to delete, Esc to cancel. On
    /// a card of the archive: R returns it, Del asks to delete it. Elsewhere the arrows and Tab while
    /// something is found, Enter on a selected row, and Esc, which clears the selection or goes back
    /// (D-609). A selected card or release puts Cmd+Enter to session first.
    public static func keys(_ pick: SearchKey?, found: Bool, asking: Bool, session: Bool? = nil) -> [KeyPair] {
        if asking {
            return [KeyPairs.holdToDelete, KeyPairs.cancel]
        }

        if archived(pick) {
            return [KeyPair(InputMap.key(.restore), Strings.searchKeyRestore), KeyPairs.delete, KeyPair(InputMap.key(.back), Strings.planKeyClear)]
        }

        var keys = Array(KeyPairs.sessionFirst(session))
        if found { keys.append(KeyPair(InputMap.key(.pick), Strings.keysPick)) }
        if pick != nil { keys.append(KeyPair(InputMap.key(.open), Strings.planKeyOpen)) }
        if found { keys.append(KeyPair(InputMap.key(.switchView), Strings.searchKeyGroup)) }
        keys.append(KeyPair(InputMap.key(.back), pick == nil ? Strings.searchKeyBack : Strings.planKeyClear))
        return keys
    }
}
