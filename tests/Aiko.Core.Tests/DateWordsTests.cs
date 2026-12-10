using static Aiko.Core.Tests.TestLanguage;

namespace Aiko.Core.Tests;

[Collection(StringsCollection.Name)]
public class DateWordsTests
{
    [Theory]
    [InlineData(StringLanguage.Russian, "декабрь", "дек", "6 декабря", "16:20")]
    [InlineData(StringLanguage.English, "December", "Dec", "December 6", "4:20 PM")]
    public void Dates_are_written_in_the_language_of_the_window(StringLanguage language, string month, string shortMonth, string day, string time)
    {
        using var _ = Speak(language);
        Assert.Equal(month, DateWords.Month(12));
        Assert.Equal(month, DateWords.Month("2026-12"));
        Assert.Null(DateWords.Month("later"));
        Assert.Equal(shortMonth, DateWords.ShortMonth(12));
        Assert.Equal(day, DateWords.DayMonth(new DateTime(2026, 12, 6)));
        Assert.Equal(time, DateWords.Time(new DateTime(2026, 12, 6, 16, 20, 0)).Replace(' ', ' '));
    }

    /// A date as words is written in one place: seven screens had their own «d MMMM» and month
    /// names, and the release window wrote "6 December" in English.
    [Fact]
    public void Dates_as_words_come_from_one_place()
    {
        var app = Path.Combine(SpecCases.Repository(), "src", "Aiko.App");
        var found = Directory.EnumerateFiles(app, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Where(path => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(path), @"""d MMMM""|""MMMM d""|\.MonthNames\[|ToString\(""t"""))
            .Select(Path.GetFileName)
            .ToList();
        Assert.True(found.Count == 0, string.Join(", ", found));
    }
}