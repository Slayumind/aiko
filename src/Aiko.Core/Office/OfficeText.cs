using System.Text.RegularExpressions;

namespace Aiko.Core.Office;

/// What a text rule found. The tools say it as a note beside the answer; the change is still made.
public enum OfficeTextWarning
{
    /// The title is longer than TitleMax characters.
    LongTitle,

    /// The description has no checklist line.
    NoChecklist,

    /// The prose of the description is longer than MaxSentences sentences.
    LongDescription,

    /// The comment has more than MaxCommentLines lines or MaxCommentLength characters.
    LongComment,
}

/// The form of Office texts (D-473): titles, descriptions and comments are short, so a person and
/// an agent both read them at a glance. The tools only check length and form and warn; how to
/// write well is the skill's job. The same rules hold in Russian and in English.
public static partial class OfficeText
{
    /// A title fits one line of a list.
    public const int TitleMax = 50;

    /// "One or two sentences" of prose before the checklist.
    public const int MaxSentences = 2;

    /// A comment is a few lines: what changed and what is left.
    public const int MaxCommentLines = 6;

    public const int MaxCommentLength = 600;

    public static IReadOnlyList<OfficeTextWarning> Title(string? title) =>
        title is not null && title.Trim().Length > TitleMax ? [OfficeTextWarning.LongTitle] : [];

    /// The description of a card. An idea needs no checklist: it is not a plan of work yet.
    public static IReadOnlyList<OfficeTextWarning> Description(string? description, CardType type)
    {
        var warnings = new List<OfficeTextWarning>();
        var text = description ?? "";
        if (type != CardType.Idea && Checklist.Items(text).Count == 0)
        {
            warnings.Add(OfficeTextWarning.NoChecklist);
        }

        if (Sentences(Prose(text)) > MaxSentences)
        {
            warnings.Add(OfficeTextWarning.LongDescription);
        }

        return warnings;
    }

    public static IReadOnlyList<OfficeTextWarning> Comment(string? body)
    {
        var text = (body ?? "").Trim();
        var lines = text.Replace("\r\n", "\n").Split('\n').Count(line => line.Trim().Length > 0);
        return lines > MaxCommentLines || text.Length > MaxCommentLength ? [OfficeTextWarning.LongComment] : [];
    }

    /// The lines of a description that are plain text: not a checklist item, not a list line,
    /// not a heading and not a line of links.
    public static string Prose(string description) =>
        string.Join(" ", description.Replace("\r\n", "\n").Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !NotProse().IsMatch(line)));

    /// Sentences end with ".", "!", "?" or "…" before a space or the end. A number like "1.5" or a
    /// file name like "office.json" does not end one.
    public static int Sentences(string prose)
    {
        var text = prose.Trim();
        if (text.Length == 0)
        {
            return 0;
        }

        var ends = SentenceEnd().Matches(text).Count;
        return SentenceEnd().IsMatch(text[^1..]) ? ends : ends + 1;
    }

    [GeneratedRegex(@"^([-*+]\s|\d+[.)]\s|#|>|(links|ссылки)\s*:)", RegexOptions.IgnoreCase)]
    private static partial Regex NotProse();

    [GeneratedRegex(@"[.!?…]+(?=\s|$)")]
    private static partial Regex SentenceEnd();
}
