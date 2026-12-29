using System.Text.RegularExpressions;

namespace Aiko.Core.Tests;

/// The list of what a check does to the computer (src/Aiko.Checks/README.md) against the checks. One
/// that took the real mouse was once started on a computer somebody worked on: nothing had said so.
public partial class CheckMannersTests
{
    private static readonly string Checks = SourceGuard.Folder("src", "Aiko.Checks");
    private static readonly string List = File.ReadAllText(Path.Combine(Checks, "README.md")).ReplaceLineEndings("\n");

    [Fact]
    public void Every_check_has_one_line_in_the_list_and_the_list_names_no_other()
    {
        var known = Flag().Matches(File.ReadAllText(Path.Combine(Checks, "Program.cs"))).Select(match => match.Groups[1].Value).Distinct();
        var listed = Listed().Matches(List).Select(match => match.Groups[1].Value);

        Assert.Equal(known.Order(StringComparer.Ordinal), listed.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_check_that_moves_the_mouse_is_in_the_group_that_asks_first()
    {
        var group = List.Split("\n## ").Single(part => part.StartsWith("Takes the mouse", StringComparison.Ordinal));
        var listed = Listed().Matches(group).Select(match => match.Groups[1].Value);

        var moving = SourceGuard.Files(Checks)
            .Where(path => Path.GetFileName(path) != "MouseInput.cs")
            .Select(File.ReadAllText)
            .Where(code => RealInput().IsMatch(code))
            .Select(code => Named().Match(code).Groups[1].Value);

        Assert.Equal(moving.Order(StringComparer.Ordinal), listed.Order(StringComparer.Ordinal));
    }

    /// The pattern of a check in Program.cs: args is ["--try-pin", …].
    [GeneratedRegex(@"\[""(--try-[a-z-]+)""")]
    private static partial Regex Flag();

    [GeneratedRegex(@"`(--try-[a-z-]+)`")]
    private static partial Regex Listed();

    /// The name a check gives itself in the comment over its class.
    [GeneratedRegex(@"^/// (--try-[a-z-]+)", RegexOptions.Multiline)]
    private static partial Regex Named();

    [GeneratedRegex(@"SetCursorPos|mouse_event|keybd_event|SendInput|MouseInput\.")]
    private static partial Regex RealInput();
}
