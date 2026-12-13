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

    /// A release has fewer than CriteriaMin or more than CriteriaMax criteria.
    CriteriaCount,

    /// A criterion says "works", "better", "fast" or "easy" and has no number: it cannot be checked.
    VagueCriterion,

    /// A criterion waits for time to pass ("within a week"): a criterion is a check that can be
    /// done now.
    CalendarCriterion,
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

    /// A release proves its goal with 3 to 7 criteria (release criteria after Johanna Rothman).
    public const int CriteriaMin = 3;

    public const int CriteriaMax = 7;

    /// The criteria of a release. Each one is a yes or no check that can be done now; a quality
    /// criterion carries a number. Words that cannot be checked are allowed beside a number:
    /// "opens faster than 2 s" is a criterion.
    public static IReadOnlyList<OfficeTextWarning> Criteria(IReadOnlyList<string> criteria)
    {
        var texts = criteria.Where(c => !string.IsNullOrWhiteSpace(c)).ToList();
        var warnings = new List<OfficeTextWarning>();
        if (texts.Count is < CriteriaMin or > CriteriaMax)
        {
            warnings.Add(OfficeTextWarning.CriteriaCount);
        }

        if (texts.Any(c => VagueWord().IsMatch(c) && !Digit().IsMatch(c)))
        {
            warnings.Add(OfficeTextWarning.VagueCriterion);
        }

        if (texts.Any(c => CalendarWindow().IsMatch(c)))
        {
            warnings.Add(OfficeTextWarning.CalendarCriterion);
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

    /// A line of what changed or of what a person can do now: one line, its spaces as one, or null
    /// when nothing is said.
    public static string? Line(string? text) =>
        Spaces().Replace(text ?? "", " ").Trim() is { Length: > 0 } line ? line : null;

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

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"[.!?…]+(?=\s|$)")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"(?<!\w)(works?|working|better|faster|fast|easy|easier|nice|properly|correctly|intuitive|user-friendly|работает|работают|лучше|быстр\w*|удобн\w*|хорош\w*|нормальн\w*|правильно|корректно|интуитивн\w*)(?!\w)", RegexOptions.IgnoreCase)]
    private static partial Regex VagueWord();

    [GeneratedRegex(@"\d")]
    private static partial Regex Digit();

    [GeneratedRegex(@"(?<!\w)(within|for|after)\s+(a|an|one|two|three|\d+)\s+(day|days|week|weeks|month|months)(?!\w)|(?<!\w)(в течение|через|спустя)\s+(\d+\s+)?(дн\w*|недел\w*|месяц\w*)(?!\w)", RegexOptions.IgnoreCase)]
    private static partial Regex CalendarWindow();
}
