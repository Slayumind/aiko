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
