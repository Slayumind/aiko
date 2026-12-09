using System.Text.RegularExpressions;

namespace Aiko.Core.Tests;

/// The language of the words is shared by every test in the process. A test that changes it outside
/// StringsCollection runs beside the others, and one of them reads a word in the wrong language now
/// and then: a test that fails once in ten runs.
public partial class LanguageGuardTests
{
    /// Only TestLanguage.Speak sets the language, and it gives the old one back.
    [Fact]
    public void Only_one_helper_sets_the_language()
    {
        var found = TestSources()
            .Where(path => Path.GetFileName(path) != "StringsCollection.cs")
            .Where(path => SetsLanguage().IsMatch(File.ReadAllText(path)))
            .Select(Path.GetFileName);
        Assert.Empty(found);
    }

    /// A class that speaks a language runs in the collection, one at a time.
    [Fact]
    public void Every_test_that_speaks_a_language_runs_in_the_collection()
    {
        var found = TestSources()
            .Select(path => (Path.GetFileName(path), Text: File.ReadAllText(path)))
            .Where(file => file.Text.Contains("Speak(", StringComparison.Ordinal) && file.Item1 != "StringsCollection.cs")
            .Where(file => !file.Text.Contains("[Collection(StringsCollection.Name)]", StringComparison.Ordinal))
            .Select(file => file.Item1);
        Assert.Empty(found);
    }

    private static IEnumerable<string> TestSources() =>
        Directory.EnumerateFiles(Path.Combine(SpecCases.Repository(), "tests"), "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"));

    [GeneratedRegex(@"Strings\.Language\s*=[^=>]")]
    private static partial Regex SetsLanguage();
}
