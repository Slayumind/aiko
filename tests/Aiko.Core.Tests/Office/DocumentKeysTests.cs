using System.Text.Json;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.Core.Tests;

/// The keys line of the card and release windows and the words of their red strip, by the rows of
/// spec/cases/document-keys, which the Swift tests read too.
[Collection(StringsCollection.Name)]
public class DocumentKeysTests
{
    private static JsonElement Cases => SpecCases.Json("document-keys");

    [Theory]
    [InlineData(StringLanguage.English, "en")]
    [InlineData(StringLanguage.Russian, "ru")]
    public void Every_card_window_has_the_pairs_of_the_cases(StringLanguage language, string column)
    {
        using var _ = Speak(language);

        foreach (var row in Cases.GetProperty("card").EnumerateArray())
        {
            Same(row, column, DocumentKeys.Card(CardOf(row.GetProperty("state"))));
        }
    }

    [Theory]
    [InlineData(StringLanguage.English, "en")]
    [InlineData(StringLanguage.Russian, "ru")]
    public void Every_release_window_has_the_pairs_of_the_cases(StringLanguage language, string column)
    {
        using var _ = Speak(language);

        foreach (var row in Cases.GetProperty("release").EnumerateArray())
        {
            var state = row.GetProperty("state");
            Same(row, column, DocumentKeys.Release(new ReleaseWindowState(
                state.GetProperty("criteria").GetInt32(),
                state.GetProperty("open").GetInt32(),
                state.GetProperty("shipped").GetBoolean(),
                state.GetProperty("goal").GetBoolean(),
                state.GetProperty("session").GetBoolean(),
                state.GetProperty("deleting").GetBoolean())));
        }
    }

    [Fact]
    public void A_key_does_what_its_open_pair_does()
    {
        foreach (var row in Cases.GetProperty("press").EnumerateArray())
        {
            var keys = DocumentKeys.Card(CardOf(row.GetProperty("card")));
            var action = DocumentKeys.ActionOf(keys, row.GetProperty("key").GetString()!);

            Assert.True(action?.ToString() == row.GetProperty("action").GetString(), row.GetRawText());
        }
    }

    [Theory]
    [InlineData(StringLanguage.English, "en")]
    [InlineData(StringLanguage.Russian, "ru")]
    public void The_strip_says_what_goes_and_what_stays(StringLanguage language, string column)
    {
        using var _ = Speak(language);

        foreach (var row in Cases.GetProperty("strip").EnumerateArray())
        {
            var words = DocumentKeys.ReleaseDeleteWords(row.GetProperty("criteria").GetInt32(), row.GetProperty("cards").GetInt32(), row.GetProperty("goal").GetBoolean());

            Assert.Equal(row.GetProperty(column).GetString(), words);
        }
    }

    [Theory]
    [InlineData(StringLanguage.English, "en")]
    [InlineData(StringLanguage.Russian, "ru")]
    public void The_comments_have_their_pair_once_there_are_some(StringLanguage language, string column)
    {
        using var _ = Speak(language);

        foreach (var row in Cases.GetProperty("comment").EnumerateArray())
        {
            var pair = DocumentKeys.CommentPair(row.GetProperty("comments").GetInt32());
            var expected = row.GetProperty(column);

            Assert.True(expected.ValueKind == JsonValueKind.Null ? pair is null : pair is { } p && p.Key == expected[0].GetString() && p.Verb == expected[1].GetString(), row.GetRawText());
        }
    }

    [Theory]
    [InlineData(StringLanguage.English, "en")]
    [InlineData(StringLanguage.Russian, "ru")]
    public void A_linked_session_says_its_environment_and_how_long(StringLanguage language, string column)
    {
        using var _ = Speak(language);

        foreach (var row in Cases.GetProperty("session").EnumerateArray())
        {
            Assert.Equal(row.GetProperty(column).GetString(), DocumentKeys.Session("Aiko", TimeSpan.FromMinutes(row.GetProperty("minutes").GetInt32())));
        }
    }

    [Fact]
    public void A_name_takes_the_quotes_of_the_language()
    {
        using (Speak(StringLanguage.Russian))
        {
            Assert.Equal("«Winter Route»", DocumentKeys.Quoted("Winter Route"));
        }

        using (Speak(StringLanguage.English))
        {
            Assert.Equal("“Winter Route”", DocumentKeys.Quoted("Winter Route"));
        }
    }

    private static CardWindowState CardOf(JsonElement state) => new(
        state.GetProperty("items").GetInt32(),
        state.GetProperty("open").GetInt32(),
        state.GetProperty("done").GetBoolean(),
        state.GetProperty("session").GetBoolean(),
        state.GetProperty("deleting").GetBoolean());

    private static void Same(JsonElement row, string column, IReadOnlyList<DocumentKey> keys)
    {
        var name = row.GetProperty("name").GetString();
        var pairs = row.GetProperty(column).EnumerateArray().Select(pair => (pair[0].GetString()!, pair[1].GetString()!, pair[2].GetString()!)).ToList();
        var actions = row.GetProperty("actions").EnumerateArray().Select(action => action.GetString()).ToList();

        Assert.True(pairs.SequenceEqual(keys.Select(k => (k.Pair.Key, k.Pair.Verb, k.Pair.Tone.ToString()))), name + ": " + string.Join(" | ", keys.Select(k => $"{k.Pair.Key} {k.Pair.Verb} {k.Pair.Tone}")));
        Assert.True(actions.SequenceEqual(keys.Select(k => k.Action.ToString())), name);
    }

    private static IDisposable Speak(StringLanguage language)
    {
        var before = Strings.Language;
        Strings.Language = language;
        return new Restore(() => Strings.Language = before);
    }

    private sealed class Restore(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }
}
