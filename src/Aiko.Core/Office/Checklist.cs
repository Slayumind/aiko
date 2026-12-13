using System.Text.RegularExpressions;

namespace Aiko.Core.Office;

/// One line of a checklist: its place among the checklist lines, its text and its tick.
public sealed record ChecklistItem(int Index, string Text, bool Done);

/// The checklist of a card is the lines "- [ ] …" and "- [x] …" of its description. The rest of the
/// description stays as the person wrote it. A table in spec/cases/office-checklist.
public static partial class Checklist
{
    public static IReadOnlyList<ChecklistItem> Items(string description)
    {
        var items = new List<ChecklistItem>();
        foreach (var line in Lines(description))
        {
            if (ItemLine().Match(line) is { Success: true } match)
            {
                items.Add(new ChecklistItem(items.Count, match.Groups["text"].Value.Trim(), match.Groups["tick"].Value != " "));
            }
        }

        return items;
    }

    public static int Open(string description) => Items(description).Count(i => !i.Done);

    /// Ticks or unticks the item with this index. Any other index leaves the text as it was.
    public static string Set(string description, int index, bool done) =>
        Rewrite(description, index, (line, match) =>
            line[..match.Groups["tick"].Index] + (done ? "x" : " ") + line[(match.Groups["tick"].Index + 1)..]);

    /// Every item open again, for the next time of a repeating card (D-518). The rest of the text
    /// stays as it was.
    public static string Reset(string description) =>
        Items(description).Where(i => i.Done).Aggregate(description, (text, item) => Set(text, item.Index, done: false));

    /// Takes the item out: an item is either ticked or removed before a card is done (D-480).
    public static string Remove(string description, int index) => Rewrite(description, index, (_, _) => null);

    /// Puts a new open item after the last one, or at the end of the description.
    public static string Add(string description, string text)
    {
        var lines = Lines(description).ToList();
        var last = lines.FindLastIndex(line => ItemLine().IsMatch(line));
        var item = "- [ ] " + text.Trim();
        if (last >= 0)
        {
            lines.Insert(last + 1, item);
        }
        else
        {
            if (lines.Count > 0 && lines[^1].Trim().Length > 0)
            {
                lines.Add("");
            }

            lines.Add(item);
        }

        return string.Join("\n", lines);
    }

    /// The description without its checklist lines: the text a card window gives to edit, while the
    /// checklist is drawn on its own.
    public static string Prose(string description) =>
        string.Join("\n", Lines(description).Where(line => !ItemLine().IsMatch(line))).Trim();

    /// The description with new prose in place of the old one. The checklist lines are kept, each
    /// where it was among the prose lines: before the prose, after it, or after the prose line it
    /// followed while that line is still there or only reworded. Lines are matched as a diff does.
    public static string WithProse(string description, string prose)
    {
        var lines = Lines(description).ToList();
        var items = lines.Where(line => ItemLine().IsMatch(line)).ToList();
        var fresh = prose.Trim().Length == 0 ? [] : prose.Trim().Replace("\r\n", "\n").Split('\n');
        if (items.Count == 0 || fresh.Length == 0)
        {
            return items.Count == 0 ? prose.Trim() : string.Join("\n", items);
        }

        // The prose lines the window showed: from the first line with text to the last one.
        var shown = Enumerable.Range(0, lines.Count).Where(i => !ItemLine().IsMatch(lines[i])).ToList();
        var first = shown.FindIndex(i => lines[i].Trim().Length > 0);
        if (first < 0)
        {
            return string.Join("\n", [.. fresh, "", .. items]);
        }

        shown = shown.GetRange(first, shown.FindLastIndex(i => lines[i].Trim().Length > 0) + 1 - first);
        var map = Align(shown.Select(i => lines[i]).ToList(), fresh);

        // Each item between the shown lines goes after the new line of the line it followed; when
        // that line is gone, after the nearest line above that is still there.
        var after = new List<string>[fresh.Length + 1];
        var anchor = -1;
        for (var i = shown[0]; i <= shown[^1]; i++)
        {
            if (!ItemLine().IsMatch(lines[i]))
            {
                anchor++;
                continue;
            }

            var target = Enumerable.Range(0, anchor + 1).Reverse().Select(a => map[a]).FirstOrDefault(m => m is not null);
            (after[target is { } line ? line + 1 : 0] ??= []).Add(lines[i]);
        }

        var result = lines.GetRange(0, shown[0]);
        for (var j = 0; j <= fresh.Length; j++)
        {
            result.AddRange(after[j] ?? []);
            if (j < fresh.Length)
            {
                result.Add(fresh[j]);
            }
        }

        result.AddRange(lines.Skip(shown[^1] + 1));
        return string.Join("\n", result);
    }

    /// Where each old line went in the new text, or null when it was removed: the lines both texts
    /// share (the longest common run), and between two of them the reworded lines one to one.
    private static int?[] Align(IReadOnlyList<string> old, IReadOnlyList<string> fresh)
    {
        var common = new int[old.Count + 1, fresh.Count + 1];
        for (var i = old.Count - 1; i >= 0; i--)
        {
            for (var j = fresh.Count - 1; j >= 0; j--)
            {
                common[i, j] = old[i] == fresh[j] ? common[i + 1, j + 1] + 1 : Math.Max(common[i + 1, j], common[i, j + 1]);
            }
        }

        var map = new int?[old.Count];
        int a = 0, b = 0, gapOld = 0, gapNew = 0;
        while (a < old.Count && b < fresh.Count)
        {
            if (old[a] == fresh[b])
            {
                Pair(map, gapOld, a, gapNew, b);
                map[a++] = b++;
                (gapOld, gapNew) = (a, b);
            }
            else if (common[a + 1, b] >= common[a, b + 1])
            {
                a++;
            }
            else
            {
                b++;
            }
        }

        Pair(map, gapOld, old.Count, gapNew, fresh.Count);
        return map;
    }

    /// The lines between two shared ones were reworded: the first old one became the first new one.
    private static void Pair(int?[] map, int oldFrom, int oldTo, int newFrom, int newTo)
    {
        for (var k = 0; k < Math.Min(oldTo - oldFrom, newTo - newFrom); k++)
        {
            map[oldFrom + k] = newFrom + k;
        }
    }

    private static string Rewrite(string description, int index, Func<string, Match, string?> change)
    {
        var result = new List<string>();
        var seen = 0;
        foreach (var line in Lines(description))
        {
            if (ItemLine().Match(line) is { Success: true } match && seen++ == index)
            {
                if (change(line, match) is { } changed)
                {
                    result.Add(changed);
                }

                continue;
            }

            result.Add(line);
        }

        return string.Join("\n", result);
    }

    private static IEnumerable<string> Lines(string description) =>
        description.Length == 0 ? [] : description.Replace("\r\n", "\n").Split('\n');

    [GeneratedRegex(@"^\s*[-*]\s\[(?<tick>[ xX])\]\s?(?<text>.*)$")]
    private static partial Regex ItemLine();
}
