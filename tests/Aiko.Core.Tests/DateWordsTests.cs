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
        Assert.Equal(language == StringLanguage.Russian ? "23 ноя" : "Nov 23", DateWords.ShortDay(new DateOnly(2026, 11, 23)));
        Assert.Equal(day, DateWords.DayMonth(new DateTime(2026, 12, 6)));
        Assert.Equal(time, DateWords.Time(new DateTime(2026, 12, 6, 16, 20, 0)).Replace(' ', ' '));
    }

    /// A number with a point or with groups goes with the words around it: Windows in English wrote
    /// "0.2" into a Russian line.
    [Fact]
    public void No_fraction_is_written_in_the_language_of_Windows() =>
        SourceGuard.NoneMatch(
            @"ToString\(""(N\d|F\d|0\.\d*#*|#[^""]*)"",\s*CultureInfo\.Current|\{\d:(N|F|0\.|#)",
            [.. SourceGuard.Files(SourceGuard.Folder("src", "Aiko.App")), .. SourceGuard.Files(SourceGuard.Folder("src", "Aiko.Core"))]);

    /// A date as words is written in one place: seven screens had their own «d MMMM» and month
    /// names, and the release window wrote "6 December" in English.
    [Fact]
    public void Dates_as_words_come_from_one_place()
    {
        var app = Path.Combine(SpecCases.Repository(), "src", "Aiko.App");
        var found = SourceGuard.Files(app)
            .Where(path => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(path), @"""d MMMM?""|""MMMM? d""|\.MonthNames\[|ToString\(""t"""))
            .Select(Path.GetFileName)
            .ToList();
        Assert.True(found.Count == 0, string.Join(", ", found));
    }
}
