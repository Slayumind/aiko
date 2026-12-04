using System.Text.Json;
using Aiko.Core;

namespace Aiko.Core.Tests;

/// The line Aiko keeps in claudeMdExcludes of a second environment (D-543), read from the shared
/// cases in spec/cases/claude-md-exclude.
public class ClaudeMdExcludeTests
{
    [Fact]
    public void Every_case_wants_the_same_line()
    {
        foreach (var row in SpecCases.Json("claude-md-exclude").GetProperty("wanted").EnumerateArray())
        {
            var folder = row.GetProperty("folder").GetString()!;
            var home = row.GetProperty("home").GetString()!;
            var own = row.GetProperty("ownFile").GetBoolean();

            Assert.True(
                row.GetProperty("entry").GetString() == ClaudeMdExclude.Wanted(folder, home, own),
                $"{folder} in {home}, own file {own}");
        }
    }

    [Fact]
    public void Every_case_patches_the_list_the_same_way()
    {
        foreach (var row in SpecCases.Json("claude-md-exclude").GetProperty("patch").EnumerateArray())
        {
            var settings = row.GetProperty("settings").GetString()!;
            var entry = row.GetProperty("entry").GetString();
            var changed = SettingsJsonPatch.TrySetClaudeMdExclude(settings, entry, out var patched);

            Assert.True(row.GetProperty("changed").GetBoolean() == changed, $"{settings} with {entry}: changed {changed}");
            var expect = row.GetProperty("expect");
            var list = JsonDocument.Parse(changed ? patched : settings).RootElement
                .TryGetProperty(ClaudeMdExclude.Key, out var key) && key.ValueKind == JsonValueKind.Array
                ? key.EnumerateArray().Select(item => item.GetString()).ToArray()
                : null;
            if (expect.ValueKind == JsonValueKind.Null)
            {
                Assert.True(list is null, $"{settings} with {entry}: the list stays");
            }
            else
            {
                Assert.Equal(expect.EnumerateArray().Select(item => item.GetString()).ToArray(), list);
            }
        }
    }

    [Fact]
    public void The_line_counts_as_ours_and_goes_with_Aiko()
    {
        const string withLine = """{ "claudeMdExcludes": ["C:/Users/a/.claude/CLAUDE.md"] }""";

        Assert.True(SettingsJsonPatch.HasAnyAikoEntries(PlatformConventions.Windows, withLine));
        var files = new FakeFiles()
            .With(@"C:\Users\a\.claude-work\settings.json", withLine)
            .With(@"C:\Users\a\.claude-work\settings.json.aiko-backup", "{}");

        var outcome = new ClaudeSettingsEditor(files, PlatformConventions.Windows).Remove(@"C:\Users\a\.claude-work");

        Assert.True(outcome.Changed);
        Assert.False(JsonDocument.Parse(files.Read(@"C:\Users\a\.claude-work\settings.json")).RootElement
            .TryGetProperty(ClaudeMdExclude.Key, out _));
    }
}
