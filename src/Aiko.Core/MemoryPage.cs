using System.Globalization;

namespace Aiko.Core;

/// One fact as the settings window shows it. TooLong marks a fact that the model does not get:
/// it can only come from a file edited by hand, and the window asks the person to shorten it.
public sealed record MemoryPageFact(MemoryFact Fact, int Length)
{
    public bool TooLong => !MemoryRules.Fits(Length);

    /// The quiet words under a fact (D-634), only what stands out: a pinned one, a conclusion of Aiko,
    /// and the useful days a recent fact has. Empty for the rest.
    public string Marks => string.Join(" · ", new[]
    {
        Fact.Pinned ? Strings.MemoryPinned : null,
        Fact.Inferred ? Strings.MemoryInferred : null,
        Fact.UsefulDays.Count > 0 ? string.Format(CultureInfo.CurrentCulture, Strings.MemoryUseful, Fact.UsefulDays.Count, MemoryRules.UsefulDaysToKeep) : null,
    }.OfType<string>());
}

/// One category with its count against its quota.
public sealed record MemoryPageSection(MemoryCategory Category, int Quota, IReadOnlyList<MemoryPageFact> Facts)
{
    public int Count => Facts.Count;

    /// No place for a fact added by hand. A file edited by hand may hold more than the quota.
    public bool Full => Count >= Quota;
}

/// One of the two memories: what Aiko remembers for long, or the recent facts.
public sealed record MemoryShelf(bool LongTerm, IReadOnlyList<MemoryPageSection> Sections)
{
    public int Count => Sections.Sum(s => s.Count);

    public int Capacity => Sections.Sum(s => s.Quota);

    public string Title => string.Format(CultureInfo.CurrentCulture, LongTerm ? Strings.SectionMemoryLong : Strings.SectionMemoryRecent, Count, Capacity);

    /// How facts come here and when the model sees them.
    public string Note => LongTerm ? Strings.MemoryLongNote : Strings.MemoryRecentNote;
}

/// What the memory block of the settings window shows: every number and mark on it, the long-term
/// shelf first (D-634). The window only draws this, so the decisions can be tested without a window.
public sealed record MemoryPage(MemoryShelf LongTerm, MemoryShelf Recent, int SetAside)
{
    public IReadOnlyList<MemoryShelf> Shelves => [LongTerm, Recent];

    public int Count => LongTerm.Count + Recent.Count;

    /// Facts the model does not get because they are over the limit.
    public int TooLong => Shelves.Sum(shelf => shelf.Sections.Sum(s => s.Facts.Count(f => f.TooLong)));

    /// Nothing to show and nothing to erase.
    public bool Empty => Count == 0 && SetAside == 0;

    public static MemoryPage From(MemoryFile memory)
    {
        MemoryShelf Shelf(bool longTerm) => new(
            longTerm,
            [.. MemoryRules.Categories.Select(category => new MemoryPageSection(
                category,
                MemoryRules.Quota(category, longTerm),
                [.. memory.In(category, longTerm).Select(f => new MemoryPageFact(f, MemoryRules.LengthOf(f)))]))]);

        return new MemoryPage(Shelf(longTerm: true), Shelf(longTerm: false), memory.SetAside.Count);
    }

    /// The count under an edit field, for text that is not saved yet. Keys count too: they are a
    /// part of the same limit, and the person cannot see them shrink the room.
    public static int LengthOf(string? text, string? meaning, MemoryFact? editing = null) =>
        MemoryRules.LengthOf(MemoryEdits.OneLine(text), MemoryEdits.OneLine(meaning), editing?.Keys ?? []);
}
