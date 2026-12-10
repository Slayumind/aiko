using Aiko.Core.Guard;
using static Aiko.Core.Tests.TestLanguage;

namespace Aiko.Core.Tests.Guard;

[Collection(StringsCollection.Name)]
public class GuardWordsTests
{
    [Theory]
    [InlineData(StringLanguage.Russian, "Work · aiko/ · ветка main", "ждёт 4м", "истечёт через 26м")]
    [InlineData(StringLanguage.English, "Work · aiko/ · branch main", "waits 4m", "expires in 26m")]
    public void The_strip_says_where_how_long_and_until_when(StringLanguage language, string where, string waits, string expires)
    {
        using var _ = Speak(language);
        var ask = new GuardAsk("a1", GuardKind.Push, "git push", @"C:\Work\aiko\", 0);
        Assert.Equal(where, GuardWords.Where("Work", ask.Folder, "main"));
        Assert.Equal(waits, GuardWords.Waits(ask, 4 * 60_000));
        Assert.Equal(expires, GuardWords.Expires(ask, 4 * 60_000));
    }

    [Fact]
    public void The_last_minute_reads_as_a_minute()
    {
        using var _ = Speak(StringLanguage.English);
        var ask = new GuardAsk("a1", GuardKind.Push, "git push", "/repo", 0);
        Assert.Equal("expires in 1m", GuardWords.Expires(ask, ask.ExpiresAt - 5_000));
    }

    [Theory]
    [InlineData("ref: refs/heads/main\n", "main")]
    [InlineData("ref: refs/heads/feature/keys", "feature/keys")]
    [InlineData("0123456789abcdef0123456789abcdef01234567", "0123456")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void The_branch_comes_from_the_head_of_the_repository(string? head, string? branch) =>
        Assert.Equal(branch, GuardWords.Branch(head));

    [Fact]
    public void Each_kind_says_what_cannot_be_undone()
    {
        using var _ = Speak(StringLanguage.English);
        var words = Enum.GetValues<GuardKind>().Select(GuardWords.Loses).ToList();
        Assert.All(words, text => Assert.False(string.IsNullOrWhiteSpace(text)));
        Assert.Equal("the commits go to the server; only a new commit takes them back", GuardWords.Loses(GuardKind.Push));
    }
}
