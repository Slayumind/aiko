using Aiko.Core.Office;
using static Aiko.Core.Tests.TestLanguage;

namespace Aiko.Core.Tests.Office;

[Collection(StringsCollection.Name)]
public class ProgressWordsTests
{
    [Theory]
    [InlineData(StringLanguage.Russian, "2 из 3", "отмечено 2 из 3")]
    [InlineData(StringLanguage.English, "2 of 3", "2 of 3 ticked")]
    public void How_much_is_done_reads_the_same_everywhere(StringLanguage language, string of, string ticked)
    {
        using var _ = Speak(language);
        bool[] items = [true, false, true];
        Assert.Equal(of, ProgressWords.Of(2, 3));
        Assert.Equal(of, ProgressWords.Of(items, done => done));
        Assert.Equal(ticked, ProgressWords.Ticked(items, done => done));
    }

    /// The window counts through ProgressWords only: eight places had their own count and culture.
    [Fact]
    public void The_window_counts_done_in_one_place()
    {
        var app = Path.Combine(SpecCases.Repository(), "src", "Aiko.App");
        var found = Directory.EnumerateFiles(app, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Where(path => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(path), @"Strings\.(OfficeOf|OfficeTickedOf)\b"))
            .Select(Path.GetFileName)
            .ToList();
        Assert.True(found.Count == 0, string.Join(", ", found));
    }
}