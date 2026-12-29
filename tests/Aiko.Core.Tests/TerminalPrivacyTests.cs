using System.IO;
using System.Text.RegularExpressions;

namespace Aiko.Core.Tests;

/// The log of Aiko never holds a word of a conversation (D-298). A promise like that is broken by
/// one handy line in the wrong file, so these tests read the source of the terminal.
public class TerminalPrivacyTests
{
    [Fact]
    public void Only_the_terminal_log_writes_to_the_log()
    {
        var writers = TerminalSources()
            .Where(file => Regex.IsMatch(File.ReadAllText(file), @"\bLog\s*\.\s*Write\s*\("))
            .Select(Path.GetFileName)
            .ToList();

        Assert.Equal(["TerminalLog.cs"], writers);
    }

    [Fact]
    public void The_terminal_log_takes_no_text_but_the_name_of_an_environment()
    {
        var source = File.ReadAllText(Path.Combine(Repository(), "src", "Aiko.App", "Terminal", "TerminalLog.cs"));

        var methods = 0;
        foreach (Match method in Regex.Matches(source, @"\bvoid\s+(\w+)\s*\(([^)]*)\)"))
        {
            methods++;
            foreach (var parameter in method.Groups[2].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                Assert.True(
                    Regex.IsMatch(parameter, @"^(bool|int)\s+\w+$") || parameter is "string environment" or "AgentDescription? agent",
                    $"{method.Groups[1].Value} takes \"{parameter}\". The terminal log takes numbers, yes or no, the name of an environment and an agent of the catalog.");
            }
        }

        // Started, StartFailed, LinkNotOpened, PinNotChanged, Exited.
        Assert.Equal(5, methods);
    }

    /// A line of the log is what a report of a problem is read by: a session of Codex under the name of
    /// Claude Code sends the reader to the wrong program.
    [Fact]
    public void The_terminal_log_names_the_agent_of_the_session()
    {
        var source = File.ReadAllText(Path.Combine(Repository(), "src", "Aiko.App", "Terminal", "TerminalLog.cs"));

        Assert.DoesNotContain("\"Claude Code\"", source);
        Assert.Equal(["Claude Code", "Codex"], AgentCatalog.All.Select(agent => agent.Program));
    }

    private static IEnumerable<string> TerminalSources() =>
        new[] { "Aiko.Core", "Aiko.App" }
            .Select(project => Path.Combine(Repository(), "src", project, "Terminal"))
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories));

    private static string Repository() => SpecCases.Repository();
}
