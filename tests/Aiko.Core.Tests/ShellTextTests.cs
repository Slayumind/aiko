using System.Text;

namespace Aiko.Core.Tests;

public class ShellTextTests
{
    private const string Head = "---\nname: a\ndescription: «а»\n---\n";

    private static Dictionary<string, byte[]> Marked(params (string Path, string Text)[] files) =>
        ShellText.Marked(files.Select(file => (file.Path, Encoding.UTF8.GetBytes(file.Text)))).ToDictionary(file => file.Path, file => file.Content);

    private static bool HasMark(byte[] content) => content.AsSpan().StartsWith(Encoding.UTF8.Preamble);

    [Fact]
    public void A_skill_keeps_its_head_bare_and_its_text_gets_the_mark()
    {
        var files = Marked((@"skills\a\SKILL.md", Head + "Привет — мир\n"));

        var skill = files[@"skills\a\SKILL.md"];
        Assert.False(HasMark(skill));
        Assert.StartsWith(Head, Encoding.UTF8.GetString(skill));
        Assert.Contains(ShellText.BodyFile, Encoding.UTF8.GetString(skill));
        Assert.True(HasMark(files[@"skills\a\BODY.md"]));
        Assert.EndsWith("Привет — мир\n", Encoding.UTF8.GetString(files[@"skills\a\BODY.md"]));
    }

    [Fact]
    public void Only_a_text_that_needs_the_mark_changes()
    {
        var files = Marked(("skills/a/SKILL.md", Head + "Plain\n"), ("skills/a/references/ru.md", "Да"), ("skills/a/references/en.md", "Yes"), ("skills/a/scripts/ru.py", "# да"));

        Assert.Equal(4, files.Count);
        Assert.Equal(Head + "Plain\n", Encoding.UTF8.GetString(files["skills/a/SKILL.md"]));
        Assert.True(HasMark(files["skills/a/references/ru.md"]));
        Assert.False(HasMark(files["skills/a/references/en.md"]));
        Assert.False(HasMark(files["skills/a/scripts/ru.py"]));
    }

    /// Every text of the Office for other agents is read right by Windows PowerShell; the heads are
    /// read by the agent itself.
    [Fact]
    public void The_Office_for_other_agents_has_no_text_without_the_mark()
    {
        foreach (var (path, text) in AgentShelf.OfficeFiles().Where(file => file.Key.EndsWith(".md", StringComparison.Ordinal)))
        {
            var read = path.EndsWith("SKILL.md", StringComparison.Ordinal) ? text[text.IndexOf("\n---\n", StringComparison.Ordinal)..] : text;

            Assert.True(read[0] == '\uFEFF' || read.All(char.IsAscii), path);
        }
    }
}
