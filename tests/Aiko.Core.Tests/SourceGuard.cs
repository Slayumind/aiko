namespace Aiko.Core.Tests;

/// The guards that read the sources of Aiko (D-609): the files of a folder without bin and obj, and
/// a check that no file matches a pattern. Fifteen tests walked the folders each in their own way.
///
///     SourceGuard.NoneMatch(@"""d MMMM""", SourceGuard.Files(SourceGuard.Folder("src", "Aiko.App")));
static class SourceGuard
{
    /// A folder of the repository: Folder("src", "Aiko.App").
    public static string Folder(params string[] parts) => Path.Combine([SpecCases.Repository(), .. parts]);

    /// The files of a folder and its folders, without what a build or a Swift build leaves.
    public static IEnumerable<string> Files(string folder, params string[] patterns) =>
        (patterns.Length == 0 ? ["*.cs"] : patterns)
            .SelectMany(pattern => Directory.EnumerateFiles(folder, pattern, SearchOption.AllDirectories))
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj" or ".build"));

    /// No file matches the pattern; a file named in allowed (by name or by its path from the end) may.
    public static void NoneMatch(string pattern, IEnumerable<string> files, params string[] allowed)
    {
        var found = files
            .Where(path => !allowed.Any(name => path.EndsWith(Path.DirectorySeparatorChar + name, StringComparison.OrdinalIgnoreCase)))
            .Where(path => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(path), pattern, System.Text.RegularExpressions.RegexOptions.Multiline))
            .Select(Path.GetFileName)
            .ToList();
        Assert.True(found.Count == 0, $"{pattern}: {string.Join(", ", found)}");
    }
}
