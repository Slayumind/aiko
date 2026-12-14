using System.Text.RegularExpressions;
using Aiko.Core.Terminal;

namespace Aiko.Core.Office;

/// One decision of a project: its name as cards write it, "D-12", and what the log says of it.
public sealed record Decision(string Id, string Title, string? Date, string Body);

/// The decisions in a file of the log (D-644): a heading "## D-12 · 2026-12-01 · Title", with or
/// without the date, and the text under it up to the next heading of its level. The marks of
/// Markdown go, and a paragraph of the file is one line. Rows: spec/cases/card-links.
public static partial class DecisionLog
{
    /// Whether a path of a project is a file of its log: DECISIONS.md, or a Markdown file in a folder
    /// "decisions", where the old part of a long log goes.
    public static bool IsLog(string path) =>
        path.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
        && (FileMention.Name(path).Equals("DECISIONS.md", StringComparison.OrdinalIgnoreCase)
            || ("/" + path).Contains("/decisions/", StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<Decision> Read(string text)
    {
        var decisions = new List<Decision>();
        var body = new List<string>();
        (Match Head, int Level)? open = null;
        void Close()
        {
            if (open is { } at)
            {
                var date = at.Head.Groups["date"];
                decisions.Add(new Decision(at.Head.Groups["id"].Value, Plain(at.Head.Groups["title"].Value), date.Success ? date.Value : null, Paragraphs(body)));
            }

            open = null;
            body.Clear();
        }

        foreach (var raw in text.Replace("\r\n", "\n").Split('\n'))
        {
            var level = raw.TakeWhile(c => c == '#').Count();
            if (level > 0 && Head().Match(raw) is { Success: true } head)
            {
                Close();
                open = (head, level);
            }
            else if (level > 0 && open is { } now && level <= now.Level)
            {
                Close();
            }
            else
            {
                body.Add(raw);
            }
        }

        Close();
        return decisions;
    }

    /// The lines of a file wrapped at some width become paragraphs: an empty line, a heading, an item
    /// of a list, a row of a table and a line that starts in bold begin a new one.
    private static string Paragraphs(List<string> lines)
    {
        var paragraphs = new List<string>();
        var goesOn = false;
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            var heading = line.StartsWith('#');
            if (line.Length == 0)
            {
                goesOn = false;
                continue;
            }

            if (goesOn && !heading && !Starts().IsMatch(line))
            {
                paragraphs[^1] += " " + Plain(line);
            }
            else
            {
                paragraphs.Add(Plain(line.TrimStart('#').TrimStart()));
            }

            goesOn = !heading;
        }

        return string.Join("\n", paragraphs);
    }

    private static string Plain(string text) => Marks().Replace(text.Trim(), "${words}").Replace("`", "");

    [GeneratedRegex(@"^#{1,6}\s+(?<id>D-\d{1,5})(?![\w-])[\s·:.,—–-]*(?:(?<date>\d{4}-\d{2}-\d{2})[\s·:.,—–-]*)?(?<title>.*)$")]
    private static partial Regex Head();

    [GeneratedRegex(@"^(?:[-*+]\s|\d+[.)]\s|\||>|\*\*)")]
    private static partial Regex Starts();

    [GeneratedRegex(@"(?<mark>\*\*|\*)(?=\S)(?<words>[^*]+?)(?<=\S)\k<mark>")]
    private static partial Regex Marks();
}
