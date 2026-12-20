using System.Text;

namespace Aiko.Core;

/// The texts of the skills for an agent that reads files with Windows PowerShell, as Codex does. It
/// takes a file with no mark for the old code page of the system, so a dash or a Russian word comes out
/// broken. The mark of UTF-8 at the start of a file tells it the truth.
public static class ShellText
{
    /// Where the text of a skill goes when it needs the mark.
    public const string BodyFile = "BODY.md";

    private const string SkillFile = "SKILL.md";
    private const string Fence = "---";
    private static readonly byte[] Mark = [0xEF, 0xBB, 0xBF];

    /// The same files, each Markdown text with letters beyond ASCII marked. SKILL.md itself cannot have
    /// the mark: Codex does not see such a skill. It keeps its head, which Codex reads by itself, and
    /// sends the reader to the marked text beside it. Scripts stay as they are: they run.
    public static IReadOnlyList<(string Path, byte[] Content)> Marked(IEnumerable<(string Path, byte[] Content)> files) =>
        [.. files.SelectMany(file => Name(file.Path) == SkillFile ? Skill(file)
            : file.Path.EndsWith(".md", StringComparison.OrdinalIgnoreCase) && Needs(file.Content) ? [(file.Path, WithMark(file.Content))]
            : [file])];

    private static IEnumerable<(string Path, byte[] Content)> Skill((string Path, byte[] Content) file)
    {
        var text = Encoding.UTF8.GetString(file.Content).ReplaceLineEndings("\n");
        var end = text.StartsWith(Fence + "\n", StringComparison.Ordinal) ? text.IndexOf("\n" + Fence + "\n", StringComparison.Ordinal) : -1;
        if (end < 0)
        {
            return [file];
        }

        var head = text[..(end + Fence.Length + 2)];
        var body = Encoding.UTF8.GetBytes(text[head.Length..]);
        return Needs(body)
            ?
            [
                (file.Path, Encoding.UTF8.GetBytes(head + $"\nThe text of this skill is in `{BodyFile}` in this folder. Read the whole file before you start.\n")),
                (file.Path[..^SkillFile.Length] + BodyFile, WithMark(body)),
            ]
            : [file];
    }

    private static bool Needs(byte[] content) => content.Any(one => one > 127) && !content.AsSpan().StartsWith(Mark);

    private static byte[] WithMark(byte[] content) => [.. Mark, .. content];

    private static string Name(string path) => path[(path.LastIndexOfAny(['/', '\\']) + 1)..];
}
