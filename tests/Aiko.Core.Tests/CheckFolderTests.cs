using System.Text.RegularExpressions;

namespace Aiko.Core.Tests;

/// The checks of the window share nothing on the disk: each run takes a folder of its own from
/// CheckFolder. Two runs at once once shared one folder and the second deleted it.
public class CheckFolderTests
{
    [Fact]
    public void Every_check_takes_its_folder_from_CheckFolder()
    {
        var checks = Path.Combine(SpecCases.Repository(), "src", "Aiko.Checks");
        var found = Directory.EnumerateFiles(checks, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Where(path => Path.GetFileName(path) != "CheckFolder.cs")
            .Where(path => Regex.IsMatch(File.ReadAllText(path), @"GetTempPath\(\)\s*,\s*""aiko"))
            .Select(Path.GetFileName)
            .ToList();
        Assert.True(found.Count == 0, string.Join(", ", found));
    }
}
