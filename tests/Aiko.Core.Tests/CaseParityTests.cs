namespace Aiko.Core.Tests;

/// Every folder of spec/cases is read by the tests of both cores (D-244): a rule that only one core
/// checks drifts apart in a week. A folder the Mac does not read yet is named below with the card
/// that brings its Swift twin; a new folder without a reader on both sides fails here.
public class CaseParityTests
{
    /// The rows the Mac reads once the Office comes to it (AIKO-577, «Перенести Офис на мак»).
    private static readonly HashSet<string> MacLater = new(StringComparer.Ordinal)
    {
        "board-step", "branch-chips", "checklist-keys", "command-guard", "deck-folder", "deck-move",
        "office-consent", "office-first-deck", "office-waves", "redirect-headers", "release-feed",
        "spend-journal", "taskbar-button",
    };

    [Fact]
    public void Every_folder_of_cases_is_read_by_both_cores()
    {
        var root = SpecCases.Repository();
        var folders = Directory.GetDirectories(Path.Combine(root, "spec", "cases")).Select(Path.GetFileName).OfType<string>().ToList();
        var windows = Sources(Path.Combine(root, "tests"), "*.cs");
        var mac = Sources(Path.Combine(root, "mac", "Tests"), "*.swift");

        var noWindows = folders.Where(folder => !windows.Contains($"\"{folder}\"", StringComparison.Ordinal)).ToList();
        var noMac = folders.Where(folder => !MacLater.Contains(folder) && !mac.Contains($"\"{folder}\"", StringComparison.Ordinal)).ToList();

        // A folder the Mac reads now leaves the list, so the list never hides a twin that came.
        var stale = MacLater.Where(folder => mac.Contains($"\"{folder}\"", StringComparison.Ordinal) || !folders.Contains(folder)).ToList();

        Assert.True(noWindows.Count == 0, "Not read on Windows: " + string.Join(", ", noWindows));
        Assert.True(noMac.Count == 0, "Not read on the Mac: " + string.Join(", ", noMac));
        Assert.True(stale.Count == 0, "Read on the Mac now or gone, take out of MacLater: " + string.Join(", ", stale));
    }

    /// The code of the tests, without this file and without comments: the list above named every
    /// folder of the Mac in quotes, so each counted as read on Windows, and a comment counted too.
    private static string Sources(string folder, string pattern) =>
        string.Join("\n", Directory.EnumerateFiles(folder, pattern, SearchOption.AllDirectories)
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj" or ".build"))
            .Where(path => Path.GetFileName(path) != nameof(CaseParityTests) + ".cs")
            .Select(path => System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(path), @"^\s*//.*$", "", System.Text.RegularExpressions.RegexOptions.Multiline)));
}
