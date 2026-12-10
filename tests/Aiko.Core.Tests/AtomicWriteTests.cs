namespace Aiko.Core.Tests;

/// A file of Aiko's state is written whole or not at all, through AtomicFile: four parts made their
/// own temporary file and moved it, four wrote the file in place, so a crash left half a file.
public class AtomicWriteTests
{
    [Fact]
    public void State_files_are_written_through_one_seam()
    {
        var src = Path.Combine(SpecCases.Repository(), "src");
        var found = SourceGuard.Files(src).Where(path => !path.Contains("Aiko.Checks", StringComparison.Ordinal))
            .Where(path => Path.GetFileName(path) != "AtomicFile.cs")
            .Where(path => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(path),
                @"File\.Move\(\w+(\s*\+\s*""\.tmp"")?, \w+, overwrite: true\)\s*;\s*$(?<=(WriteAll(Text|Bytes)\([^\n]*\n[^\n]*))", System.Text.RegularExpressions.RegexOptions.Multiline))
            .Select(Path.GetFileName)
            .ToList();
        Assert.True(found.Count == 0, string.Join(", ", found));
    }
}
